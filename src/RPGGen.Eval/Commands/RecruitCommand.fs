/// The `recruit` command: how willing each person of a recruit set is to join (#224, RecruitSet), by play's own question.
module RPGGen.Eval.RecruitCommand

open System.Threading
open RPGGen.Core
open RPGGen.Engine

let run (set: string) (repeats: int) (label: string) =
    task {
        let items = RecruitSet.load (SetRun.labelled set)
        let! run = SetRun.start "recruit" set $"{items.Length} people" repeats label

        let! outcomes =
            items
            |> SetRun.ask run (fun repeat item ->
                task {
                    let! answer = CompanionStep.askWilling run.Engine item.Known CancellationToken.None

                    return
                        {| Item = item
                           Repeat = repeat
                           Tier = Recruit.tier answer.Odds
                           LeastMass = MoveSet.leastMass Recruit.words answer.Odds
                           Odds = answer.Odds |}
                })

        let summary = outcomes |> List.map (fun outcome -> outcome.Item, outcome.Tier) |> RecruitSet.summarise

        return
            SetRun.finish
                run
                summary
                {| Right = Stats.format summary.Right
                   RightEager = Stats.format summary.RightEager
                   RightPersuadable = Stats.format summary.RightPersuadable
                   RightUnwilling = Stats.format summary.RightUnwilling
                   Opposite = summary.Opposite
                   Eager = Stats.format summary.Eager
                   Unwilling = Stats.format summary.Unwilling |}
    }
