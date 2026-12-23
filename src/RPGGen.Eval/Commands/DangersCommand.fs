/// The `dangers` command: the danger questions' sets (#286, docs/design/dangers.md section 6).
module RPGGen.Eval.DangersCommand

open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let private items (set: string) =
    DangerSet.load (Path.Combine(Context.repoRoot, "evals", "dangers")) set |> DangerSet.asked

/// `--check`: how many items of each part and label. No model.
let check (set: string) =
    for (part, want), group in items set |> List.groupBy (fun item -> item.Part, item.Want) do
        let label = if want then "yes" else "no"
        printfn "%s %-7s %-3s %d" set part label group.Length

    0

let run (set: string) (repeats: int) (label: string) =
    task {
        let items = items set
        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let runId = RunsRoot.runId label
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
        Directory.CreateDirectory folder |> ignore
        let! mode = ModelGuard.detect "before the run"
        printfn "dangers run %s (%s): %d items x %d" runId set items.Length repeats

        let odds agent rule question =
            task {
                do! ModelGuard.ensure (ModelGuard.live mode) "before a danger question"
                return! Shared.yesNoOdds engine agent rule question CancellationToken.None
            }

        let! outcomes =
            DangerSet.run odds items repeats (fun outcome ->
                Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome)

        let marks = DangerSet.marks outcomes

        File.WriteAllText(
            Path.Combine(folder, "summary.json"),
            JsonSerializer.Serialize(
                {| RunId = runId
                   Set = set
                   Repeats = repeats
                   Commit = BuildStamp.current.Commit
                   Settings = ModelGuard.recorded mode
                   Marks = marks |},
                Runner.reportOptions
            )
        )

        for mark in marks do
            let misses = String.concat " " mark.Misses

            printfn
                "%s  %-42s %s  %s"
                (if mark.Passed then "pass" else "FAIL")
                mark.Name
                (Stats.format mark.Found)
                misses

        printfn "written: %s" folder
        return 0
    }
