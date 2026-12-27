// #558: a party blow with a held weapon in a later round of a fight: how often, and do the player's words name the weapon? No model.
//   dotnet fsi spikes/fist-later-558/count.fsx [from run]
#load "../story-bugs/saved.fsx"

open RPGGen.Core

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261222"

/// Pages of a fight already begun whose line went to the orders call, and each hero's blow with a weapon they hold.
let pages =
    [ for turn in
          Saved.stories "I:/Repos/RPGGen/evals/runs"
          |> Seq.filter (fun (run, _) -> run >= from)
          |> Seq.collect Saved.turns
          |> Seq.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration) do
          if turn.Page.Round.IsSome && turn.Before.Combat.IsSome && turn.Page.Interpreted.IsSome then
              let blows =
                  turn.Page.Actions
                  |> List.choose (fun action ->
                      match AttackChoice.weaponTaken turn.Before action AttackChoice.Unarmed with
                      | Some weapon when List.contains action.Actor turn.Before.Party -> Some(action, weapon)
                      | _ -> None)

              turn, blows ]

let blows = pages |> List.collect (fun (turn, blows) -> blows |> List.map (fun (action, weapon) -> turn, action, weapon))
let lines = blows |> List.distinctBy (fun (turn: Saved.Turn, action, _) -> turn.Page.Input, action.Actor)
let isNamed (turn: Saved.Turn, _, weapon) = Cues.namesThing turn.Page.Input weapon

if fsi.CommandLineArgs.[0].EndsWith "count.fsx" then
    printfn $"later-round pages {pages.Length}; with a hero's blow with a held weapon {pages |> List.filter (snd >> List.isEmpty >> not) |> List.length}"
    for name, group in [ "blows", blows; "different (line, hero)", lines ] do
        printfn $"{name} {group.Length}: the player's words name the weapon {group |> List.filter isNamed |> List.length}"
