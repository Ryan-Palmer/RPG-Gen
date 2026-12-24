// "The opponent is not here" outside fights in the saved runs, and what this build does with the same act (#456). No model.
//   dotnet fsi spikes/wrong-refusals/hides.fsx <runs folder> <first day>
#load "../story-bugs/saved.fsx"

open System
open RPGGen.Core

let found =
    [ for story in Saved.stories fsi.CommandLineArgs[1] do
          if String.CompareOrdinal(fst story, fsi.CommandLineArgs[2]) >= 0 then
              for turn in Saved.turns story |> List.filter _.Page.Round.IsNone do
                  for action in turn.Page.Actions do
                      match action.Kind with
                      | Contest(check, _, _) when turn.Page.Rolls |> List.contains (Refused(action.Actor, "the opponent is not here")) ->
                          let again = (Mechanics.run (Rng.fixedRolls [ 10 ]) turn.Before [ action ]).Rolls
                          let result =
                              match again with
                              | [ Checked(_, SkillCheck Stealth, dc, _, _) ] -> $"a Stealth check, DC {dc}"
                              | [ Unrolled _ ] -> "no roll, it happens"
                              | [ Refused(_, reason) ] -> $"refused: {reason}"
                              | other -> $"%A{other}"
                          $"%A{check}", result, (turn.Page.Input, action.Intent)
                      | _ -> () ]

for (check, result), group in found |> List.groupBy (fun (check, result, _) -> check, result) do
    printfn $"{check}: {result}: {group.Length} acts, {(group |> List.distinctBy (fun (_, _, act) -> act)).Length} different"
