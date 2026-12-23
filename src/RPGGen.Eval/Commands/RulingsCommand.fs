/// The `rulings` command: the rulings set (#181, docs/design/rulings-questions.md).
module RPGGen.Eval.RulingsCommand

open System.Threading
open RPGGen.Engine

/// Each item's ruling by its words and by its question (`SideQuestions.askRuling`). `words`: the words alone, no model
/// (the baseline). Lay on Hands items score the words in both arms (nothing asks about them). `set`: the set file's name.
let run (set: string) (words: bool) (repeats: int) (label: string) =
    let items = RulingsSet.load (SetRun.labelled set)

    SetRun.whenSound (RulingsSet.problems items) (fun () ->
        task {
            if words then
                RulingsSet.lines (RulingsSet.wordsOnly items) |> List.iter (printfn "%s")
                return 0
            else
                let! run = SetRun.start "rulings" set $"{items.Length} items" repeats label

                let ruling world action = SideQuestions.askRuling run.Engine world action CancellationToken.None

                let! outcomes = items |> SetRun.ask run (RulingsSet.ask ruling)
                return SetRun.finish run (RulingsSet.summarise outcomes) (RulingsSet.lines outcomes)
        })
