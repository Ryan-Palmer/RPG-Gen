// What the mends of docs/design/right-target.md section "Read again" change on the saved turns, in fights too. No model.
//   dotnet fsi spikes/fight-read/count.fsx <out.md>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core

let isSheet (run: string) = run.Contains("sheet", StringComparison.OrdinalIgnoreCase)

let nameOf (world: World) id =
    world.Characters.TryFind id
    |> Option.map (fun one -> $"{one.Name} ({one.Attitude}, {one.Life})")
    |> Option.defaultValue (Id.character id)

let boons = set [ "sanctuary"; "haste"; "magic-weapon"; "invisibility"; "heroism"; "guidance"; "shield-of-faith"; "barkskin"; "mage-armor" ]

let aims kind =
    match kind with
    | Attack(target, _) -> [ target ]
    | Cast(_, targets) -> targets
    | _ -> []

let rows =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fst >> isSheet >> not)
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> Seq.map (fun turn ->
        let page, world = turn.Page, turn.Before
        let inFight = world.Combat.IsSome
        let nextDoor = if inFight then [] else Combat.madeNextDoor turn.Earlier world |> List.map _.Id
        let heroes = page.Actions |> List.filter (fun action -> List.contains action.Actor world.Party)
        let given = if inFight then page.Defaulted |> Option.defaultValue [] else []
        let own = heroes |> List.filter (fun action -> not (List.contains action.Actor given))
        let answer = page.Interpreted |> Option.map _.Answer |> Option.defaultValue own
        let settled = RightTarget.settle world nextDoor page.Input answer
        let names ids = ids |> List.map (nameOf world) |> String.concat " + "

        let cast =
            [ for action in own do
                  match action.Kind, world.Characters.TryFind action.Actor with
                  | Cast(SpellId key, targets), Some actor ->
                      match Spells.tryFind key with
                      | Some spell when boons.Contains key || (Spells.harms spell && spell.Targets = Spells.Area) ->
                          let ally (one: Character) = List.contains one.Id world.Party

                          match SpellAim.aim world actor ally action.Intent spell targets with
                          | Ok aimed when aimed <> targets -> $"{key}: {names targets} -> {names aimed} [{action.Intent}]"
                          | _ -> ()
                      | _ -> ()
                  | _ -> () ]

        let struck =
            [ for action in own do
                  for id in aims action.Kind do
                      match world.Characters.TryFind id with
                      | Some one when
                          one.Attitude <> Hostile
                          && not (List.contains id world.Party)
                          && not (Cues.namesSomeone one.Name (Id.character id) (Cues.outsideQuotes page.Input))
                          && Evolve.pageEvents page |> List.exists (function Damaged(who, _, _, _, _) -> who = id | _ -> false)
                          ->
                          $"{nameOf world id} by {action.Intent}"
                      | _ -> () ]

        {| Place = $"{turn.Run} {turn.Story} p{page.Number}"
           Input = page.Input.Replace("\n", " ")
           InFight = inFight
           Blows = own |> List.exists (fun action -> action.Kind.IsAttack || action.Kind.IsCast)
           Moved =
            List.zip answer settled
            |> List.filter (fun (was, is) -> was.Kind <> is.Kind)
            |> List.map (fun (was, is) -> $"{names (aims was.Kind)} -> {names (aims is.Kind)}")
           Cast = cast
           Struck = struck |})
    |> Seq.toList

let some pick = rows |> List.filter (pick >> List.isEmpty >> not)

let report =
    [ $"{rows.Length} turns, {(rows |> List.filter _.InFight).Length} in a fight"
      $"with a blow or a cast: {(rows |> List.filter _.Blows).Length}"
      $"a blow or spell moved to another: {(some _.Moved).Length}"
      $"a boon or a burst with other targets than the answer's: {(some _.Cast).Length}"
      $"somebody no enemy struck whom the line does not name: {(some _.Struck).Length}" ]

report |> List.iter (printfn "%s")

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    [ yield! report
      for row in some _.Moved -> $"- MOVED {row.Moved}: {row.Input} ({row.Place})"
      for row in some _.Cast -> $"- CAST {row.Cast}: {row.Input} ({row.Place})"
      for row in some _.Struck -> $"- STRUCK {row.Struck}: {row.Input} ({row.Place})" ]
)
