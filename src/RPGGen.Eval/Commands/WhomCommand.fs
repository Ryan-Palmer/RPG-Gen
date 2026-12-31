/// The `whom` command: whom a blow is at when the log finds nobody (WhomSet).
module RPGGen.Eval.WhomCommand

open System.IO
open RPGGen.Engine

/// `check`: the set's own checks, no model. Prints and saves ids and outcomes, never a line's text; the calls are in the run's
/// `replies` folder.
let run (set: string) (check: bool) (repeats: int) (label: string) =
    let items = WhomSet.load (Path.Combine(Context.repoRoot, "evals", "whom", set + ".json"))

    SetRun.whenSound (WhomSet.problems items) (fun () ->
        task {
            if check then
                items |> List.iter (WhomSet.world >> ignore)

                printfn
                    "%d lines: %A"
                    items.Length
                    (items |> List.countBy (fun item -> item.Kind, item.Label.Split(':')[0]))

                return 0
            else
                let replies folder = Cassette.Record(Path.Combine(folder, "replies"))
                let! run = SetRun.startWith replies "whom" set $"{items.Length} lines" repeats label
                let! outcomes = items |> SetRun.ask run (WhomSet.ask run.Engine)
                let summary = WhomSet.summarise outcomes
                return SetRun.finish run summary summary
        })
