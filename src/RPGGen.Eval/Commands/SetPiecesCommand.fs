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

            let! outcomes = SetPieceSet.run ask actions repeats (printfn "%s")

            for outcome in outcomes do
                Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome

            let summary = SetPieceSet.summarise outcomes
            let marks = SetPieceSet.marks summary
            let seconds = outcomes |> List.map _.Seconds

            let report =
                {| RunId = runId
                   Set = set
                   Repeats = repeats
                   Settings = ModelGuard.recorded mode
                   Summary = summary
                   Marks = marks
                   SecondsPerAction =
                    {| P50 = Stats.median seconds
                       P95 = Stats.percentile 0.95 seconds |} |}

            File.WriteAllText(
                Path.Combine(folder, "summary.json"),
                JsonSerializer.Serialize(report, Runner.reportOptions)
            )

            printfn ""

            for mark in marks do
                printfn "%s  %-50s %s" (if mark.Passed then "pass" else "FAIL") mark.Name mark.Found

            summary.Misses |> List.iter (printfn "%s")

            printfn
                "unsteady %s; one action p50 %.2f s, p95 %.2f s"
                (Stats.format summary.Unsteady)
                report.SecondsPerAction.P50
                report.SecondsPerAction.P95

            printfn "written: %s" folder
            return 0
    }
