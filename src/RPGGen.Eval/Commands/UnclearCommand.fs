/// The `unclear` command: whom the DM asks about on a player's line in a fight (UnclearSet, #297).
module RPGGen.Eval.UnclearCommand

open System.IO
open System.Text.Json
open RPGGen.Engine

let private items (set: string) = UnclearSet.items (Path.Combine(Context.repoRoot, "evals", "labelled")) set

/// `unclear --check`: the set's items per shape, and what is wrong with any (no model). Ids only.
let check (set: string) =
    let items = items set

    for shape, lines in items |> List.groupBy _.Shape do
        let leaving = lines |> List.filter (fun item -> not item.Asks.IsEmpty)
        printfn "%s: %d lines, %d leave a hero out" shape lines.Length leaving.Length

    let problems = items |> List.collect UnclearSet.problems
    problems |> List.iter (printfn "PROBLEM %s")
    if problems.IsEmpty then 0 else 1

/// `unclear [--set blind|orders] [--repeats N] --label L`: each line read as play reads it.
let run (set: string) (repeats: int) (label: string) =
    task {
        let items = items set
        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let runId = RunsRoot.runId label
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
        Directory.CreateDirectory folder |> ignore
        let! mode = ModelGuard.detect "before the run"

        printfn
            "unclear run %s: set %s, %d items x %d repeats; mode %s"
            runId
            set
            items.Length
            repeats
            (ModelGuard.modeName mode)

        let! outcomes = UnclearSet.run (ModelGuard.live mode) engine items repeats (printfn "%s")

        for outcome in outcomes do
            Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome

        let summary = UnclearSet.summarise outcomes

        let report =
            {| RunId = runId
               Set = set
               Repeats = repeats
               Settings = ModelGuard.recorded mode
               Summary = summary
               Readable =
                {| Needless = Stats.format summary.Needless
                   Caught = Stats.format summary.Caught
                   CaughtByShape =
                    summary.CaughtByShape |> List.map (fun (shape, ratio) -> $"{shape}: {Stats.format ratio}")
                   NeedlessIds = summary.NeedlessIds
                   MissedIds = summary.MissedIds
                   NobodyIds = summary.NobodyIds
                   Errors = summary.Errors
                   QuestionSecondsP50 = summary.QuestionSeconds |} |}

        File.WriteAllText(Path.Combine(folder, "summary.json"), JsonSerializer.Serialize(report, Runner.reportOptions))
        printfn "\n%s" (JsonSerializer.Serialize(report.Readable, Runner.reportOptions))
        printfn "written: %s" folder
        return 0
    }
