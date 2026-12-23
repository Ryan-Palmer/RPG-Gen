/// The `ask-labelled` command: the DM's Ask.
module RPGGen.Eval.AskCommand

open System.Text.Json
open System.Threading
open RPGGen.Engine

/// The Ask the DM set (#124, docs/evals.md § 1c): each question through the asker (`TableCalls.ask`) on the Server's own
/// prompt and schema for its frozen story, settled as the Server does, then scored (AskSet). `set`: AskSet.setName.
let run (set: string) (repeats: int) (label: string) =
    let items = AskSet.load (SetRun.labelled set)
    let stories = AskSet.stories Context.repoRoot

    SetRun.whenSound (items |> List.collect (AskSet.problems stories)) (fun () ->
        task {
            let! run = SetRun.start "ask" set $"{items.Length} items" repeats label

            let ask schema prompt =
                task {
                    do! SetRun.guard run
                    return! TableCalls.ask run.Engine schema prompt CancellationToken.None
                }

            let! outcomes = AskSet.run ask stories items repeats

            let readable =
                AskSet.write run.Folder run.Id set repeats (ModelGuard.recorded run.Mode) run.Model outcomes

            printfn "\n%s\nwritten: %s" (JsonSerializer.Serialize(readable, Runner.reportOptions)) run.Folder
            return 0
        })
