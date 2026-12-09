/// Pictures for new pages (Phase 3). After the backend writes a page and before the server stores it, the
/// illustrator draws the page's plate (and any missing portraits of its cast) into the story folder. The page is
/// then stored and shown once, with its picture. A picture that cannot be made never costs the page: the page is
/// stored without one and the reason goes to the server's log.
module RPGGen.Server.Pictures

open System
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Backend

/// Draw page `number` of the story (the page is the story's last). Paths in the answer are relative to the story folder.
type Illustrator = Store.Story -> int -> CancellationToken -> Task<Result<Illustrate.Illustration, string>>

/// The illustrator, one page at a time across the whole server. Two stories turning at once would otherwise load
/// FLUX.3 twice, and one page's eviction would pull the model from under the other.
let oneAtATime (illustrator: Illustrator) : Illustrator =
    let turn = new SemaphoreSlim(1, 1)

    fun story number ct ->
        task {
            do! turn.WaitAsync ct

            try
                return! illustrator story number ct
            finally
                turn.Release() |> ignore
        }

/// ComfyUI at `address`, with nvidia-smi for the GPU memory checks around each page, one page at a time.
let comfy (root: Store.StoriesRoot) (address: Uri) : Illustrator =
    // One client for the server's life. Each HTTP exchange is short; Comfy.wait bounds the whole image.
    let client = Comfy.client (new HttpClient()) { Comfy.defaults with Address = address }
    oneAtATime (fun story number ct -> Illustrate.page client Gpu.used root story number ct)

/// The page with its picture: the path, the prompt, and the picture's timings beside the page's own.
let attach (illustration: Illustrate.Illustration) (page: Page) =
    let pictureTimings =
        illustration.Timings
        |> Map.toList
        |> List.map (fun (stage, seconds) ->
            match stage with
            | "page" -> "picture", seconds
            | "free" -> "picture-free", seconds
            | other -> other, seconds) // portrait-<id>

    { page with
        Image = Some illustration.Image
        ImagePrompt = Some illustration.Prompt
        Timings = pictureTimings |> List.fold (fun timings (stage, seconds) -> Map.add stage seconds timings) page.Timings }

/// Run one page writer with pictures: hold back its PageReady, draw the page, then emit one PageReady with the
/// picture (or without, when it could not be made). `log` hears why a picture is missing, or why ComfyUI kept its
/// memory. The picture is drawn on the server's own time, not the request's: a reader who reloads mid-picture still
/// finds the page with its picture (ComfyUI's own timeouts bound the drawing).
let private drawn
    (illustrator: Illustrator)
    (log: string -> unit)
    (header: StoryHeader)
    (before: Page list)
    (write: Emit -> CancellationToken -> Task<Result<Page, string>>)
    (emit: Emit)
    (ct: CancellationToken)
    =
    task {
        let held (event: Pipeline.TurnEvent) =
            match event with
            | Pipeline.PageReady _ -> ()
            | other -> emit other

        match! write held ct with
        | Error error -> return Error error
        | Ok page ->
            emit (Pipeline.Stage "illustrating")

            let story: Store.Story =
                { Header = header
                  Pages = before @ [ page ] }

            let! drawing =
                task {
                    try
                        return! illustrator story page.Number CancellationToken.None
                    with error ->
                        return Error error.Message
                }

            let finished =
                match drawing with
                | Ok illustration ->
                    match illustration.Freed with
                    | Ok _ -> ()
                    | Error error -> log $"story {header.Id}, page {page.Number}: picture made, but {error}"

                    attach illustration page
                | Error error ->
                    log $"story {header.Id}, page {page.Number}: no picture ({error})"
                    page

            emit (Pipeline.PageReady finished)
            return Ok finished
    }

/// The backend with pictures on every page it writes.
let illustrated (illustrator: Illustrator) (log: string -> unit) (backend: Backend) : Backend =
    { backend with
        Opening = fun beginning header emit ct -> drawn illustrator log header [] (backend.Opening beginning header) emit ct
        Turn = fun header pages input emit ct -> drawn illustrator log header pages (backend.Turn header pages input) emit ct }
