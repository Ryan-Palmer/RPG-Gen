/// The `resolver-labelled` command: the Resolver against its labelled set.
module RPGGen.Eval.ResolverCommand

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

let run (set: string) (repeats: int) (label: string) =
    task {
        let items =
            ResolverSet.playItems (PlayItems.folder Context.repoRoot) set
            |> Option.defaultWith (fun () ->
                ResolverSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", set + ".json")))

        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let runId = RunsRoot.runId label
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
        Directory.CreateDirectory folder |> ignore
        let! mode = ModelGuard.detect "before the run"
        let! model = Runner.loadedModel http

        printfn
            "resolver labelled run %s: %d items x %d repeats; model %A; mode %s"
            runId
            items.Length
            repeats
            model
            (ModelGuard.modeName mode)

        let! outcomes = ResolverSet.run (ModelGuard.live mode) engine items repeats (printfn "%s")

        for outcome in outcomes do
            Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome

        let summary = ResolverSet.summarise outcomes

        let report =
            {| RunId = runId
               Set = set
               Repeats = repeats
               Settings = ModelGuard.recorded mode
               Summary = summary
               Readable =
                {| Accuracy = Stats.format summary.Accuracy
                   ByLabel = summary.ByLabel |> List.map (fun (kind, ratio) -> $"{kind}: {Stats.format ratio}") |}
               Misses =
                outcomes
                |> List.collect (fun outcome ->
                    outcome.Results
                    |> List.filter (snd >> not)
                    |> List.map (fun (missed, _) ->
                        {| Input = outcome.Item.Input
                           Label = missed
                           Beat = outcome.Beat
                           Ops = outcome.Ops |> List.map Json.serialize |})) |}

        File.WriteAllText(Path.Combine(folder, "summary.json"), JsonSerializer.Serialize(report, Runner.reportOptions))
        printfn "\n%s" (JsonSerializer.Serialize(report.Readable, Runner.reportOptions))
        printfn "written: %s" folder
        return 0
    }
