/// The `handin` command: the hand-in sets (HandInSet, #350).
module RPGGen.Eval.HandInCommand

open System.IO
open System.Text.Json
open RPGGen.Engine

/// The sets in `evals/quests`. The share sets there are of a question that was dropped on its tuning lines; `share-blind` is unspent.
let sets = [ "finish-blind"; "claim-blind" ]

let private items (set: string) = HandInSet.load (Path.Combine(Context.repoRoot, "evals", "quests", set + ".json"))

/// `handin --check`: how many lines of each kind the play code would ask about (no model). Ids only.
let check (set: string) =
    for kind, lines in items set |> List.groupBy _.Kind do
        let missed = lines |> List.filter (HandInSet.found >> not) |> List.map _.Id
        printfn "%s: asked about %d of %d; not asked: %A" kind (lines.Length - missed.Length) lines.Length missed

    0

/// `handin [--set finish-blind] [--repeats N] --label L`: each line put to the model as play asks it. Prints and saves ids and
/// odds, never a line's text.
let run (set: string) (repeats: int) (label: string) =
    task {
        let items = items set
        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let runId = RunsRoot.runId label
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
        Directory.CreateDirectory folder |> ignore
        let! mode = ModelGuard.detect "before the run"
        printfn "handin run %s: set %s, %d items x %d repeats" runId set items.Length repeats
        let! outcomes = HandInSet.run (ModelGuard.live mode) engine items repeats (printfn "%s")

        for outcome in outcomes do
            Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome

        let summary = HandInSet.summarise outcomes

        let report =
            {| RunId = runId
               Set = set
               Repeats = repeats
               Settings = ModelGuard.recorded mode
               Caught = Stats.format summary.Caught
               Wronged = Stats.format summary.Wronged
               Wrong = summary.Wrong
               SecondsP50 = Stats.median (outcomes |> List.map _.Seconds) |}

        let text = JsonSerializer.Serialize(report, Runner.reportOptions)
        File.WriteAllText(Path.Combine(folder, "summary.json"), text)
        printfn "\n%s\nwritten: %s" text folder
        return 0
    }
