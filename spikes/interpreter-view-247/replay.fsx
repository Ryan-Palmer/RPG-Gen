// #247, offline: on how many saved pages the Interpreter's view changes things. No model. For each page after the
// opening, with the pages before it and the world before it (as Pipeline.turn) and `Interpret.view` over them:
//  - changed: the request's slice differs from the full slice (`Slice.stateSlice`); turn pages only;
//  - unseen ids: a stored action (not Impossible) holds an id the view does not offer. Every id in the action is
//    walked by reflection (CharacterId, ItemId, LocationId, ObstacleId, QuestId, in options and lists): on a turn page
//    against `Schema.Ids.ofSeen` (an obstacle against what the target question offers), on a round page (every combatant's action) against the view's ids plus the fight's
//    combatants, a party member's actions only;
//  - words: the player's words name something hidden or unrevealed before the page (PlayersView.named on the name of a
//    person, thing or place the slice leaves out), so the run could exercise resolution at all;
//  - fix 1: a stored attack, shove or grapple that the named-target check on the view (`Targets.refusal` over the view's
//    world and slice) would now refuse.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/interpreter-view-247/replay.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open Microsoft.FSharp.Reflection
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

/// Every id inside a value, by kind and text.
let rec idsIn (value: obj) : (string * string) list =
    match value with
    | null -> []
    | :? CharacterId as id -> [ "character", Id.character id ]
    | :? ItemId as id -> [ "item", Id.item id ]
    | :? LocationId as id -> [ "location", Id.location id ]
    | :? QuestId as id -> [ "quest", Id.quest id ]
    | :? ObstacleId as id -> [ "obstacle", Id.obstacle id ]
    | :? string -> []
    | :? System.Collections.IEnumerable as items -> [ for item in items do yield! idsIn item ]
    | _ ->
        let kind = value.GetType()

        if FSharpType.IsUnion(kind, true) then
            let _, fields = FSharpValue.GetUnionFields(value, kind, true)
            fields |> Array.toList |> List.collect idsIn
        elif FSharpType.IsRecord(kind, true) then
            FSharpValue.GetRecordFields(value, true) |> Array.toList |> List.collect idsIn
        else
            []

/// What the target question offers over a world (anyone's check: no actor left out).
let obstaclesSeen (world: World) =
    let check = Check("", SkillCheck Perception, Medium, Normal, None)

    Obstacles.offered world { Actor = CharacterId ""; Intent = ""; Kind = check }
    |> List.map (_.Id >> Id.obstacle)

let aimedAt (kind: ActionKind) =
    match kind with
    | Attack(target, _)
    | Contest(SkillCheck Athletics, target, _) -> Some target
    | _ -> None

type Row =
    { Where: string
      Round: bool
      Changed: bool
      Unseen: string list
      Words: string list
      Refused: string list }

let replay (folder: string) =
    match Images.readSet (System.IO.Path.Combine(folder, "pages.jsonl")) with
    | Error error -> failwith error
    | Ok stories ->
        let rows =
            [ for scenario, seed, pages in stories do
                  for index, page in List.indexed pages do
                      if index > 0 then
                          let before = pages |> List.take index
                          let world = Evolve.ofPages before
                          let view = Interpret.view world before
                          let ids = Schema.Ids.ofSeen view.Seen

                          let fighters =
                              world.Combat
                              |> Option.map (fun fight -> fight.Order |> List.map (_.Id >> Id.character))
                              |> Option.defaultValue []

                          let offered kind id =
                              match kind with
                              | "character" -> List.contains id ids.Characters || List.contains id fighters
                              | "item" -> List.contains id ids.Items
                              | "location" -> List.contains id ids.Locations
                              | "quest" -> List.contains id ids.Quests
                              // an obstacle: what the target question offers over the view's world
                              | _ -> List.contains id (obstaclesSeen view.Seen.World)

                          let unseen =
                              [ for action in page.Actions do
                                    if not action.Kind.IsImpossible && List.contains action.Actor world.Party then
                                        for kind, id in idsIn (box action.Kind) do
                                            if not (offered kind id) then
                                                $"{action.Intent} -> {kind} {id}" ]

                          let hiddenNames =
                              [ for character in world.Characters.Values do
                                    if not (PlayersView.showsCharacter view.Seen character.Id) then
                                        character.Name
                                for item in world.Items.Values do
                                    if not (PlayersView.showsItem view.Seen item.Id) then
                                        item.Name
                                for place in view.Seen.Unknown do
                                    match world.Locations.TryFind place with
                                    | Some location -> location.Name
                                    | None -> () ]

                          let words =
                              hiddenNames
                              |> List.filter (fun name -> page.Input <> "" && PlayersView.named name page.Input)
                              |> List.map (fun name -> $"'{page.Input}' names {name}")

                          let refused =
                              if page.Round.IsSome then
                                  []
                              else
                                  [ for action in page.Actions do
                                        match aimedAt action.Kind with
                                        | Some target when not action.Kind.IsImpossible ->
                                            match Targets.refusal view.Seen.World view.Slice page.Input target with
                                            | Some reason -> $"{action.Intent}: {reason}"
                                            | None -> ()
                                        | _ -> () ]

                          yield
                              { Where = $"{scenario}/{seed} p{page.Number}"
                                Round = page.Round.IsSome
                                Changed = page.Round.IsNone && view.Slice <> Slice.stateSlice world before
                                Unseen = unseen
                                Words = words
                                Refused = refused } ]

        let turns = rows |> List.filter (fun row -> not row.Round)
        let count pick = rows |> List.filter pick |> List.length

        printfn
            "%s: %d turn pages (request changed on %d), %d round pages; unseen ids on %d, words naming the hidden on %d, fix 1 refusals on %d"
            (System.IO.Path.GetFileName folder)
            turns.Length
            (count _.Changed)
            (rows.Length - turns.Length)
            (count (fun row -> not row.Unseen.IsEmpty))
            (count (fun row -> not row.Words.IsEmpty))
            (count (fun row -> not row.Refused.IsEmpty))

        for row in rows do
            for line in row.Unseen do
                printfn "  unseen %s: %s" row.Where line

            for line in row.Words do
                printfn "  words %s: %s" row.Where line

            for line in row.Refused do
                printfn "  fix1 %s: %s" row.Where line

        rows

let all = runs |> List.collect replay
let count pick = all |> List.filter pick |> List.length

printfn
    "ALL: %d turn pages (request changed on %d), %d round pages; unseen ids on %d, words naming the hidden on %d, fix 1 refusals on %d"
    (count (fun row -> not row.Round))
    (count _.Changed)
    (count _.Round)
    (count (fun row -> not row.Unseen.IsEmpty))
    (count (fun row -> not row.Words.IsEmpty))
    (count (fun row -> not row.Refused.IsEmpty))
