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

/// ComfyUI at `address`, with nvidia-smi for the GPU memory checks around each page.
let comfy (root: Store.StoriesRoot) (address: Uri) : Illustrator =
    // One client for the server's life. Each HTTP exchange is short; Comfy.wait bounds the whole image.
    let client = Comfy.client (new HttpClient()) { Comfy.defaults with Address = address }
    fun story number ct -> Illustrate.page client Gpu.used root story number ct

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
/// picture (or without, when it could not be made). `log` hears why a picture is missing.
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
                        return! illustrator story page.Number ct
                    with error ->
                        return Error error.Message
                }

            let finished =
                match drawing with
                | Ok illustration -> attach illustration page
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
