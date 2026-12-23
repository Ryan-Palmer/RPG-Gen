/// The `casts` command: the missed-cast sets through the cast question (CastSet, #333).
module RPGGen.Eval.CastsCommand

open System.IO
open System.Text.Json
open RPGGen.Engine

let private items (set: string) = CastSet.load (Path.Combine(Context.repoRoot, "evals", "casts", set + ".json"))

/// `casts [--set blind|blind2|acts] [--repeats N] --label L`: prints and saves ids and what became of each act, never a
/// line's text; the questions and replies are saved in the run's `replies` folder.
let run (set: string) (repeats: int) (label: string) =
    task {
        let items = items set
        let runId = RunsRoot.runId label
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
        // Each question and its reply, in the order asked, so a miss can be explained.
        use http = Cassette.httpClient (Cassette.Record(Path.Combine(folder, "replies")))
        let engine = Shared.create http Llm.defaults
        Directory.CreateDirectory folder |> ignore
        let! mode = ModelGuard.detect "before the run"

        printfn
            "casts run %s: set %s, %d lines x %d repeats; mode %s"
            runId
            set
            items.Length
            repeats
            (ModelGuard.modeName mode)

        let! outcomes = CastSet.run (ModelGuard.live mode) engine items repeats (printfn "%s")

        for outcome in outcomes do
            Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome

        let summary = CastSet.summarise outcomes

        let report =
            {| RunId = runId
               Set = set
               Repeats = repeats
               Settings = ModelGuard.recorded mode
               Summary = summary
               Readable =
                {| CastsRead = Stats.format summary.CastsRead
                   OthersCast = summary.OthersCast
                   WronglyCast = summary.WronglyCast
                   AttacksLost = summary.AttacksLost
                   TargetsRight = Stats.format summary.TargetsRight
                   NotAsked = summary.NotAsked
                   FailedCalls = summary.FailedCalls
                   Wrong = summary.Wrong
                   SecondsP50 = Stats.median (outcomes |> List.map _.Seconds) |} |}

        File.WriteAllText(Path.Combine(folder, "summary.json"), JsonSerializer.Serialize(report, Runner.reportOptions))
        printfn "\n%s" (JsonSerializer.Serialize(report.Readable, Runner.reportOptions))
        printfn "written: %s" folder
        return 0
    }
