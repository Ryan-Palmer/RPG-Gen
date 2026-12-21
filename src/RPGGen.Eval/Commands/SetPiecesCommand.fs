/// The `setpieces` command: the set-piece action sets (#254, docs/design/set-pieces.md sections 8 and 10).
module RPGGen.Eval.SetPiecesCommand

open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let private load (set: string) = SetPieceSet.load (Path.Combine(Context.repoRoot, "evals", "setpieces", set + ".json"))

/// `--check`: the set's own checks, its counts and the calls one repeat makes. No model.
let check (set: string) =
    let actions = load set

    match SetPieceSet.problems actions with
    | _ :: _ as problems ->
        problems |> List.iter (eprintfn "%s")
        2
    | [] ->
        let nothing _ _ _ _ _ = System.Threading.Tasks.Task.FromResult [ None; None ]
        let outcomes = (SetPieceSet.run nothing actions 1 ignore).Result
        let questions = outcomes |> List.sumBy _.Answers.Length

        for kind, items in actions.Items |> List.countBy _.Kind do
            printfn "%-9s %d" kind items

        printfn "%s: %d items, %d questions, %d calls a repeat" set actions.Items.Length questions (2 * questions)
        0

/// Keeps one outcome in the run's folder as soon as it is known, and prints it.
let record (folder: string) (outcome: SetPieceSet.Outcome) =
    Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome

    let mark =
        match SetPieceSet.wrong outcome with
        | [] -> "ok  "
        | wrong -> "MISS " + String.concat "," wrong

    let item = outcome.Item
    printfn "r%d %s %-8s %s %s" outcome.Repeat item.Id item.Kind mark item.Input

/// Writes the run's `summary.json` and prints its marks.
let report (folder: string) (runId: string) (set: string) (repeats: int) settings outcomes =
    let summary = SetPieceSet.summarise outcomes
    let marks = SetPieceSet.marks summary
    let seconds = outcomes |> List.map _.Seconds
    let p50, p95 = Stats.median seconds, Stats.percentile 0.95 seconds

    File.WriteAllText(
        Path.Combine(folder, "summary.json"),
        JsonSerializer.Serialize(
            {| RunId = runId
               Set = set
               Repeats = repeats
               Settings = settings
               Summary = summary
               Marks = marks
               SecondsPerAction = {| P50 = p50; P95 = p95 |} |},
            Runner.reportOptions
        )
    )

    printfn ""

    for mark in marks do
        printfn "%s  %-50s %s" (if mark.Passed then "pass" else "FAIL") mark.Name mark.Found

    summary.Misses |> List.iter (printfn "%s")
    printfn "unsteady %s; one action p50 %.2f s, p95 %.2f s" (Stats.format summary.Unsteady) p50 p95
    printfn "written: %s" folder

let run (set: string) (repeats: int) (label: string) =
    task {
        let actions = load set

        match SetPieceSet.problems actions with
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
            printfn "setpieces run %s (%s): %d items x %d; model %A" runId set actions.Items.Length repeats model

            let ask (world: World) piece input (attempt: SetPieces.Attempt) question =
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) "before a set-piece question"
                    let actor = world.Characters[attempt.Action.Actor].Name

                    let agent, rule, wording =
                        match question with
                        | SetPieceSet.Meets part ->
                            "partcheck",
                            SetPiecePrompts.meetsRule,
                            SetPiecePrompts.meetsQuestion piece part input actor attempt
                        | SetPieceSet.Tries ->
                            "trycheck",
                            SetPiecePrompts.triedRule,
                            SetPiecePrompts.triedQuestion piece input actor attempt

                    return! Shared.yesNoOdds engine agent rule wording CancellationToken.None
                }

            let! outcomes = SetPieceSet.run ask actions repeats (record folder)
            report folder runId set repeats (ModelGuard.recorded mode) outcomes
            return 0
    }
