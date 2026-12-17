/// The `rulings` command: the rulings set.
module RPGGen.Eval.RulingsCommand

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

/// `set`: the set file's name (ResolverSet.setName).
/// The rulings set (#181, docs/design/rulings-questions.md): each item's ruling by its words and by its question
/// (`SideQuestions.askRuling`). `--words`: the words alone, no model (the baseline). Lay on Hands items score the words in
/// both arms (nothing asks about them).
/// `setFile`: the set's file name. `probe`: the probe items in place of the set. `words`: the words alone, no model.
let run (setFile: string) (probe: bool) (words: bool) (repeats: int) (label: string) =
    task {
        let items =
            if probe then
                RulingsSet.probes
            else
                RulingsSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", setFile))

        match RulingsSet.problems items with
        | _ :: _ as problems ->
            problems |> List.iter (eprintfn "%s")
            return 2
        | [] when words ->
            RulingsSet.lines (RulingsSet.wordsOnly items) |> List.iter (printfn "%s")
            return 0
        | [] ->
            use http = Cassette.httpClient Cassette.Live
            let engine = Shared.create http Llm.defaults
            let runId = RunsRoot.runId label
            let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
            Directory.CreateDirectory folder |> ignore
            let! mode = ModelGuard.detect "before the run"
            let! model = Runner.loadedModel http
            printfn "rulings run %s (%s): %d items x %d repeats; model %A" runId setFile items.Length repeats model

            let ask world (action: RPGGen.Core.PlannedAction) =
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before a ruling question: {action.Intent}"
                    return! SideQuestions.askRuling engine world action Threading.CancellationToken.None
                }

            let! outcomes = RulingsSet.run ask items repeats (printfn "%s")

            if probe then
                for outcome in outcomes do
                    printfn "%s: %s" outcome.Item.Ruling (RulingsSet.oddsText outcome.Odds)


            for outcome in outcomes do
                Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome

            let report =
                {| RunId = runId
                   Repeats = repeats
                   Settings = ModelGuard.recorded mode
                   Summary = RulingsSet.summarise outcomes |}

            File.WriteAllText(
                Path.Combine(folder, "summary.json"),
                JsonSerializer.Serialize(report, Runner.reportOptions)
            )

            printfn ""
            RulingsSet.lines outcomes |> List.iter (printfn "%s")
            printfn "written: %s" folder
            return 0
    }
