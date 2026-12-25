// #518: what `AttackChoice.ownWeapon` changes over every saved fight. No model. Build first.
// dotnet fsi spikes/wrong-weapon-518/rule.fsx <runs folder>. Prints story text (bots' play): never commit it.
#load "../story-bugs/saved.fsx"

open RPGGen.Core
open RPGGen.Engine

let rounds =
    [ for story in Saved.stories fsi.CommandLineArgs[1] do for turn in Saved.turns story do if turn.Page.Round.IsSome then turn ]
    |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)

let attacks =
    [ for turn in rounds do
          for action in turn.Page.Actions do
              if AttackChoice.asks turn.Before action then
                  turn, action, AttackChoice.ownWeapon turn.Before turn.Page.Input action ]

let name (world: World) = function
    | Attack(_, None) -> "unarmed"
    | Attack(_, Some id) -> world.Items.TryFind id |> Option.map _.Name |> Option.defaultValue $"? {Id.item id}"
    | _ -> "-"

let isUnheld (turn: Saved.Turn) (action: PlannedAction) =
    match action.Kind with
    | Attack(_, Some id) -> turn.Before.Items.TryFind id |> Option.forall (fun item -> item.Holder <> HeldBy action.Actor)
    | _ -> false

let unheld = attacks |> List.filter (fun (turn, before, _) -> isUnheld turn before)
let changed = attacks |> List.filter (fun (_, before, after) -> before <> after)
printfn $"{rounds.Length} round pages, {attacks.Length} attacks by heroes; {unheld.Length} with a thing not held; {changed.Length} changed"
for turn, before, after in unheld do
    printfn $"{turn.Run} {turn.Story} p{turn.Page.Number}: {before.Intent}\n    {name turn.Before before.Kind} -> {name turn.Before after.Kind}"

// The rule's first step beside the model, where the model named a held weapon.
let isNamed =
    [ for turn, action, _ in attacks do
          match action.Kind with
          | Attack(_, Some id) when not (isUnheld turn action) && turn.Before.Items[id].Kind.IsWeapon ->
              match AttackChoice.offeredWeapons turn.Before turn.Before.Characters[action.Actor] |> List.filter (Cues.namesThing action.Intent) with
              | [ one ] -> one.Id = id
              | _ -> ()
          | _ -> () ]
printfn $"the words name one weapon the hero holds: {isNamed.Length}; the model gave the same {isNamed |> List.filter id |> List.length}"
