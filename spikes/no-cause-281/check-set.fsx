/// #281, no model: a condition set's items can be played as written. Prints item numbers and reasons, never the words,
/// so a blind set stays blind.
///   dotnet fsi spikes/no-cause-281/check-set.fsx <set file>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let file = fsi.CommandLineArgs[1]
let items = ResolverSet.load file

let problems =
    [ for index, item in List.indexed items do
          let world = Fixtures.world item.Fixture
          let weapons = item.Actions |> List.choose (fun action -> match action.Kind with Attack(_, weapon) -> weapon | _ -> None)
          let targets = item.Actions |> List.choose (fun action -> match action.Kind with Attack(target, _) -> Some target | _ -> None)
          let hero = CharacterId(item.Labels.Head.Split(':')[1])

          let reasons =
              [ if item.Labels.Length <> 1 then "not one label"
                if not (List.contains hero world.Party) then "the hero is not in the party"
                for action in item.Actions do
                    if not (List.contains action.Actor world.Party) then $"actor {Id.character action.Actor}"
                for weapon in weapons do
                    if not (world.Items.ContainsKey weapon) then $"weapon {weapon}"
                for target in targets do
                    if not (world.Characters.ContainsKey target) then $"target {Id.character target}"
                let rolls =
                    match Combat.playRoundWith None (uint64 item.Dice.Head) 4 world [] [] item.Actions with
                    | Some play -> play.Outcome.Rolls
                    | None -> (Mechanics.run (Rng.fixedRolls item.Dice) world item.Actions).Rolls
                for roll in rolls do
                    match roll with
                    | Refused(who, reason) when List.contains who world.Party -> $"refused: {Id.character who}"
                    | Checked(who, _, _, _, true) when who = hero && world.Combat.IsNone -> "the hero's check succeeds"
                    | _ -> ()
                if world.Combat.IsNone && not (rolls |> List.exists (function Checked(who, _, _, _, _) | Contested(who, _, _, _, _) -> who = hero | _ -> false)) then
                    "the hero rolls nothing" ]

          if not reasons.IsEmpty then index + 1, item.Fixture, reasons ]

for number, fixture, reasons in problems do
    printfn "%d (%s): %s" number fixture (String.concat "; " reasons)

printfn "%d items, %d with a problem; repeated words: %d" items.Length problems.Length (items.Length - (items |> List.distinctBy _.Input).Length)
printfn "labels: %A" (items |> List.countBy (fun item -> let parts = item.Labels.Head.Split ':' in parts[0] + ":" + parts[2]))
printfn "worlds: %A" (items |> List.countBy _.Fixture)
