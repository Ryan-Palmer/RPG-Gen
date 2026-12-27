/// The `dodges` command: the dodge sets through the edge question and, after OTHER, the one after it (DodgeSet, #547).
module RPGGen.Eval.DodgesCommand

open System.IO
open System.Threading
open RPGGen.Engine

/// `check`: the set's own checks, no model. Prints and saves ids and answers, never a line's text; the calls are in the
/// run's `replies` folder.
let run (set: string) (check: bool) (repeats: int) (label: string) =
    let items = EdgesSet.load (Path.Combine(Context.repoRoot, "evals", "dodges", set + ".json"))

    SetRun.whenSound (DodgeSet.problems items) (fun () ->
        task {
            if check then
                printfn "%d lines: %A" items.Length (items |> List.countBy _.Label)
                return 0
            else
                let replies folder = Cassette.Record(Path.Combine(folder, "replies"))
                let! run = SetRun.startWith replies "dodges" set $"{items.Length} lines" repeats label

                let! outcomes =
                    items
                    |> SetRun.ask run (fun repeat (item: EdgesSet.Item) ->
                        task {
                            let check = DodgeSet.checks |> List.find (fst >> (=) item.Check) |> snd

                            let! edge, _, _ =
                                SideQuestions.askAct
                                    run.Engine
                                    item.Intent
                                    item.Actor
                                    check
                                    item.Foe
                                    CancellationToken.None

                            let outcome: DodgeSet.Outcome =
                                { Id = item.Id
                                  Label = item.Label
                                  Repeat = repeat
                                  Given = DodgeSet.nameOf edge }

                            printfn $"  r{repeat} {outcome.Id} {outcome.Label} -> {outcome.Given}"
                            return outcome
                        })

                let summary = DodgeSet.summarise outcomes
                return SetRun.finish run summary summary
        })
