/// The `labelled` command: the Interpreter against the labelled set.
module RPGGen.Eval.LabelledCommand

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

/// `set`: the set file's name (Labelled.setName).
let run (set: string) (repeats: int) (label: string) =
    task {
        let items =
            Labelled.playItems (PlayItems.folder Context.repoRoot) set
            |> Option.defaultWith (fun () ->
                Labelled.load (Path.Combine(Context.repoRoot, "evals", "labelled", set + ".json")))

        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let runId = RunsRoot.runId label
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
        Directory.CreateDirectory folder |> ignore
        let! mode = ModelGuard.detect "before the run"
        let! model = Runner.loadedModel http

        printfn
            "labelled run %s: %d items x %d repeats; model %A; mode %s"
            runId
            items.Length
            repeats
            model
            (ModelGuard.modeName mode)

        let! outcomes = Labelled.run (ModelGuard.live mode) engine items repeats (printfn "%s")

        for outcome in outcomes do
            Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome

        let summary = Labelled.summarise outcomes

        let report =
            {| RunId = runId
               Set = set
               Repeats = repeats
               Settings = ModelGuard.recorded mode
               Summary = summary
               Readable =
                {| Accuracy = Stats.format summary.Accuracy
                   MissedRoll = Stats.format summary.MissedRoll
                   FalseRoll = Stats.format summary.FalseRoll
                   FalseRefusal = Stats.format summary.FalseRefusal
                   ImpossibleAccepted = Stats.format summary.ImpossibleAccepted
                   Unsplit = Stats.format summary.Unsplit
                   FalseLink = Stats.format summary.FalseLink
                   FalseThing = Stats.format summary.FalseThing
                   ByClass =
                    summary.ByClass |> List.map (fun (labelClass, ratio) -> $"{labelClass}: {Stats.format ratio}") |}
               Misses =
                outcomes
                |> List.filter (fun outcome -> not outcome.Correct)
                |> List.map (fun outcome ->
                    {| Input = outcome.Item.Input
                       Label = outcome.Item.Label
                       Got = outcome.Actions |> List.map (fun action -> Json.serialize action.Kind)
                       Links = outcome.Interpreted |> Option.bind _.Links |> Option.map Json.serialize |}) |}

        let json = JsonSerializer.Serialize(report, Runner.reportOptions)
        File.WriteAllText(Path.Combine(folder, "summary.json"), json)
        printfn "\n%s" (JsonSerializer.Serialize(report.Readable, Runner.reportOptions))
        printfn "written: %s" folder
        return 0
    }
