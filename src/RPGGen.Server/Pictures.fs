/// Pictures for new pages (Phase 3). A page is stored and shown (PageReady) as soon as its text is written; then the
/// engraver draws its plate (and any missing portraits of its cast) into the story folder, records it in
/// pictures.jsonl and sends PictureReady over the same stream. A picture that cannot be made never costs the page:
/// the page stays without one and the reason goes to the server's log.
module RPGGen.Server.Pictures

open System
open System.Collections.Concurrent
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Backend

/// Draw page `number` of the story (the page is the story's last). Paths in the answer are relative to the story folder.
type Illustrator = Store.Story -> int -> CancellationToken -> Task<Result<Illustrate.Illustration, string>>

/// Draw a story's front cover (#38): its path, relative to the story folder, is Illustrate.coverPath.
type CoverArtist = Store.Story -> CancellationToken -> Task<Result<Illustrate.Illustration, string>>

/// `work` while holding `turn`. When `ct` fires the lock is given back, even if the work does not stop for its token
/// (a hung call): it is abandoned.
let private holding (turn: SemaphoreSlim) (work: CancellationToken -> Task<'result>) (ct: CancellationToken) =
    task {
        do! turn.WaitAsync ct

        try
            return! (work ct).WaitAsync ct
        finally
            turn.Release() |> ignore
    }

/// `work` with a deadline of the server's own, given up (an Error) past it.
let private bounded
    (deadline: TimeSpan)
    (work: CancellationToken -> Task<Result<'result, string>>)
    (ct: CancellationToken)
    =
    task {
        use limit = CancellationTokenSource.CreateLinkedTokenSource ct
        limit.CancelAfter deadline

        try
            return! (work limit.Token).WaitAsync limit.Token
        with :? OperationCanceledException when not ct.IsCancellationRequested ->
            return Error $"no picture within {deadline.TotalMinutes:F1} minutes (given up)"
    }

/// The illustrator, one page at a time across the whole server. Two stories turning at once would otherwise load
/// FLUX.3 twice, and one page's eviction would pull the model from under the other. When `ct` fires the lock is
/// given back, even if the drawing does not stop for its token (a hung call): it is abandoned.
let oneAtATime (illustrator: Illustrator) : Illustrator =
    let turn = new SemaphoreSlim(1, 1)
    fun story number ct -> holding turn (illustrator story number) ct

/// The illustrator with a deadline of the server's own for the whole drawing, the wait for the lock included (#68):
/// past it the picture is given up (an Error, so the page stays without one) and the turn lets go of the story.
let withDeadline (deadline: TimeSpan) (illustrator: Illustrator) : Illustrator =
    fun story number ct -> bounded deadline (illustrator story number) ct

/// ComfyUI at `address`, with nvidia-smi for the GPU memory checks around each picture: the page illustrator and the
/// cover artist (#38), sharing one lock (one picture at a time across the whole server, pages and covers alike), each
/// drawing given at most `Illustrate.longestDrawing`.
let comfy (root: Store.StoriesRoot) (address: Uri) : Illustrator * CoverArtist =
    // One client for the server's life. Each HTTP exchange is short; Comfy.wait bounds the whole image.
    let settings =
        { Comfy.defaults with
            Address = address }

    let client = Comfy.client (new HttpClient()) settings
    let turn = new SemaphoreSlim(1, 1)
    let deadline = Illustrate.longestDrawing settings

    (fun story number ct -> bounded deadline (holding turn (Illustrate.page client Gpu.used root story number)) ct),
    (fun story ct -> bounded deadline (holding turn (Illustrate.cover client Gpu.used root story)) ct)

/// The fake engraver's plate: a 32 x 24 hatched PNG (148 bytes).
let private fakePlate =
    Convert.FromBase64String
        "iVBORw0KGgoAAAANSUhEUgAAACAAAAAYCAIAAAAUMWhjAAAAW0lEQVR42mOIcdC4d3oZMglBmGzy1DBQ3UQ0NgPVTUQjGWgUMnA2A41CBosPaOQPBprGMBYfUN0fDDSNYSz5gOr+YKBpDOPMB1S0lWG0LBoti0bLotGyaBCURQBh8GJMs4QhfgAAAABJRU5ErkJggg=="

/// The fake engine's illustrator (no GPU): after `pause` it writes the fake plate as the page's picture, so the page
/// and Playwright see a page first and its picture after. Timings carry a "fake" mark, as the fake pages do.
let fake (root: Store.StoriesRoot) (pause: TimeSpan) : Illustrator =
    fun story number ct ->
        task {
            if pause > TimeSpan.Zero then
                do! Task.Delay(pause, ct)

            let pages = Path.Combine(Store.folder root story.Header.Id, "pages")
            Store.writeWhole (Path.Combine(pages, $"{number}.png")) fakePlate

            let shot =
                story.Pages
                |> List.tryFind (fun page -> page.Number = number)
                |> Option.bind _.Shot
                |> Option.map _.Shot
                |> Option.defaultValue "the story's first scene"

            return
                Ok(
                    { Image = Illustrate.pagePath number
                      Prompt = $"The fake engraver's plate for page {number}: {shot}"
                      Seed = 0UL
                      Cast = []
                      Portraits = []
                      Timings = Map [ "page", pause.TotalSeconds; "fake", 1.0 ]
                      GpuBefore = 0
                      Freed = Ok 0 }
                    : Illustrate.Illustration
                )
        }

/// The fake engine's cover artist (no GPU, #38): after `pause` it writes the fake plate as the story's cover.png.
let fakeCover (root: Store.StoriesRoot) (pause: TimeSpan) : CoverArtist =
    fun story ct ->
        task {
            if pause > TimeSpan.Zero then
                do! Task.Delay(pause, ct)

            Store.writeWhole (Path.Combine(Store.folder root story.Header.Id, Illustrate.coverPath)) fakePlate

            return
                Ok(
                    { Image = Illustrate.coverPath
                      Prompt = $"The fake engraver's cover for {story.Header.Title}"
                      Seed = 0UL
                      Cast = []
                      Portraits = []
                      Timings = Map [ "cover", pause.TotalSeconds; "fake", 1.0 ]
                      GpuBefore = 0
                      Freed = Ok 0 }
                    : Illustrate.Illustration
                )
        }

/// Whether the story's cover is drawn (#38): a whole PNG, so a 0-byte or cut-short one is drawn again (#240).
let hasCover (root: Store.StoriesRoot) (storyId: string) =
    Store.isWholePng (Path.Combine(Store.folder root storyId, Illustrate.coverPath))

/// The pictures.jsonl line for page `number`'s picture: the path, the prompt, and the picture's timings under the
/// page's stage names (page -> picture, free -> picture-free; portrait-<id> as it is).
let picture (number: int) (illustration: Illustrate.Illustration) : Store.Picture =
    { Number = number
      Image = illustration.Image
      ImagePrompt = illustration.Prompt
      Timings =
        illustration.Timings
        |> Map.toList
        |> List.map (fun (stage, seconds) ->
            match stage with
            | "page" -> "picture", seconds
            | "free" -> "picture-free", seconds
            | other -> other, seconds)
        |> Map.ofList }

/// What draws the stored pages' pictures, and knows which are still being drawn, so that a turn begins its model
/// calls only once no picture is being drawn (DECISIONS, 9 Dec: turns wait for pictures).
type Engraver =
    private
        {
            Illustrator: Illustrator option
            /// Draws a story's cover once, after a page picture, when it has none (#38).
            Covers: CoverArtist option
            /// Writes the chronicle entry after a page, when one is due (#29), behind its picture.
            Chronicler: Chronicles.Chronicler option
            /// Moves the DM's notebook on after a page (#30), behind its picture and chronicle entry.
            Plotter: Plots.Plotter option
            Log: string -> unit
            /// The narration read aloud (#14): spoken around the picture, never while it is drawn.
            Voice: Voice.Voice
            /// The pictures being drawn: done when the drawing is over and its turn has let go of the story. A shared
            /// concurrent sink (the CLAUDE.md exception to "no mutable state"), like the scribes.
            Drawing: ConcurrentDictionary<Guid, Task>
        }

/// An engraver drawing with `illustrator`. `log` hears why a picture is missing, or why ComfyUI kept its memory.
let engraver (illustrator: Illustrator) (log: string -> unit) =
    { Illustrator = Some illustrator
      Covers = None
      Chronicler = None
      Plotter = None
      Log = log
      Voice = Voice.silent ()
      Drawing = ConcurrentDictionary() }

/// The engraver, also drawing each story's cover with `artist` (#38): queued behind a page's picture, once that
/// picture is made, when the story has no cover.png. Share one lock between the two (`comfy` does).
let withCovers (artist: CoverArtist) (engraver: Engraver) = { engraver with Covers = Some artist }

/// The engraver, with each new page also read aloud by `voice` (#14), after its picture. Turns wait for the reading as
/// they wait for pictures (settled).
let withVoice (voice: Voice.Voice) (engraver: Engraver) = { engraver with Voice = voice }

/// No pictures (`--comfy off`): pages are stored and shown, and nothing is drawn.
let none () =
    { Illustrator = None
      Covers = None
      Chronicler = None
      Plotter = None
      Log = ignore
      Voice = Voice.silent ()
      Drawing = ConcurrentDictionary() }

/// Done when every picture being drawn now, in any story, is done (at once when none is). A turn, an opening or a
/// tear-out waits on this before it begins. Within a story that keeps model calls and pictures apart (the picture's
/// turn holds the pen); across stories a picture does not wait for another story's turn already running.
let settled (engraver: Engraver) : Task = Task.WhenAll engraver.Drawing.Values

/// The engraver, also writing each story's chronicle entry when one is due (#29), after the page's picture and cover.
let withChronicler (chronicler: Chronicles.Chronicler) (engraver: Engraver) =
    { engraver with
        Chronicler = Some chronicler }

/// The engraver, also moving each story's notebook on after every page (#30), last of all.
let withPlotter (plotter: Plots.Plotter) (engraver: Engraver) = { engraver with Plotter = Some plotter }

/// The writer's own PageReady is held until the page is stored, so PageReady always means "stored".
let private held (emit: Emit) (event: Shared.TurnEvent) =
    match event with
    | Shared.PageReady _ -> ()
    | other -> emit other

/// Store a written page and show it, then draw its picture and write the chronicle entry when one is due (#29).
/// After that nothing fails the page: the picture is drawn on the server's own time (a reader who leaves does not cancel it; ComfyUI's own timeouts bound it), recorded in pictures.jsonl and sent as PictureReady,
/// or logged when it cannot be made; then the chronicle entry, recorded in chronicle.jsonl and sent as ChronicleReady
/// (Chronicles.recorder bounds and logs it). `letGo` runs once both are over (a turn gives back the story's pen there),
/// before anyone waiting in `settled` goes on.
let private storeThenPicture
    (engraver: Engraver)
    (root: Store.StoriesRoot)
    (header: StoryHeader)
    (before: Page list)
    (page: Page)
    (letGo: unit -> unit)
    (emit: Emit)
    : Task<Result<Page, string>> =
    task {
        let store (page: Page) = Store.append root header.Id page |> Result.map (fun () -> page)

        // Off the GPU while drawing (Voice.quietWhile); a throw is the picture's Error.
        let drawn (work: CancellationToken -> Task<Result<'result, string>>) =
            task {
                try
                    return! Voice.quietWhile engraver.Voice engraver.Log (fun () -> work CancellationToken.None)
                with error ->
                    return Error error.Message
            }

        let draw (illustrator: Illustrator) (story: Store.Story) (page: Page) =
            task {
                match! drawn (illustrator story page.Number) with
                | Ok illustration ->
                    match illustration.Freed with
                    | Ok _ -> ()
                    | Error error -> engraver.Log $"story {header.Id}, page {page.Number}: picture made, but {error}"

                    let recorded = picture page.Number illustration

                    match Store.appendPicture root header.Id recorded with
                    | Ok() -> emit (Shared.PictureReady recorded)
                    | Error error -> engraver.Log $"story {header.Id}, page {page.Number}: picture made, but {error}"

                    // The cover, behind the page's picture and only after one was made (a ComfyUI that cannot
                    // draw pages costs no second wait). Still under this drawing, so turns wait for it too.
                    match engraver.Covers with
                    | Some artist when not (hasCover root header.Id) ->
                        match! drawn (artist story) with
                        | Ok { Freed = Error error } -> engraver.Log $"story {header.Id}: cover made, but {error}"
                        | Ok _ -> ()
                        | Error error -> engraver.Log $"story {header.Id}: no cover ({error})"
                    | _ -> ()
                | Error error -> engraver.Log $"story {header.Id}, page {page.Number}: no picture ({error})"
            }

        // Once the page is stored nothing fails it (#241): a step after that which throws (showing the page on the DM
        // screen, the picture, the reading, the chronicle, the plot step) is logged, and the steps after it still run.
        let failedAfter (page: Page) (step: string) (error: exn) =
            engraver.Log
                $"story {header.Id}, page {page.Number}: {step} failed after the page was stored ({error.Message})"

        let afterStored (page: Page) (step: string) (work: unit -> Task<unit>) =
            task {
                try
                    do! work ()
                with error ->
                    failedAfter page step error
            }

        let show (page: Page) = afterStored page "showing the page" (fun () -> task { emit (Shared.PageReady page) })

        match engraver.Illustrator with
        | None when not (Voice.isOn engraver.Voice) && engraver.Chronicler.IsNone && engraver.Plotter.IsNone ->
            match store page with
            | Error error -> return Error error
            | Ok page ->
                do! show page
                return Ok page
        | illustrator ->
            // Registered before the page is stored: whoever finds the page finds its picture (and its reading)
            // to wait for.
            let finished = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
            let key = Guid.NewGuid()
            engraver.Drawing[key] <- finished.Task

            match store page with
            | Error error ->
                engraver.Drawing.TryRemove key |> ignore
                finished.SetResult()
                return Error error
            | Ok page ->
                try
                    do! show page

                    let story: Store.Story =
                        { Header = header
                          Pages = before @ [ page ] }

                    // The picture is drawn on the server's own time (a reader who leaves does not cancel it).
                    do!
                        afterStored page "the picture" (fun () ->
                            task {
                                match illustrator with
                                | Some illustrator ->
                                    emit (Shared.Stage "illustrating")
                                    do! draw illustrator story page
                                | None -> ()
                            })

                    do! afterStored page "the reading" (fun () -> Voice.readPage engraver.Voice header.Id story.Pages)

                    // The chronicle entry, when one is due (#29): after the picture and the reading, so the
                    // chronicler never runs beside FLUX.3 or the voice.
                    let! entry =
                        task {
                            try
                                match engraver.Chronicler with
                                | Some chronicler -> return! chronicler header story.Pages
                                | None -> return None
                            with error ->
                                failedAfter page "the chronicle" error
                                return None
                        }

                    do!
                        afterStored page "showing the chronicle" (fun () ->
                            task { entry |> Option.iter (Shared.ChronicleReady >> emit) })

                    // The pages as they are stored now: the new chronicle entry on its page.
                    let chronicled =
                        story.Pages
                        |> List.map (fun written ->
                            match entry with
                            | Some line when line.Number = written.Number ->
                                { written with
                                    Chronicle = Some line.Chronicle }
                            | _ -> written)

                    // The DM's notebook (#30), last: the plot step reads the page just stored, with its
                    // chronicle entry (#164), as the eval runner's does. Nothing is sent to the page.
                    do!
                        afterStored page "the plot step" (fun () ->
                            task {
                                match engraver.Plotter with
                                | Some plotter -> do! plotter header chronicled
                                | None -> ()
                            })
                finally
                    letGo ()
                    engraver.Drawing.TryRemove key |> ignore
                    finished.SetResult()

                return Ok page
    }

/// Write a page (an opening), then `storeThenPicture`.
let pageThenPicture engraver root header before write letGo (emit: Emit) (ct: CancellationToken) =
    task {
        match! write (held emit) ct with
        | Ok page -> return! storeThenPicture engraver root header before page letGo emit
        | Error error -> return Error error
    }

/// Take a turn, then `storeThenPicture` for its page. When the DM asks instead (#224) nothing is stored or drawn: the
/// question is sent and read aloud, and the reader need not wait for the voice.
let turnThenPicture
    engraver
    root
    (header: StoryHeader)
    (before: Page list)
    write
    letGo
    (emit: Emit)
    (ct: CancellationToken)
    =
    task {
        match! write (held emit) ct with
        | Ok(Shared.Written page) ->
            let! stored = storeThenPicture engraver root header before page letGo emit
            return stored |> Result.map Shared.Written
        | Ok(Shared.DmAsks(question, invites)) ->
            emit (Shared.Questioned(question, invites))
            Voice.sayLine engraver.Voice header.Id question |> ignore
            return Ok(Shared.DmAsks(question, invites))
        | Error error -> return Error error
    }
