/// The `won-tries` command (#400): what a hero has from a won act that did nothing to a foe, on the tuning or the blind set.
module RPGGen.Eval.WonTriesCommand

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let private setFile (set: string) = Path.Combine(Context.repoRoot, "evals", "won-tries", set + ".json")

/// `check`: the set's own checks, no model. Prints ids and answers, never an act's text.
let run (set: string) (check: bool) (repeats: int) (label: string) =
    let items = WonTriesSet.load (setFile set)

    SetRun.whenSound (WonTriesSet.problems items) (fun () ->
        task {
            if check then
                printfn "%d acts: %A" items.Length (items |> List.countBy (fun item -> item.Labels.Head.Split(' ')[0]))
                return 0
            else
                let! run = SetRun.start "won-tries" set $"{items.Length} acts" repeats label

                let! outcomes =
                    items
                    |> SetRun.ask run (fun repeat (item: WonTriesSet.Item) ->
                        task {
                            let! odds, gain, _ =
                                SideQuestions.askGain
                                    run.Engine
                                    item.Intent
                                    item.Actor
                                    item.Rolled
                                    Id.character
                                    Id.item
                                    (item.Offers |> List.choose WonTriesSet.gainOf)
                                    CancellationToken.None

                            let given = gain |> Option.map WonTriesSet.nameOf |> Option.defaultValue WonTries.none

                            let outcome: WonTriesSet.Outcome =
                                { Item = item
                                  Repeat = repeat
                                  Odds = odds
                                  Given = given }

                            let mark = if List.contains given item.Labels then "ok  " else "MISS"
                            let wanted = String.concat " or " item.Labels
                            printfn $"r{repeat} {mark} {item.Id} {wanted} -> {given}"
                            return outcome
                        })

                WonTriesSet.lines outcomes |> List.iter (printfn "%s")
                return SetRun.finish run (WonTriesSet.marks outcomes) (WonTriesSet.lines outcomes)
        })
