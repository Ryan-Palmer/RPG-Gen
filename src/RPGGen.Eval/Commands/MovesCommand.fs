/// The `moves` command: who had left the party's place (#391, MoveSet), asked as play asks it.
module RPGGen.Eval.MovesCommand

/// `moves [--set gate|blind] [--repeats N] --label L`. `set`: the set file's name (MoveSet.setName).
let run (set: string) (repeats: int) (label: string) =
    let items = MoveSet.load (SetRun.labelled set)

    SetRun.whenSound (items |> List.collect MoveSet.problems) (fun () ->
        task {
            let! run = SetRun.start "moves" set $"{items.Length} items" repeats label
            let! outcomes = items |> SetRun.ask run (MoveSet.ask run.Engine)
            let summary = MoveSet.summarise outcomes
            let seconds = outcomes |> List.map _.Seconds

            return
                SetRun.finish
                    run
                    summary
                    {| NewFalseMoves = Stats.format summary.NewFalseMoves
                       FalseLines = Stats.format summary.FalseLines
                       TrueMovesLost = Stats.format summary.TrueMovesLost
                       MissedMovesFound = Stats.format summary.MissedMovesFound
                       OneHeroRight = Stats.format summary.OneHeroRight
                       FalseMovesUndone = Stats.format summary.FalseMovesUndone
                       Right = Stats.format summary.Right
                       RightBefore = Stats.format summary.RightBefore
                       FoundMovesPlaced = Stats.format summary.FoundMovesPlaced
                       FalseMoves = Stats.format summary.FalseMoves
                       LeastMass = summary.LeastMass
                       SecondsP50 = Stats.median seconds
                       SecondsP95 = Stats.percentile 0.95 seconds |}
        })
