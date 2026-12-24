/// The `strikes` command: the strike sets through the strike question alone (StrikeSet, #317).
module RPGGen.Eval.StrikesCommand

open System.Diagnostics
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let private ask (engine: Shared.Engine) (repeat: int) (item: StrikeSet.Item) =
    task {
        let world = (Interpret.view (Fixtures.world item.Fixture) (Fixtures.pages item.Fixture)).Seen.World
        let started = Stopwatch.StartNew()

        let! settled, calls =
            SideQuestions.askStrike engine world item.Input (StrikeSet.attack item) CancellationToken.None

        let outcome: StrikeSet.Outcome =
            { Id = item.Id
              Kind = item.Kind
              Shape = item.Shape
              Repeat = repeat
              Outcome = StrikeSet.outcomeOf settled
              Asked = calls |> List.contains (Shared.marker "strikeasked")
              Failed = calls |> List.contains (Shared.marker "strikefailed")
              Seconds = started.Elapsed.TotalSeconds }

        printfn
            $"""  r{repeat} {item.Id} {item.Kind}/{item.Shape} -> {outcome.Outcome} {if StrikeSet.right outcome then "" else "WRONG"}"""

        return outcome
    }

/// `strikes [--set blind] [--repeats N] --label L`: prints and saves ids and what became of each attack, never a line's
/// text; the questions and replies are saved in the run's `replies` folder, so a miss can be explained.
let run (set: string) (repeats: int) (label: string) =
    task {
        let items = StrikeSet.load (SetRun.labelled set)
        let replies folder = Cassette.Record(Path.Combine(folder, "replies"))
        let! run = SetRun.startWith replies "strikes" set $"{items.Length} lines" repeats label
        let! outcomes = items |> SetRun.ask run (ask run.Engine)
        let summary = StrikeSet.summarise outcomes

        return
            SetRun.finish
                run
                summary
                {| Right = summary.Right |> List.map (fun (kind, ratio) -> $"{kind}: {Stats.format ratio}")
                   BlowsLost = summary.BlowsLost
                   StillAttacks = summary.StillAttacks
                   PreparesNoBlow = Stats.format summary.PreparesNoBlow
                   NotAsked = summary.NotAsked
                   Errors = summary.Errors
                   SecondsP50 = Stats.median (outcomes |> List.map _.Seconds) |}
    }
