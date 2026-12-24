/// Play a scripted story through the real pipeline and print every stage (smoke test and cassette recorder).
module RPGGen.Eval.Play

open System
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

let script = Samples.smokeScript

let print (event: Shared.TurnEvent) =
    match event with
    | Shared.Stage stage -> printfn "  [%s]" stage
    | Shared.Interpreted actions ->
        actions
        |> List.iter (fun action -> printfn "  action: %s -> %s" action.Intent (Json.serialize action.Kind))
    | Shared.Rolled text -> printfn "%s" text
    | Shared.Resolved(beat, summary, rejected, _) ->
        printfn "  beat: %s\n  summary: %s (rejected %d)" beat summary rejected
    | Shared.NarrationDelta delta -> Console.Write delta
    | Shared.PageReady page ->
        printfn "\n  ops: %s" (String.Join("; ", page.Requested |> List.map Json.serialize))

        for rejection in page.Rejected do
            printfn "  REJECTED %s: %s" (Json.serialize rejection.Op) (String.Join("; ", rejection.Errors))

        let timings = page.Timings |> Seq.map (fun (KeyValue(stage, seconds)) -> $"{stage} {seconds:F1}s")
        printfn "  timings: %s" (String.Join(", ", timings))
    | Shared.PictureReady picture -> printfn "  picture: %s" picture.Image
    | Shared.ChronicleReady line -> printfn "  chronicle after page %d: %s" line.Number line.Chronicle.ThesePages
    | Shared.Questioned(question, _) -> printfn "  the DM asks: %s" question
    | Shared.Failed error -> printfn "  FAILED: %s" error

/// The compass opening with setup ops decided onto it (Samples.skirmishSetup for the `skirmish` cassette; none otherwise).
let compass (setup: Op list) (engine: Shared.Engine) =
    task {
        let! opened = Pipeline.opening engine Samples.compass print CancellationToken.None
        return opened |> Result.bind (Samples.withSetup setup)
    }

/// `start`: the opening page. `script`: the inputs to play (Samples.smokeScript, or a file given with --script).
let run
    (mode: Cassette.Mode)
    (storiesRoot: string)
    (start: Shared.Engine -> Threading.Tasks.Task<Result<Page, string>>)
    (seed: uint64)
    (script: string list)
    =
    task {
        use http = Cassette.httpClient mode
        let engine = Shared.create http Llm.defaults
        let stories = Store.StoriesRoot storiesRoot
        let ct = CancellationToken.None

        let now = DateTimeOffset.UtcNow

        let header id =
            { LogVersion = Store.currentLogVersion
              Id = id
              Title = Samples.compass.Bible.Title
              Seed = seed
              Created = now
              Parent = None
              Style = None
              Difficulty = None
              Follows = None }

        match Store.createUnique stories header (Store.newStoryId "smoke" now) with
        | Error error ->
            printfn "cannot create the story: %s" error
            return 1
        | Ok header ->
            printfn "== page 0"

            let! opened = start engine

            match opened with
            | Error error ->
                printfn "opening failed: %s" error
                return 1
            | Ok opening ->
                let store page =
                    match Store.append stories header.Id page with
                    | Ok() -> ()
                    | Error error -> printfn "  NOT STORED: %s" error

                store opening

                // One input at a time, in order: each turn sees the pages before it.
                let! pages, failures =
                    TaskSeq.ofList script
                    |> TaskSeq.foldAsync
                        (fun (pages: Page list, failures: int) input ->
                            task {
                                printfn "\n== page %d: %s" pages.Length input

                                match! Pipeline.turn engine header pages input print ct with
                                | Ok page ->
                                    store page
                                    return pages @ [ page ], failures
                                | Error error ->
                                    printfn "  TURN FAILED: %s" error
                                    return pages, failures + 1
                            })
                        ([ opening ], 0)

                let world = Evolve.ofPages pages
                printfn "\n== final state\n%s" (Slice.stateSlice world [])
                printfn "story saved: %s" (Store.folder stories header.Id)
                return failures
    }
