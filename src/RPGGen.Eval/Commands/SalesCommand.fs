/// The `sales` command: the sale sets (SaleSet, #274).
module RPGGen.Eval.SalesCommand

let private items (set: string) = SaleSet.load (SetRun.labelled set)

/// `sales --check`: how many lines of each kind the play code would ask about (no model). Ids only.
let check (set: string) =
    for kind, lines in items set |> List.groupBy _.Kind do
        let missed = lines |> List.filter (SaleSet.found >> not) |> List.map _.Id
        printfn "%s: asked about %d of %d; not asked: %A" kind (lines.Length - missed.Length) lines.Length missed

    0

/// `sales [--set blind] [--repeats N] --label L`: each line put to the model as play asks it. Prints and saves ids and
/// odds, never a line's text.
let run (set: string) (repeats: int) (label: string) =
    task {
        let items = items set
        let! run = SetRun.start "sales" set $"{items.Length} lines" repeats label
        let! outcomes = items |> SetRun.ask run (SaleSet.ask run.Engine)
        let summary = SaleSet.summarise outcomes

        return
            SetRun.finish
                run
                summary
                {| SalesCaught = Stats.format summary.SalesCaught
                   ByShape =
                    summary.SalesCaughtByShape |> List.map (fun (shape, ratio) -> $"{shape}: {Stats.format ratio}")
                   PaymentsTurned = Stats.format summary.PaymentsTurned
                   NeitherTurned = Stats.format summary.NeitherTurned
                   NotAsked = summary.NotAsked
                   Wrong = summary.Wrong
                   SecondsP50 = Stats.median (outcomes |> List.map _.Seconds) |}
    }
