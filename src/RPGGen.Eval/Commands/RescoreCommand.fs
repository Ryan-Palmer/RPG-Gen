/// The `rescore` commands: a saved run scored again with this build's code (no model).
module RPGGen.Eval.RescoreCommand

open System
open System.IO
open System.Text.Json
open RPGGen.Engine
open RPGGen.Eval.Scorecard

/// A run's pages, one per line of its pages.jsonl.
let savedPages (folder: string) = Jsonl.read<SavedPage>(Path.Combine(folder, "pages.jsonl"))

/// A set run's outcomes, one per line of its outcomes.jsonl.
let private savedOutcomes<'Outcome> (folder: string) =
    Jsonl.read<'Outcome>(Path.Combine(folder, "outcomes.jsonl")) |> Result.defaultWith failwith

/// ((scenario, seed), (turn failures, transport retries)) in the original scorecard's order.
let private originalCounts (folder: string) =
    let path = Path.Combine(folder, "scorecard.json")

    if not (File.Exists path) then
        []
    else
        use doc = JsonDocument.Parse(File.ReadAllText path)

        match doc.RootElement with
        | Prop "Stories" stories ->
            [ for story in stories.EnumerateArray() do
                  let metrics = story.GetProperty "Metrics"

                  (story.GetProperty("Scenario").GetString() |> string, story.GetProperty("Seed").GetInt32()),
                  (metrics.GetProperty("TurnFailures").GetInt32(), metrics.GetProperty("TransportRetries").GetInt32()) ]
        | _ -> []

/// Every story of the original scorecard, a failed opening too (no pages, #140), then any story with pages the
/// scorecard does not list; each scored again from its saved pages.
let private storyRuns (saved: SavedPage list) (counted: ((string * int) * (int * int)) list) =
    let pages =
        saved
        |> List.groupBy (fun line -> line.Scenario, line.Seed)
        |> List.map (fun (key, lines) -> key, lines |> List.map _.Page)

    let counts = Map.ofList counted
    let pagesOf = Map.ofList pages
    let keys = (counted |> List.map fst) @ (pages |> List.map fst) |> List.distinct

    keys
    |> List.map (fun (scenario, seed) ->
        let failures, retries = counts.TryFind(scenario, seed) |> Option.defaultValue (0, 0)
        let story = pagesOf.TryFind(scenario, seed) |> Option.defaultValue []

        ({ Scenario = scenario
           Seed = seed
           Metrics = Metrics.ofStory story failures retries }
        : StoryRun))

/// Each mark of `overall` on a line of its own, a long one cut short: the file has the whole.
let private printMarks (overall: 'Overall) =
    for mark in JsonSerializer.SerializeToElement(overall, Runner.reportOptions).EnumerateObject() do
        let value = JsonSerializer.Serialize mark.Value
        printfn "  %-26s %s" mark.Name (if value.Length > 400 then value[..399] + "…" else value)

/// `rescore <run> [--out <file>]`: the story metrics recomputed from a saved run's pages with the current code
/// (no model calls), written to `output` (by default `rescore.json` beside the original scorecard, which is left
/// alone). Failures and retries are not in the pages; they come from the original scorecard. Fails on runs whose
/// pages no longer read as `Page` (then `spikes/phase1/recreations.fsx` is the instrument for re-creations).
let story (folder: string) (output: string) =
    let saved = savedPages folder
    let counted = originalCounts folder

    match saved with
    | Error error ->
        eprintfn
            "rescore: %s does not read as the current Page type (%s); use spikes/phase1/*.fsx for old runs"
            folder
            error

        2
    | Ok saved ->
        let runs = storyRuns saved counted
        let runId = Path.GetFileName(Path.TrimEndingDirectorySeparator folder)

        let overall = Scorecard.overall runs

        let rescored =
            {| RunId = runId
               Rescored = RunsRoot.stamp ()
               GitCommit = BuildStamp.current.Commit
               Overall = overall
               ByScenario =
                runs
                |> List.groupBy _.Scenario
                |> List.map (fun (name, stories) ->
                    {| Scenario = name
                       Metrics = Scorecard.overall stories |}) |}

        File.WriteAllText(output, JsonSerializer.Serialize(rescored, Runner.reportOptions))
        printfn "%s: written to %s" runId output
        printMarks overall
        0

/// A saved fight orders run (outcomes.jsonl) rescored with this build's scorer (no model).
let fightOrders (folder: string) (out: string option) =
    let before = savedOutcomes<FightOrders.Outcome> folder

    let after = before |> List.map FightOrders.rescore

    let report =
        {| Run = Path.GetFileName folder
           // The run's own summary.json holds the numbers as scored when it ran.
           Rescored = FightOrders.readable after
           // Items whose labels scored differently once rescored (code checks and scorer of this build).
           Changed =
            List.zip before after
            |> List.filter (fun (old, fresh) -> old.Results <> fresh.Results)
            |> List.map (fun (old, fresh) ->
                {| Input = old.Item.Input
                   Repeat = old.Repeat
                   Was = old.Results |> List.filter (snd >> not) |> List.map fst
                   Now = fresh.Results |> List.filter (snd >> not) |> List.map fst |}) |}

    let json = JsonSerializer.Serialize(report, Runner.reportOptions)

    out |> Option.iter (fun out -> File.WriteAllText(out, json))
    printfn "%s" json
    0

/// A saved Resolver run rescored with this build's code (ResolverSet.rescore; no model): saved and rescored results
/// side by side, by label kind, then every label that flips.
let resolver (folder: string) =
    let before = savedOutcomes<ResolverSet.Outcome> folder

    let after = ResolverSet.rescore before
    let saved, rescored = ResolverSet.summarise before, ResolverSet.summarise after
    printfn "%s: %d outcomes" (Path.GetFileName(Path.TrimEndingDirectorySeparator folder)) before.Length

    printfn
        "  accuracy %d/%d -> %d/%d; rejected ops %d -> %d"
        saved.Accuracy.Hits
        saved.Accuracy.Of
        rescored.Accuracy.Hits
        rescored.Accuracy.Of
        saved.RejectedOps
        rescored.RejectedOps

    for (kind, was), (_, now) in List.zip saved.ByLabel rescored.ByLabel do
        printfn "  %-20s %d/%d -> %d/%d" kind was.Hits was.Of now.Hits now.Of

    for old, fresh in List.zip before after do
        for (label, was), (_, now) in List.zip old.Results fresh.Results do
            if was <> now then
                printfn "  flip r%d %-22s %b -> %b  %s" old.Repeat label was now old.Item.Input

    0

/// A saved Interpreter run rescored with this build's code checks and rules (Labelled.rescore; no model).
let labelled (folder: string) =
    let before = savedOutcomes<Labelled.Outcome> folder

    let after = Labelled.rescore before

    let readable (outcomes: Labelled.Outcome list) =
        let summary = Labelled.summarise outcomes

        {| Accuracy = Stats.format summary.Accuracy
           FalseRefusal = Stats.format summary.FalseRefusal
           ImpossibleAccepted = Stats.format summary.ImpossibleAccepted
           ByClass = summary.ByClass |> List.map (fun (labelClass, ratio) -> $"{labelClass}: {Stats.format ratio}") |}

    let changed =
        List.zip before after
        |> List.filter (fun (old, fresh) -> old.Correct <> fresh.Correct)
        |> List.map (fun (old, fresh) ->
            {| Input = old.Item.Input
               Label = old.Item.Label
               Was = old.Correct
               Now = fresh.Correct
               Got = fresh.Actions |> List.map (fun action -> Json.serialize action.Kind) |})

    let report =
        {| Run = Path.GetFileName folder
           Before = readable before
           After = readable after
           Changed = changed
           StillAccepted =
            after
            |> List.filter (fun outcome -> outcome.Item.Label = "refuse" && not outcome.Correct)
            |> List.map _.Item.Input
            |> List.countBy id |}

    let json = JsonSerializer.Serialize(report, Runner.reportOptions)
    File.WriteAllText(Path.Combine(folder, "rescore-labelled.json"), json)
    printfn "%s" json
    0
