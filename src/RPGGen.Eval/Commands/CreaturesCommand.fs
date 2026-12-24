/// The `creatures` command: the creature questions' sets (#406, docs/design/more-creatures.md section 7).
module RPGGen.Eval.CreaturesCommand

open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let private items = CreatureSet.load (Path.Combine(Context.repoRoot, "evals", "creatures"))

/// `--check`: how many items of each group. No model.
let check (set: string) =
    for group, members in items set |> List.groupBy _.Group do
        printfn "%s %-7s %d" set group members.Length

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
        printfn "creatures run %s (%s): %d items x %d" runId set items.Length repeats

        let odds agent rule question answers =
            task {
                do! ModelGuard.ensure (ModelGuard.live mode) "before a creature question"
                let! found, call = Shared.askOdds engine agent rule question answers CancellationToken.None
                return found, call.Seconds
            }

        let! outcomes =
            CreatureSet.run odds items repeats (fun outcome ->
                Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome)

        let marks = CreatureSet.marks outcomes
        let seconds = CreatureSet.middleSeconds outcomes

        File.WriteAllText(
            Path.Combine(folder, "summary.json"),
            JsonSerializer.Serialize(
                {| RunId = runId
                   Set = set
                   Repeats = repeats
                   Commit = BuildStamp.current.Commit
                   Settings = ModelGuard.recorded mode
                   MiddleSeconds = seconds
                   Marks = marks |},
                Runner.reportOptions
            )
        )

        for mark in marks do
            printfn "%s  %-36s %s" (if mark.Passed then "pass" else "FAIL") mark.Name (Stats.format mark.Found)

            for miss in mark.Misses do
                printfn "        %s" miss

        printfn "C5 middle time for a creature: %.2f s" seconds
        printfn "written: %s" folder
        return 0
    }
