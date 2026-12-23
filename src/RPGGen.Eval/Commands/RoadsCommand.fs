/// The `roads` command: the road questions' sets (#348, docs/design/travel.md section 13).
module RPGGen.Eval.RoadsCommand

open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Engine

let private items (set: string) = RoadSet.load (Path.Combine(Context.repoRoot, "evals", "roads")) set |> RoadSet.asked

/// `--check`: how many items of each part, and how many wait for each answer. No model.
let check (set: string) =
    for part, group in items set |> List.groupBy _.Part do
        let wants =
            group
            |> List.countBy (fun item -> if part = "going" && item.Want <> "STAY" then "GO" else item.Want)
            |> List.map (fun (want, count) -> $"{want} {count}")
            |> String.concat ", "

        printfn "%s %-7s %d: %s" set part group.Length wants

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
        printfn "roads run %s (%s): %d items x %d" runId set items.Length repeats

        let odds: RoadStep.Ask =
            fun agent rule question words ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) "before a road question"
                    let! found, _ = Shared.askOdds engine agent rule question words CancellationToken.None
                    return found
                }

        let! outcomes =
            RoadSet.run odds items repeats (fun outcome ->
                Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome)

        let marks = RoadSet.marks outcomes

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
            printfn
                "%s  %-52s %s  %s"
                (if mark.Passed then "pass" else "FAIL")
                mark.Name
                (Stats.format mark.Found)
                (String.concat " " mark.Misses)

        printfn "written: %s" folder
        return 0
    }
