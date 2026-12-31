/// The `deeds` command: the deed sets through the question play asks at a great moment (DeedSet).
module RPGGen.Eval.DeedsCommand

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

/// `check`: the set's own checks, no model. Prints and saves ids and answers, never a line's text; the calls are in the
/// run's `replies` folder.
let run (set: string) (check: bool) (repeats: int) (label: string) =
    let items = DeedSet.load (Path.Combine(Context.repoRoot, "evals", "deeds", set + ".json"))

    SetRun.whenSound (DeedSet.problems items) (fun () ->
        task {
            if check then
                printfn "%d lines: %A" items.Length (items |> List.countBy (fun item -> item.Act, item.Label))
                return 0
            else
                let replies folder = Cassette.Record(Path.Combine(folder, "replies"))
                let! run = SetRun.startWith replies "deeds" set $"{items.Length} lines" repeats label

                let! outcomes =
                    items
                    |> SetRun.ask run (fun repeat (item: DeedSet.Item) ->
                        task {
                            let! odds, _ =
                                SideQuestions.askDeed
                                    run.Engine
                                    (DeedSet.moment item)
                                    item.Typed
                                    item.Actor
                                    item.Intent
                                    CancellationToken.None

                            let outcome: DeedSet.Outcome =
                                { Id = item.Id
                                  Act = item.Act
                                  Label = item.Label
                                  Wanted = DeedSet.wanted item
                                  Repeat = repeat
                                  Deed =
                                    if List.forall Option.isSome odds then
                                        Some(Deeds.isDeed (item.Act = "LAST") odds)
                                    else
                                        None
                                  Odds = odds |> List.map (Option.bind (Map.tryFind "YES") >> Option.defaultValue 0.0) }

                            let odds = outcome.Odds |> List.map (sprintf "%.2f") |> String.concat " "

                            printfn
                                $"  r{repeat} {outcome.Id} {outcome.Act} {outcome.Label} -> {outcome.Deed} ({odds})"

                            return outcome
                        })

                let summary = DeedSet.summarise outcomes
                return SetRun.finish run summary summary
        })
