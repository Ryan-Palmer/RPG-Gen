/// The `blows` command: the blow sets through the attack step (BlowSet, #314).
module RPGGen.Eval.BlowsCommand

/// `blows [--set blind|other] [--repeats N] --label L`: prints and saves ids and what became of each blow, never a
/// line's text.
let run (set: string) (repeats: int) (label: string) =
    task {
        let attacks =
            [ for item in BlowSet.load (SetRun.labelled set) do
                  for forced, action in BlowSet.attacks item -> item, forced, action ]

        let! run = SetRun.start "blows" set $"{attacks.Length} blows" repeats label
        let! outcomes = attacks |> SetRun.ask run (BlowSet.ask run.Engine)
        let summary = BlowSet.summarise outcomes

        return
            SetRun.finish
                run
                summary
                {| Right = summary.Right |> List.map (fun (group, ratio) -> $"{group}: {Stats.format ratio}")
                   AttacksLost = summary.AttacksLost
                   Wrong = summary.Wrong
                   SecondsP50 = Stats.median (outcomes |> List.map _.Seconds) |}
    }
