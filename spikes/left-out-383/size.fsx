// #383: the pages outside fights that collect.fsx looks at, each once, with or without somebody there. No model.
// dotnet fsi size.fsx <first run stamp> <last run stamp>
#load "../story-bugs/saved.fsx"
open System
open RPGGen.Core
let args = fsi.CommandLineArgs |> Array.skip 1
let texts =
    [ for run, story in Saved.stories "I:/Repos/RPGGen/evals/runs" do
          if String.CompareOrdinal(run, args[0]) >= 0 && String.CompareOrdinal(run, args[1]) < 0 then
              for turn in Saved.turns (run, story) do
                  if turn.Page.Round.IsNone && turn.Before.Combat.IsNone && turn.After.Combat.IsNone then turn.Page.Narration.Trim() ]
printfn "pages outside fights: %d, different %d" texts.Length (List.distinct texts).Length
