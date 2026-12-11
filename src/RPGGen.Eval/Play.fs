/// Play a scripted story through the real pipeline and print every stage (smoke test and cassette recorder).
module RPGGen.Eval.Play

open System
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

let script = Samples.smokeScript

let print (event: Pipeline.TurnEvent) =
    match event with
    | Pipeline.Stage stage -> printfn "  [%s]" stage
    | Pipeline.Interpreted actions ->
        actions
        |> List.iter (fun action -> printfn "  action: %s -> %s" action.Intent (Json.serialize action.Kind))
    | Pipeline.Rolled text -> printfn "%s" text
    | Pipeline.Resolved(beat, summary, rejected, _) ->
        printfn "  beat: %s\n  summary: %s (rejected %d)" beat summary rejected
    | Pipeline.NarrationDelta delta -> Console.Write delta
    | Pipeline.PageReady page ->
        printfn "\n  ops: %s" (String.Join("; ", page.Requested |> List.map Json.serialize))

        for rejection in page.Rejected do
            printfn "  REJECTED %s: %s" (Json.serialize rejection.Op) (String.Join("; ", rejection.Errors))

        let timings = page.Timings |> Seq.map (fun (KeyValue(stage, seconds)) -> $"{stage} {seconds:F1}s")
        printfn "  timings: %s" (String.Join(", ", timings))
    | Pipeline.PictureReady picture -> printfn "  picture: %s" picture.Image
    | Pipeline.ChronicleReady line -> printfn "  chronicle after page %d: %s" line.Number line.Chronicle.ThesePages
    | Pipeline.Failed error -> printfn "  FAILED: %s" error

/// `script`: the inputs to play (Samples.smokeScript, or a file given with --script). `setup`: ops decided onto the
/// opening page (Samples.skirmishSetup for the `skirmish` cassette; none otherwise).
let run (mode: Cassette.Mode) (storiesRoot: string) (setup: Op list) (script: string list) =
    task {
        use http = Cassette.httpClient mode
        let engine = Pipeline.create http Llm.defaults
        let stories = Store.StoriesRoot storiesRoot
        let ct = CancellationToken.None

        let now = DateTimeOffset.UtcNow

        let header id =
            { LogVersion = Store.currentLogVersion
              Id = id
              Title = Samples.compass.Bible.Title
              Seed = 42UL
              Created = now
              Parent = None
              Style = None
              Difficulty = None }

        match Store.createUnique stories header (Store.newStoryId "smoke" now) with
        | Error error ->
            printfn "cannot create the story: %s" error
            return 1
        | Ok header ->
            printfn "== page 0"

            let! opened = Pipeline.opening engine Samples.compass print ct

            match opened |> Result.bind (Samples.withSetup setup) with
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
                printfn "\n== final state\n%s" (Prompts.stateSlice world [])
                printfn "story saved: %s" (Store.folder stories header.Id)
                return failures
    }
