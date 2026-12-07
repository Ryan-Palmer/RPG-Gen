/// Play a scripted story through the real pipeline and print every stage (smoke test and cassette recorder).
module RPGGen.Eval.Play

open System
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let script =
    [ "Mira looks around the beach for a way up to the cave, and Bram keeps an eye on the woods."
      "Mira climbs the slick cliff to the ledge while Bram holds the rope below."
      "Bram climbs up after her using the rope."
      "We go into the cave with Bram's lantern lit and search it."
      "Mira tries to pick the lock of anything locked she finds." ]

let print (e: Pipeline.TurnEvent) =
    match e with
    | Pipeline.Stage s -> printfn "  [%s]" s
    | Pipeline.Interpreted acts -> acts |> List.iter (fun a -> printfn "  action: %s -> %s" a.Intent (Json.serialize a.Kind))
    | Pipeline.Rolled t -> printfn "%s" t
    | Pipeline.Resolved(beat, summary, rejected) -> printfn "  beat: %s\n  summary: %s (rejected %d)" beat summary rejected
    | Pipeline.NarrationDelta d -> Console.Write d
    | Pipeline.PageReady p ->
        printfn "\n  ops: %s" (String.Join("; ", p.Requested |> List.map Json.serialize))

        for r in p.Rejected do
            printfn "  REJECTED %s: %s" (Json.serialize r.Op) (String.Join("; ", r.Errors))

        printfn "  timings: %s" (String.Join(", ", p.Timings |> Seq.map (fun kv -> $"{kv.Key} {kv.Value:F1}s")))
    | Pipeline.Failed e -> printfn "  FAILED: %s" e

let run (mode: Cassette.Mode) (storiesRoot: string) =
    task {
        use http = Cassette.httpClient mode
        let engine = Pipeline.create http Llm.defaults
        let store = Store.Store storiesRoot
        let ct = CancellationToken.None

        let header =
            { LogVersion = Store.currentLogVersion
              Id = Store.newStoryId "smoke" DateTimeOffset.Now
              Title = Samples.compass.Bible.Title
              Seed = 42UL
              Created = DateTimeOffset.Now }

        store.Create header
        printfn "== page 0"

        match! Pipeline.opening engine Samples.compass print ct with
        | Error e ->
            printfn "opening failed: %s" e
            return 1
        | Ok p0 ->
            store.Append(header.Id, p0)
            let mutable pages = [ p0 ]
            let mutable failures = 0

            for input in script do
                printfn "\n== page %d: %s" pages.Length input

                match! Pipeline.turn engine header pages input print ct with
                | Ok p ->
                    store.Append(header.Id, p)
                    pages <- pages @ [ p ]
                | Error e ->
                    failures <- failures + 1
                    printfn "  TURN FAILED: %s" e

            let w = Evolve.ofPages pages
            printfn "\n== final state\n%s" (Prompts.stateSlice w [])
            printfn "story saved: %s" (store.Folder header.Id)
            return failures
    }
