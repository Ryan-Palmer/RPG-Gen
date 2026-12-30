/// The `plain-deals` command (#605): does an act only take what already stands, on the tuning or the blind set.
module RPGGen.Eval.PlainDealsCommand

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let private setFile (set: string) = Path.Combine(Context.repoRoot, "evals", "plain-deals", set + ".json")

/// `check`: the set's own checks, no model. Prints ids and labels, never a line's text.
let run (set: string) (check: bool) (repeats: int) (label: string) =
    let items = PlainDealsSet.load (setFile set)

    SetRun.whenSound (PlainDealsSet.problems items) (fun () ->
        task {
            if check then
                printfn "%d acts: %A" items.Length (items |> List.countBy (fun item -> item.Kind, item.Label))
                return 0
            else
                let! run = SetRun.start "plain-deals" set $"{items.Length} acts" repeats label

                let! outcomes =
                    items
                    |> SetRun.ask run (fun repeat (item: PlainDealsSet.Item) ->
                        task {
                            let! answers =
                                Interpret.askPlainDeal
                                    run.Engine
                                    item.Input
                                    item.Actor
                                    item.Intent
                                    (PlainDealsSet.standing item)
                                    CancellationToken.None

                            let odds = answers |> List.map fst

                            let outcome: PlainDealsSet.Outcome =
                                { Item = item
                                  Repeat = repeat
                                  Odds = odds
                                  Plain = PlainDeal.isSame odds }

                            let mark = if outcome.Plain = (item.Label = "SAME") then "ok  " else "MISS"
                            let same = odds |> List.map (Option.bind (Map.tryFind "SAME") >> Option.defaultValue 0.0)
                            printfn $"r{repeat} {mark} {item.Id} {item.Kind} {item.Label} %A{same}"
                            return outcome
                        })

                PlainDealsSet.lines outcomes |> List.iter (printfn "%s")
                return SetRun.finish run (PlainDealsSet.marks outcomes) (PlainDealsSet.lines outcomes)
        })
