/// The `labelled --set fight-orders` command: the fight orders set.
module RPGGen.Eval.FightOrdersCommand

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

/// The fight orders set (#105, docs/evals.md § 2b): each item's player line through the combat Interpreter
/// (`Interpret.interpretOrders`) on its mid-fight fixture, the orders mapped to `FightOrders.Answered`, then scored.
/// `set`: the set file's name (FightOrders.setName).
let run (set: string) (repeats: int) (label: string) =
    task {
        let items = FightOrders.load (Path.Combine(Context.repoRoot, "evals", "labelled", set + ".json"))

        match items |> List.collect FightOrders.problems with
        | _ :: _ as problems ->
            problems |> List.iter (eprintfn "%s")
            return 2
        | [] ->
            use http = Cassette.httpClient Cassette.Live
            let engine = Shared.create http Llm.defaults
            let runId = RunsRoot.runId label
            let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
            Directory.CreateDirectory folder |> ignore
            let! mode = ModelGuard.detect "before the run"
            let! model = Runner.loadedModel http
            printfn "fight orders run %s: %d items x %d repeats; model %A" runId items.Length repeats model

            let! outcomes =
                FSharp.Control.TaskSeq.ofList
                    [ for repeat in 1..repeats do
                          for item in items -> repeat, item ]
                |> FSharp.Control.TaskSeq.mapAsync (fun (repeat, item) ->
                    task {
                        do! ModelGuard.ensure (ModelGuard.live mode) $"before item (repeat {repeat}): {item.Input}"
                        let world = Fixtures.world item.Fixture

                        let! answered =
                            task {
                                try
                                    match world.Combat with
                                    | None -> return Error $"'{item.Fixture}' has no fight"
                                    | Some fight ->
                                        let view = Interpret.view world []

                                        let! result, _, _ =
                                            Interpret.interpretOrders
                                                engine
                                                world
                                                fight
                                                view
                                                item.Input
                                                Map.empty
                                                Threading.CancellationToken.None

                                        return
                                            result
                                            |> Result.map (fun (actions, trace) ->
                                                FightOrders.answered world actions, trace)
                                with error ->
                                    return Error error.Message
                            }

                        let outcome =
                            { FightOrders.outcome item repeat (answered |> Result.map fst) with
                                Interpreted = answered |> Result.toOption |> Option.bind snd }

                        let right = outcome.Results |> List.forall snd
                        printfn "%s r%d %s" (if right then "ok  " else "MISS") repeat item.Input
                        return outcome
                    })
                |> FSharp.Control.TaskSeq.toListAsync

            for outcome in outcomes do
                Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome

            let report =
                {| RunId = runId
                   Set = set
                   Repeats = repeats
                   Settings = ModelGuard.recorded mode
                   Model = model
                   Readable = FightOrders.readable outcomes
                   Misses =
                    outcomes
                    |> List.filter (fun outcome -> outcome.Results |> List.exists (snd >> not))
                    |> List.map (fun outcome ->
                        {| Input = outcome.Item.Input
                           Repeat = outcome.Repeat
                           Missed = outcome.Results |> List.filter (snd >> not) |> List.map fst
                           Got = outcome.Answers |> List.map Json.serialize
                           Error = outcome.Error |}) |}

            let json = JsonSerializer.Serialize(report, Runner.reportOptions)
            File.WriteAllText(Path.Combine(folder, "summary.json"), json)
            printfn "\n%s" (JsonSerializer.Serialize(report.Readable, Runner.reportOptions))
            printfn "written: %s" folder
            return 0
    }
