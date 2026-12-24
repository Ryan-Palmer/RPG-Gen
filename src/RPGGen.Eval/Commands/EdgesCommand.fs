/// The `edges` command (#398): what a won act in a fight gives, on the seen or the blind set.
module RPGGen.Eval.EdgesCommand

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let private setFile (set: string) = Path.Combine(Context.repoRoot, "evals", "edges", set + ".json")

/// `check`: the set's own checks, no model. Prints ids and labels, never an act's text.
let run (set: string) (check: bool) (repeats: int) (label: string) =
    let items = EdgesSet.load (setFile set)

    SetRun.whenSound (EdgesSet.problems items) (fun () ->
        task {
            if check then
                printfn "%d acts: %A" items.Length (items |> List.countBy _.Label)
                return 0
            else
                let! run = SetRun.start "edges" set $"{items.Length} acts" repeats label

                let! outcomes =
                    items
                    |> SetRun.ask run (fun repeat (item: EdgesSet.Item) ->
                        task {
                            let! odds, answer, _ =
                                SideQuestions.askEdge
                                    run.Engine
                                    item.Intent
                                    item.Actor
                                    item.Check
                                    item.Foe
                                    CancellationToken.None

                            let outcome: EdgesSet.Outcome =
                                { Item = item
                                  Repeat = repeat
                                  Odds = odds
                                  Answer = answer |> Option.map EdgesSet.nameOf
                                  Given = answer |> Option.defaultValue Hinder |> EdgesSet.nameOf }

                            let mark = if outcome.Given = item.Label then "ok  " else "MISS"
                            printfn $"r{repeat} {mark} {item.Id} {item.Label} -> {outcome.Given}"
                            return outcome
                        })

                EdgesSet.lines outcomes |> List.iter (printfn "%s")
                return SetRun.finish run (EdgesSet.marks outcomes) (EdgesSet.lines outcomes)
        })
