/// Pictures for new pages (Phase 3). A page is stored and shown (PageReady) as soon as its text is written; then the
/// engraver draws its plate (and any missing portraits of its cast) into the story folder, records it in
/// pictures.jsonl and sends PictureReady over the same stream. A picture that cannot be made never costs the page:
/// the page stays without one and the reason goes to the server's log.
module RPGGen.Server.Pictures

open System
open System.Collections.Concurrent
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Backend

/// Draw page `number` of the story (the page is the story's last). Paths in the answer are relative to the story folder.
type Illustrator = Store.Story -> int -> CancellationToken -> Task<Result<Illustrate.Illustration, string>>

/// Draw a story's front cover (#38): its path, relative to the story folder, is Illustrate.coverPath.
type CoverArtist = Store.Story -> CancellationToken -> Task<Result<Illustrate.Illustration, string>>

/// Paint one person's portrait, at the path of their newest look (#328).
type PortraitArtist = Store.Story -> CharacterId -> CancellationToken -> Task<Result<Illustrate.Illustration, string>>

/// Paints what no page shows: a portrait for the character library (#634), a thing that somebody carries (#649).
type FaceArtist =
    {
        /// Can it paint at all now? Asked before the voice is parked for it.
        Answers: CancellationToken -> Task<Result<unit, string>>
        /// Into this file, somebody who is in no story. The third is called once the GPU computes nothing for it.
        Paint:
            string -> Character -> (unit -> unit) -> CancellationToken -> Task<Result<Illustrate.Illustration, string>>
        /// Into this file, a thing of these words (#649). The rest as `Paint`.
        PaintThing:
            string -> string -> (unit -> unit) -> CancellationToken -> Task<Result<Illustrate.Illustration, string>>
    }

/// `work` while holding `turn`. When `ct` fires the lock is given back, even if the work does not stop for its token
/// (a hung call): it is abandoned.
let private holding (turn: SemaphoreSlim) (work: CancellationToken -> Task<'result>) (ct: CancellationToken) =
    task {
        do!
            task {
                use span = Telemetry.workSpan "wait"
                span.Tag("rpggen.waited_for", "other pictures")
                do! turn.WaitAsync ct
            }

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
/// cover artist (#38), the portrait artist (#328) and the library's (#634), sharing one lock (one picture at a time across the whole server), each
/// drawing given at most `Illustrate.longestDrawing` (a portrait: `longestOf` 1).
let comfy
    (describe: Illustrate.Describe)
    (root: Store.StoriesRoot)
    (address: Uri)
    : Illustrator * CoverArtist * PortraitArtist * FaceArtist =
    // One client for the server's life. Each HTTP exchange is short; Comfy.wait bounds the whole image.
    let settings =
        { Comfy.defaults with
            Address = address }

    let client = Comfy.client (new HttpClient()) settings
    let turn = new SemaphoreSlim(1, 1)
    let deadline = Illustrate.longestDrawing settings

    // Not `holding`: one that is called off is over only when the card has its memory back, and the lock waits for that.
    let alone (draw: CancellationToken -> Task<Result<Illustrate.Illustration, string>>) (ct: CancellationToken) =
        task {
            let deadline = Illustrate.longestOf 1 settings
            use limit = CancellationTokenSource.CreateLinkedTokenSource ct
            do! turn.WaitAsync ct

            try
                limit.CancelAfter deadline
                return! (draw limit.Token).WaitAsync(deadline + settings.FreeTimeout)
            finally
                turn.Release() |> ignore
        }

    // A ComfyUI that is off or stuck is found out first, in seconds: the next turn waits for the picture.
    let drawn (draw: CancellationToken -> Task<Result<Illustrate.Illustration, string>>) (ct: CancellationToken) =
        taskResult {
            do! Comfy.answers client ct
            return! draw ct
        }

    (fun story number ct ->
        bounded deadline (holding turn (drawn (Illustrate.pageAs describe client Gpu.used root story number))) ct),
    (fun story ct -> bounded deadline (holding turn (drawn (Illustrate.cover client Gpu.used root story))) ct),
    (fun story who ct ->
        bounded
            (Illustrate.longestOf 1 settings)
            (holding turn (drawn (Illustrate.portrait client Gpu.used root story who)))
            ct),
    { Answers = Comfy.answers client
      Paint = fun file character idle ct -> alone (Illustrate.face client Gpu.used file character idle) ct
      PaintThing = fun file words idle ct -> alone (Illustrate.thing client Gpu.used file words idle) ct }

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
                      WordsOnCpu = None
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
                      WordsOnCpu = None
                      GpuBefore = 0
                      Freed = Ok 0 }
                    : Illustrate.Illustration
                )
        }

/// Where the portrait of somebody's newest look is, or will be, in the story folder.
let private newestPortrait (story: Store.Story) (who: CharacterId) =
    let last = story.Pages |> List.map _.Number |> List.max
    Portraits.at story.Pages last |> Map.tryFind who |> Option.map fst

/// Whether the portrait of somebody's newest look is drawn: a whole PNG (#240).
let private hasPortrait (root: Store.StoriesRoot) (story: Store.Story) (who: CharacterId) =
    newestPortrait story who
    |> Option.exists (fun path -> Store.isWholePng (Path.Combine(Store.folder root story.Header.Id, path)))

/// The fake engine's portrait artist (no GPU, #328): after `pause` it writes the fake plate as the portrait.
let fakePortrait (root: Store.StoriesRoot) (pause: TimeSpan) : PortraitArtist =
    fun story who ct ->
        task {
            if pause > TimeSpan.Zero then
                do! Task.Delay(pause, ct)

            match newestPortrait story who with
            | None -> return Error "they have no look"
            | Some path ->
                Store.writeWhole (Path.Combine(Store.folder root story.Header.Id, path)) fakePlate

                return
                    Ok(
                        { Image = path
                          Prompt = "The fake engraver's portrait"
                          Seed = 0UL
                          Cast = []
                          Portraits = []
                          Timings = Map [ "portrait", pause.TotalSeconds; "fake", 1.0 ]
                          WordsOnCpu = None
                          GpuBefore = 0
                          Freed = Ok 0 }
                        : Illustrate.Illustration
                    )
        }

/// The fake engine's artist for the library (no GPU, #634): after `pause` it writes the fake plate.
let fakeFace (pause: TimeSpan) : FaceArtist =
    let plate (file: string) (ct: CancellationToken) =
        task {
            if pause > TimeSpan.Zero then
                do! Task.Delay(pause, ct)

            Store.writeWhole file fakePlate

            return
                Ok(
                    { Image = file
                      Prompt = "The fake engraver's portrait"
                      Seed = 0UL
                      Cast = []
                      Portraits = []
                      Timings = Map [ "portrait", pause.TotalSeconds; "fake", 1.0 ]
                      WordsOnCpu = None
                      GpuBefore = 0
                      Freed = Ok 0 }
                    : Illustrate.Illustration
                )
        }

    { Answers = fun _ -> TaskResult.ok ()
      Paint = fun file _ _ ct -> plate file ct
      PaintThing = fun file _ _ ct -> plate file ct }

/// Whether the story's cover is drawn (#38): a whole PNG, so a 0-byte or cut-short one is drawn again (#240).
let hasCover (root: Store.StoriesRoot) (storyId: string) =
    Store.isWholePng (Path.Combine(Store.folder root storyId, Illustrate.coverPath))

/// What went wrong beside a picture that was made.
let doubts (illustration: Illustrate.Illustration) =
    [ yield!
          illustration.WordsOnCpu
          |> Option.map (sprintf "its words were read on the CPU: %s")
          |> Option.toList
      match illustration.Freed with
      | Ok _ -> ()
      | Error error -> error ]

/// The pictures.jsonl line for page `number`'s picture: the path, the prompt, and the picture's timings under the
/// page's stage names (page -> picture, words -> picture-words, free -> picture-free; portrait-<id> as it is).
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
            | "words" -> "picture-words", seconds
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
            /// Paints a trader who has no portrait, when their counter is opened (#328).
            Portraits: PortraitArtist option
            /// Writes the chronicle entry after a page, when one is due (#29), behind its picture.
            Chronicler: Chronicles.Chronicler option
            /// Moves the DM's notebook on after a page (#30), behind its picture and chronicle entry.
            Plotter: Plots.Plotter option
            /// The plot step by code alone, for a page whose own has failed twice.
            LastResort: Plots.Plotter option
            Log: Log.Note -> unit
            /// Told of each page as it is stored, with the story's id, before its pictures: the library gives the faces of whoever
            /// the page made from it (#640).
            Made: string -> Page list -> unit
            /// The narration read aloud (#14): spoken around the picture, never while it is drawn.
            Voice: Voice.Voice
            /// The pictures being drawn (and the questions the DM is answering, #361): done when the drawing is over and its turn has let go of the story. A shared
            /// concurrent sink (the CLAUDE.md exception to "no mutable state"), like the scribes.
            Drawing: ConcurrentDictionary<Guid, Task>
            /// The portraits being painted at a counter: a turn waits for them too, a deal does not. A shared concurrent sink, like Drawing.
            Painting: ConcurrentDictionary<Guid, Task>
            /// One such portrait at a time, so that a second press finds the first one's.
            Easel: SemaphoreSlim
            /// The step that each stored page is at (its picture, then its reading, chronicle and notes), and its run, for the
            /// span of whoever waits (#463), with its story's id. A shared concurrent sink, like Drawing.
            Doing: ConcurrentDictionary<Guid, string * string * ActivityContext>
            /// Pages with no picture because FLUX.3 had no room (#34): finishLastPage tries each once more.
            NoRoom: ConcurrentDictionary<string * int, unit>
        }

/// An engraver drawing with `illustrator`. `log` hears why a picture is missing, or why ComfyUI kept its memory.
let engraver (illustrator: Illustrator) (log: Log.Note -> unit) =
    { Illustrator = Some illustrator
      Covers = None
      Portraits = None
      Chronicler = None
      Plotter = None
      LastResort = None
      Made = fun _ _ -> ()
      Log = log
      Voice = Voice.silent ()
      Drawing = ConcurrentDictionary()
      Painting = ConcurrentDictionary()
      Easel = new SemaphoreSlim(1, 1)
      Doing = ConcurrentDictionary()
      NoRoom = ConcurrentDictionary() }

/// The engraver, also drawing each story's cover with `artist` (#38): queued behind a page's picture, once that
/// picture is made, when the story has no cover.png. Share one lock between the two (`comfy` does).
let withCovers (artist: CoverArtist) (engraver: Engraver) = { engraver with Covers = Some artist }

/// The engraver, also painting a trader without a portrait with `artist` (#328). Share the pictures' lock (`comfy` does).
let withPortraits (artist: PortraitArtist) (engraver: Engraver) =
    { engraver with
        Portraits = Some artist }

/// The engraver, with each new page also read aloud by `voice` (#14), after its picture. No turn waits for the reading
/// (Voice.hurried).
let withVoice (voice: Voice.Voice) (engraver: Engraver) = { engraver with Voice = voice }

/// The engraver, also telling `made` of each stored page (#640).
let withMade (made: string -> Page list -> unit) (engraver: Engraver) = { engraver with Made = made }

/// The engraver, also telling `painted` of each portrait that it paints for a story (#680): the story and the portraits' paths.
let withPainted (painted: Store.Story -> string list -> unit) (engraver: Engraver) =
    let telling (story: Store.Story) (drawing: Task<Result<Illustrate.Illustration, string>>) =
        task {
            let! drawn = drawing
            drawn |> Result.iter (fun illustration -> painted story illustration.Portraits)
            return drawn
        }

    { engraver with
        Illustrator =
            engraver.Illustrator
            |> Option.map (fun paint -> fun story number ct -> telling story (paint story number ct))
        Portraits =
            engraver.Portraits
            |> Option.map (fun paint ->
                fun story who ct ->
                    paint story who ct
                    |> TaskResult.map (fun drawn ->
                        { drawn with
                            Portraits = [ Portraits.original who ] })
                    |> telling story) }

/// No pictures (`--comfy off`): pages are stored and shown, and nothing is drawn.
let none () =
    { Illustrator = None
      Covers = None
      Portraits = None
      Chronicler = None
      Plotter = None
      LastResort = None
      Made = fun _ _ -> ()
      Log = ignore
      Voice = Voice.silent ()
      Drawing = ConcurrentDictionary()
      Painting = ConcurrentDictionary()
      Easel = new SemaphoreSlim(1, 1)
      Doing = ConcurrentDictionary()
      NoRoom = ConcurrentDictionary() }

/// Done when every picture being drawn now, in any story, is done (at once when none is). For what the page asks for on its
/// own (suggested moves); a player waits on `settled`.
let idle (engraver: Engraver) : Task = Task.WhenAll(Seq.append engraver.Drawing.Values engraver.Painting.Values)

/// The portraits being painted at a counter are done. For a turn that has the pen already: the painter looks for the pen after it is
/// registered here, so one of the two always sees the other.
let painted (engraver: Engraver) : Task = Task.WhenAll engraver.Painting.Values

/// The page is done with: `settled` for a deal at the counter, which needs no GPU and so does not wait for a portrait.
let pageSettled (engraver: Engraver) : Task = Voice.hurried engraver.Voice (Task.WhenAll engraver.Drawing.Values)

/// `idle` for a player who wants to go on: the reading of the last page and the voices being made give way
/// (Voice.hurried, #445). A turn, an opening or a tear-out waits on this before it begins. Within a story that
/// keeps model calls and pictures apart (the picture's turn holds the pen); across stories a picture does not wait for another story's turn already running.
/// A wait there is, is a span (#463): `rpggen.waited_from` is the step the page was at, and it waits for that one and those after it.
let settled (engraver: Engraver) : Task =
    if engraver.Drawing.IsEmpty && engraver.Painting.IsEmpty then
        Voice.hurried engraver.Voice (idle engraver)
    else
        task {
            let doing = List.ofSeq engraver.Doing.Values
            use span = Telemetry.linkedSpan "waiting" (doing |> List.map (fun (_, _, run) -> run))

            let steps =
                match doing with
                | [] when engraver.Drawing.IsEmpty -> [ "a portrait" ]
                | [] -> [ "an answer" ]
                | doing -> doing |> List.map (fun (_, step, _) -> step) |> List.distinct

            span.Tag("rpggen.waited_from", String.concat ", " steps)
            do! Voice.hurried engraver.Voice (idle engraver)
        }

/// The engraver, also writing each story's chronicle entry when one is due (#29), after the page's picture and cover.
let withChronicler (chronicler: Chronicles.Chronicler) (engraver: Engraver) =
    { engraver with
        Chronicler = Some chronicler }

/// The engraver, also moving each story's notebook on after every page (#30), last of all.
let withPlotter (plotter: Plots.Plotter) (engraver: Engraver) = { engraver with Plotter = Some plotter }

/// The engraver, with the plot step that asks no model: what a page did for the story is not lost with its answers.
let withLastResort (plotter: Plots.Plotter) (engraver: Engraver) =
    { engraver with
        LastResort = Some plotter }

/// The writer's own PageReady is held until the page is stored, so PageReady always means "stored".
let private held (emit: Emit) (event: Shared.TurnEvent) =
    match event with
    | Shared.PageReady _ -> ()
    | other -> emit other

/// Work after page `number` was stored: a step that throws is logged, answers `missing` and never fails the page (#241).
let private afterStored
    (engraver: Engraver)
    (header: StoryHeader)
    (number: int)
    (missing: 'result)
    (step: string)
    (work: unit -> Task<'result>)
    =
    task {
        try
            return! work ()
        with error ->
            engraver.Log(
                Log.because $"story {header.Id}, page {number}: {step} failed after the page was stored" error.Message
            )

            return missing
    }

/// The step that comes after all that a page shows: voices for later pages.
let private newVoices = "new voices"

/// A page of this story is still drawn, read or noted: the page has not been told all that its last steps find. Not once
/// only the voices for later pages are made.
let isUnfinished (engraver: Engraver) (story: string) =
    engraver.Doing.Values |> Seq.exists (fun (id, step, _) -> id = story && step <> newVoices)

/// The last steps of a stored page (`page`, the last of `pages`): its picture, its reading if it is `readAloud`, the
/// chronicle entry when one is due (#29), the plot step (#30), then the voices of new people (#445).
/// Each on the server's own time (a reader who leaves does not cancel it; ComfyUI's own timeouts bound the picture, Chronicles.recorder and Plots.recorder the rest). A
/// step that fails is logged, and the steps after it still run.
let private lastSteps
    (engraver: Engraver)
    (root: Store.StoriesRoot)
    (header: StoryHeader)
    (pages: Page list)
    (page: Page)
    (readAloud: bool)
    (emit: Emit)
    =
    task {
        // Off the GPU while drawing (Voice.quietWhile); a throw is the picture's Error.
        let drawn (kind: string) (work: CancellationToken -> Task<Result<'result, string>>) =
            task {
                use span = Telemetry.workSpan kind

                try
                    let! made = Voice.quietWhile engraver.Voice engraver.Log (fun () -> work CancellationToken.None)

                    if Result.isError made then
                        span.Fail "none was made"

                    return made
                with error ->
                    span.Fail "none was made"
                    return Error error.Message
            }

        let story: Store.Story = { Header = header; Pages = pages }

        let draw (illustrator: Illustrator) =
            task {
                match! drawn "picture" (illustrator story page.Number) with
                | Ok illustration ->
                    for doubt in doubts illustration do
                        engraver.Log(
                            Log.because $"story {header.Id}, page {page.Number}: picture made, with a doubt" doubt
                        )

                    let recorded = picture page.Number illustration

                    match Store.appendPicture root header.Id recorded with
                    | Ok() ->
                        emit (Shared.PictureReady recorded)
                        Telemetry.sinceReady Telemetry.timeToPicture
                    | Error error ->
                        engraver.Log(
                            Log.because $"story {header.Id}, page {page.Number}: picture made, but not kept" error
                        )

                    // The cover, behind the page's picture and only after one was made (a ComfyUI that cannot
                    // draw pages costs no second wait). Still under this drawing, so turns wait for it too.
                    match engraver.Covers with
                    | Some artist when not (hasCover root header.Id) ->
                        emit (Shared.Stage "covering")

                        match! drawn "cover" (artist story) with
                        | Ok cover ->
                            for doubt in doubts cover do
                                engraver.Log(Log.because $"story {header.Id}: cover made, with a doubt" doubt)
                        | Error error -> engraver.Log(Log.because $"story {header.Id}: no cover" error)

                        emit (Shared.Stage "noting")
                    | _ -> ()
                | Error error ->
                    if error.StartsWith Illustrate.noRoom then
                        engraver.NoRoom[(header.Id, page.Number)] <- ()

                    // The page stops telling of a picture to come: the reading and the rest may take a while yet (#479).
                    emit (Shared.Stage "undrawn")
                    engraver.Log(Log.because $"story {header.Id}, page {page.Number}: no picture" error)
            }

        let key = Guid.NewGuid()

        let run =
            Activity.Current |> Option.ofObj |> Option.map _.Context |> Option.defaultValue (ActivityContext())

        let at (step: string) = engraver.Doing[key] <- (header.Id, step, run)
        let after step work = afterStored engraver header page.Number () step work

        use _done =
            { new IDisposable with
                member _.Dispose() = engraver.Doing.TryRemove key |> ignore }

        at "picture"

        do!
            after "the picture" (fun () ->
                task {
                    match engraver.Illustrator with
                    | Some illustrator ->
                        emit (Shared.Stage "illustrating")
                        do! draw illustrator
                    | None -> ()
                })

        if readAloud then
            at "reading"
            do! after "the reading" (fun () -> Voice.readNew engraver.Voice header.Id pages)

        at "chronicle"

        // The chronicle entry, when one is due (#29): after the picture and the reading, so the chronicler never runs
        // beside FLUX.3, nor beside the voice but for the end of a sentence when the player goes on.
        let! entry =
            afterStored engraver header page.Number None "the chronicle" (fun () ->
                task {
                    match engraver.Chronicler with
                    | Some chronicler -> return! chronicler header pages
                    | None -> return None
                })

        do! after "showing the chronicle" (fun () -> task { entry |> Option.iter (Shared.ChronicleReady >> emit) })

        // The pages as they are stored now: the new chronicle entry on its page.
        let chronicled =
            pages
            |> List.map (fun written ->
                match entry with
                | Some line when line.Number = written.Number ->
                    { written with
                        Chronicle = Some line.Chronicle }
                | _ -> written)

        at "notes"

        // The DM's notebook (#30), last: the plot step reads the page just stored, with its chronicle entry (#164), as
        // the eval runner's does. Nothing is sent to the page.
        do!
            after "the plot step" (fun () ->
                task {
                    match engraver.Plotter with
                    | Some plotter -> do! plotter header chronicled (fun () -> emit (Shared.Stage "planning"))
                    | None -> ()
                })

        // The voices of new people (#445), last: the plot step may have written the look a voice is made from, so the pages
        // are read as they are stored now. A player who goes on ends this at once. None while nobody wants to hear them.
        if readAloud && Voice.isWanted engraver.Voice then
            at newVoices

            // What the plot step found out (a shop, the book's end) is shown now, not after the voices (#479).
            do! after "telling of the notes" (fun () -> task { emit (Shared.Stage "noted") })

            do!
                after "making voices" (fun () ->
                    task {
                        match Store.load root header.Id with
                        | Ok stored -> do! Voice.makeAhead engraver.Voice header.Id stored.Pages
                        | Error error ->
                            engraver.Log(Log.because $"story {header.Id}, page {page.Number}: no voices made" error)
                    })
    }

/// `work` with everyone who waits for what is in `sink` waiting for it. Registered before it starts.
let private registered (sink: ConcurrentDictionary<Guid, Task>) (work: unit -> Task<'result>) =
    task {
        let finished = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
        let key = Guid.NewGuid()
        sink[key] <- finished.Task

        try
            return! work ()
        finally
            sink.TryRemove key |> ignore
            finished.SetResult()
    }

/// `work` with everyone in `settled` waiting for it. It must not itself wait in `settled`.
let drawing (engraver: Engraver) (work: unit -> Task<'result>) = registered engraver.Drawing work

/// The newest look of `who` painted, because the reader looks at them (#328): true once their portrait is there. It begins when no
/// page is written, drawn, read or noted (`isWriting`: a turn has the pen), and not when the reader has left by then (`ct`, which throws).
/// Once begun it is finished on the server's time, and a turn sent meanwhile waits for it. `load`: the story as it is at that moment, if
/// `who` may be seen in it.
let paintPortrait
    (engraver: Engraver)
    (root: Store.StoriesRoot)
    (load: unit -> Result<Store.Story, string>)
    (isWriting: unit -> Task<bool>)
    (who: CharacterId)
    (ct: CancellationToken)
    =
    let paint (artist: PortraitArtist) (story: Store.Story) =
        task {
            use span = Telemetry.workSpan "portrait"

            let! made =
                Voice.quietUnless ct engraver.Voice engraver.Log (fun () ->
                    task {
                        ct.ThrowIfCancellationRequested()

                        try
                            return! artist story who CancellationToken.None
                        with error ->
                            return Error error.Message
                    })

            match made with
            | Ok illustration ->
                for doubt in doubts illustration do
                    engraver.Log(Log.because $"story {story.Header.Id}: a portrait painted, with a doubt" doubt)
            | Error error ->
                span.Fail "none was made"
                engraver.Log(Log.because $"story {story.Header.Id}: no portrait of a trader" error)

            // Another tab may have torn the page out meanwhile: whoever comes in their place would get this face.
            let isKept (path: string) =
                Store.load root story.Header.Id
                |> Result.exists (fun now -> (Portraits.allPaths now.Pages).Contains path)

            return
                match newestPortrait story who with
                | Some path when made.IsOk && not (isKept path) ->
                    File.Delete(Path.Combine(Store.folder root story.Header.Id, path))
                    false
                | _ -> made.IsOk
        }

    task {
        match engraver.Portraits with
        | None -> return false
        | Some artist ->
            do! engraver.Easel.WaitAsync ct

            try
                do! (idle engraver).WaitAsync ct

                return!
                    registered engraver.Painting (fun () ->
                        task {
                            // A deal has the pen for a moment only.
                            let! isBusy =
                                task {
                                    match! isWriting () with
                                    | false -> return false
                                    | true ->
                                        do! Task.Delay(500, ct)
                                        return! isWriting ()
                                }

                            match load () with
                            | Ok story when hasPortrait root story who -> return true
                            | Ok story when not isBusy && engraver.Drawing.IsEmpty -> return! paint artist story
                            | _ -> return false
                        })
            finally
                engraver.Easel.Release() |> ignore
    }

/// `work` paints a sketch for the character library's form, as a portrait is painted at a counter: one at a time, when no
/// picture is being drawn, with the voice parked, and a turn sent meanwhile waits for it. `ct` calls it off; `work` minds it too.
let sketching (engraver: Engraver) (work: unit -> Task<'result>) (ct: CancellationToken) : Task<'result> =
    task {
        do! engraver.Easel.WaitAsync ct

        try
            do! (idle engraver).WaitAsync ct

            return! registered engraver.Painting (fun () -> Voice.quietUnless ct engraver.Voice engraver.Log work)
        finally
            engraver.Easel.Release() |> ignore
    }

/// Store a written page and show it, then its last steps (`lastSteps`). `letGo` runs once they are over (a turn gives
/// back the story's pen there), before anyone waiting in `settled` goes on.
let private storeThenPicture
    (engraver: Engraver)
    (root: Store.StoriesRoot)
    (header: StoryHeader)
    (before: Page list)
    (page: Page)
    (letGo: unit -> unit)
    (emit: Emit)
    : Task<Result<Page, string>> =
    // The page keeps where its new places stand on the map (#340).
    let page =
        { page with
            Events = page.Events @ (Chart.drawn (before @ [ page ]) |> Option.toList) }

    let storeAndShow () =
        task {
            match Store.append root header.Id page with
            | Error error -> return Error error
            | Ok() ->
                Telemetry.pageReady ()

                do!
                    afterStored engraver header page.Number () "showing the page" (fun () ->
                        task { emit (Shared.PageReady page) })

                do!
                    afterStored engraver header page.Number () "the library's portraits" (fun () ->
                        task { engraver.Made header.Id (before @ [ page ]) })

                return Ok page
        }

    // Registered before the page is stored: whoever finds the page finds its last steps to wait for, even when there are
    // none (the reader has the page before the pen is let go, #361).
    drawing engraver (fun () ->
        task {
            match! storeAndShow () with
            | Error error -> return Error error
            | Ok page ->
                try
                    do! lastSteps engraver root header (before @ [ page ]) page true emit
                finally
                    letGo ()

                return Ok page
        })

/// The last page's last steps, if the server stopped before they were done (#324): its picture, its chronicle entry and
/// its plot step, before the next turn builds on it. The plot step is the last of them and always records a line once it
/// has run (Plots.recorder), so a page with one is done and nothing is run twice. A page that missed only its picture
/// (ComfyUI was away) has one too and stays without, unless FLUX.3 had no room (#34): that picture alone is tried once
/// more. A plot step that fails here too is done by code alone (`withLastResort`), for no later page asks again who was met or
/// which event was reached on this one. The old page is not read aloud. True when there was work to do:
/// the story must be loaded again.
let finishLastPage
    (engraver: Engraver)
    (root: Store.StoriesRoot)
    (header: StoryHeader)
    (pages: Page list)
    (emit: Emit)
    =
    task {
        let finish (page: Page) (engraver: Engraver) =
            task {
                // The reader waits for their new page, and is told so once: the old one's own stages are not told, but that an
                // act is being written, which is long.
                let quietly (event: Shared.TurnEvent) =
                    if not event.IsStage || event = Shared.Stage "planning" then
                        emit event

                let undrawn =
                    { engraver with
                        Illustrator = engraver.Illustrator |> Option.filter (fun _ -> page.Image.IsNone)
                        // Once only.
                        NoRoom = ConcurrentDictionary() }

                emit (Shared.Stage(if undrawn.Illustrator.IsSome then "waiting" else "noting"))

                use _span = Telemetry.workSpan "lastpage"
                do! drawing engraver (fun () -> lastSteps undrawn root header pages page false quietly)
                return true
            }

        match engraver.Plotter, List.tryLast pages with
        | Some _, Some page when page.Plotted.IsNone ->
            let! _ = finish page engraver

            let isLeft (story: Store.Story) = story.Pages |> List.tryLast |> Option.exists _.Plotted.IsNone

            match engraver.LastResort, Store.load root header.Id with
            | Some plotter, Ok story when isLeft story ->
                do!
                    afterStored engraver header page.Number () "the plot step by code alone" (fun () ->
                        plotter header story.Pages ignore)
            | _ -> ()

            return true
        | _, Some page when page.Image.IsNone && fst (engraver.NoRoom.TryRemove((header.Id, page.Number))) ->
            return!
                finish
                    page
                    { engraver with
                        Chronicler = None
                        Plotter = None }
        | _ -> return false
    }

/// What a page can miss because the program that makes it was down.
type Missed =
    | Picture
    | Reading

/// Make what page `number` of a story has missed (#594), because the reader asked: a page that has it already is left as it
/// is. `letGo` as in `storeThenPicture`. The reading is told over the voice's socket.
let makeMissed
    (engraver: Engraver)
    (root: Store.StoriesRoot)
    (story: Store.Story)
    (number: int)
    (missed: Missed)
    (letGo: unit -> unit)
    (emit: Emit)
    : Task<Result<unit, string>> =
    drawing engraver (fun () ->
        task {
            try
                match story.Pages |> List.tryFind (fun page -> page.Number = number), missed with
                | None, _ -> return Error $"the story has no page {number}"
                | Some page, _ when Store.isLost page ->
                    return Error $"page {number} was damaged, and its words are lost"
                | Some _, Picture when engraver.Illustrator.IsNone -> return Error "pictures are turned off"
                | Some _, Reading when not (Voice.isOn engraver.Voice) -> return Error "the voice is turned off"
                | Some page, Picture ->
                    if page.Image.IsNone then
                        let onlyDrawing =
                            { engraver with
                                Chronicler = None
                                Plotter = None
                                NoRoom = ConcurrentDictionary() }

                        do! lastSteps onlyDrawing root story.Header story.Pages page false emit

                    return Ok()
                | Some page, Reading ->
                    if page.Audio.IsNone then
                        do!
                            story.Pages
                            |> List.takeWhile (fun earlier -> earlier.Number <= number)
                            |> Voice.readPage engraver.Voice story.Header.Id

                    return Ok()
            finally
                letGo ()
        })

/// A story was deleted: what was remembered of its pages goes.
let forget (engraver: Engraver) (story: string) =
    for id, number in engraver.NoRoom.Keys do
        if id = story then
            engraver.NoRoom.TryRemove((id, number)) |> ignore

/// False with pictures off (`--comfy off`).
let areOn (engraver: Engraver) = engraver.Illustrator.IsSome

/// The last page's picture will still be drawn: now, or by `finishLastPage` before the next turn (#363). False with
/// pictures off.
let plateToCome (engraver: Engraver) (pages: Page list) =
    engraver.Illustrator.IsSome
    && pages |> List.tryLast |> Option.exists (fun page -> page.Image.IsNone && page.Plotted.IsNone)

/// Write a page (an opening), then `storeThenPicture`.
let pageThenPicture engraver root header before write letGo (emit: Emit) (ct: CancellationToken) =
    task {
        match! write (held emit) ct with
        | Ok page -> return! storeThenPicture engraver root header before page letGo emit
        | Error error -> return Error error
    }

/// Take a turn, then `storeThenPicture` for its page. When the DM asks instead (#224), or the words are for the DM, nothing is stored or drawn: the DM's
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
        | Ok(Shared.AsksDm put) ->
            emit (Shared.PutToDm put)
            return Ok(Shared.AsksDm put)
        | Error error -> return Error error
    }
