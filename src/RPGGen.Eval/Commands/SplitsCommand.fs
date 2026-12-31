/// The `splits` command: is the coin of a purse shared out by the player's line (SplitSet, docs/design/split-purse.md).
module RPGGen.Eval.SplitsCommand

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

/// `check`: the set's own checks, and which lines code asks about; no model. Prints ids and answers, never a line's text.
let run (set: string) (check: bool) (repeats: int) (label: string) =
    let items = SplitSet.load (Path.Combine(Context.repoRoot, "evals", "splits", set + ".json"))

    SetRun.whenSound (SplitSet.problems items) (fun () ->
        task {
            if check then
                printfn "%d lines: %A" items.Length (items |> List.countBy _.Label)

                printfn
                    "not asked about: %A"
                    (items |> List.filter (SplitSet.isAsked >> not) |> List.map (fun item -> item.Id, item.Label))

                return 0
            else
                let replies folder = Cassette.Record(Path.Combine(folder, "replies"))
                let! run = SetRun.startWith replies "splits" set $"{items.Length} lines" repeats label

                let! outcomes =
                    items
                    |> SetRun.ask run (fun repeat (item: SplitSet.Item) ->
                        task {
                            let world = SplitSet.world item

                            let! answer, odds =
                                task {
                                    match SplitPurse.asked world item.Input [] with
                                    | None -> return None, []
                                    | Some purse ->
                                        let! answer, odds, _ =
                                            SplitStep.ask run.Engine world item.Input purse CancellationToken.None

                                        return answer, odds
                                }

                            let payout = SplitPurse.payout world item.Input world.Items[SplitSet.purseId] answer

                            let outcome: SplitSet.Outcome =
                                { Id = item.Id
                                  Label = item.Label
                                  Repeat = repeat
                                  Odds = odds
                                  Paid = SplitSet.paid payout answer }

                            printfn $"  r{repeat} {outcome.Id} {outcome.Label} -> {outcome.Paid}"
                            return outcome
                        })

                let summary = SplitSet.summarise outcomes
                return SetRun.finish run summary summary
        })
