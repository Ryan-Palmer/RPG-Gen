/// The `moves` command: the party-move sets (#182, MoveSet).
module RPGGen.Eval.MovesCommand

/// `moves [--set blind|confirm|blind2] [--repeats N] --label L`. `set`: the set file's name (MoveSet.setName).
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
                    {| Right = Stats.format summary.Right
                       ByLabel = summary.ByLabel |> List.map (fun (name, ratio) -> $"{name}: {Stats.format ratio}")
                       FalseMoves = Stats.format summary.FalseMoves
                       LeftRecall = Stats.format summary.LeftRecall
                       Destination = Stats.format summary.Destination
                       FalseMoveItems = Stats.format summary.FalseMoveItems
                       LeftRecallItems = Stats.format summary.LeftRecallItems
                       DestinationItems = Stats.format summary.DestinationItems
                       LeftFlips = Stats.format summary.LeftFlips
                       WhereFlips = Stats.format summary.WhereFlips
                       LeastMass = summary.LeastMass
                       SecondsP50 = Stats.median seconds
                       SecondsP95 = Stats.percentile 0.95 seconds |}
        })
