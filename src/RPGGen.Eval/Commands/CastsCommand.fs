/// The `casts` command: the missed-cast sets through the cast question (CastSet, #333).
module RPGGen.Eval.CastsCommand

open System.IO
open RPGGen.Engine

/// `casts [--set blind|blind2|acts] [--repeats N] --label L`: prints and saves ids and what became of each act, never a
/// line's text; the questions and replies are saved in the run's `replies` folder, so a miss can be explained.
let run (set: string) (repeats: int) (label: string) =
    task {
        let items = CastSet.load (Path.Combine(Context.repoRoot, "evals", "casts", set + ".json"))
        let replies folder = Cassette.Record(Path.Combine(folder, "replies"))
        let! run = SetRun.startWith replies "casts" set $"{items.Length} lines" repeats label
        let! outcomes = items |> SetRun.ask run (CastSet.ask run.Engine)
        let summary = CastSet.summarise outcomes

        return
            SetRun.finish
                run
                summary
                {| CastsRead = Stats.format summary.CastsRead
                   OthersCast = summary.OthersCast
                   WronglyCast = summary.WronglyCast
                   AttacksLost = summary.AttacksLost
                   TargetsRight = Stats.format summary.TargetsRight
                   NotAsked = summary.NotAsked
                   FailedCalls = summary.FailedCalls
                   Wrong = summary.Wrong
                   SecondsP50 = Stats.median (outcomes |> List.map _.Seconds) |}
    }
