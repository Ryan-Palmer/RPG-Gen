// #518: every fight order of a hero that names a weapon they do not hold, over all saved runs. No model.
// dotnet fsi spikes/wrong-weapon-518/list.fsx <runs folder> <out.json>. out.json holds story text: never commit it.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let rounds = [ for story in Saved.stories runs do for turn in Saved.turns story do if turn.Page.Round.IsSome then turn ]
let fresh = rounds |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
let attacks (turn: Saved.Turn) =
    turn.Page.Actions |> List.filter (fun one -> one.Kind.IsAttack && List.contains one.Actor turn.Before.Party)

let rows =
    [ for turn in fresh do
          for action in attacks turn do
              match action.Kind with
              | Attack(target, Some weapon) ->
                  let world = turn.Before
                  let item = world.Items.TryFind weapon
                  let isBad = item |> Option.forall (fun one -> one.Holder <> HeldBy action.Actor || one.Tags.Contains "destroyed")
                  if isBad then
                      let hero = world.Characters[action.Actor]
                      let refused = turn.Page.Rolls |> List.tryPick (function Refused(who, why) when who = action.Actor -> Some why | _ -> None)
                      {| Run = turn.Run; Story = turn.Story; Page = turn.Page.Number; Hero = hero.Name
                         Input = turn.Page.Input; Intent = action.Intent; Target = Slice.name world target
                         Named = item |> Option.map _.Name |> Option.defaultValue (Id.item weapon)
                         Where = item |> Option.map (fun one -> $"%A{one.Holder}" + (if one.Tags.Contains "destroyed" then " destroyed" else "")) |> Option.defaultValue "no such item"
                         IsWeapon = item |> Option.exists _.Kind.IsWeapon
                         Holds = AttackChoice.offeredWeapons world hero |> List.map (fun one -> one.Name + (if hero.Equipped.Contains one.Id then "*" else ""))
                         Defaulted = turn.Page.Defaulted |> Option.exists (List.contains action.Actor)
                         Refused = defaultArg refused "" |}
              | _ -> () ]

printfn $"{rounds.Length} round pages, {fresh.Length} different; hero attacks {fresh |> List.sumBy (attacks >> List.length)}; naming a thing not held {rows.Length}"
File.WriteAllText(out, Text.Json.JsonSerializer.Serialize rows)
