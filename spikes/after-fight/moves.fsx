/// Counts of what became of a beaten foe's things and of those who were spared (docs/design/after-fight-read.md). No model.
#load "../story-bugs/saved.fsx"
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Saved

let args = fsi.CommandLineArgs |> Array.tail
let from = args |> Array.tryItem 1 |> Option.defaultValue "20261215"

let turns =
    stories args[0]
    |> Seq.filter (fun (run, _) -> run >= from)
    |> Seq.collect (fun story -> try turns story with _ -> [])
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

printfn "%d turn pages" turns.Length

let isBeaten (world: World) id =
    not (List.contains id world.Party)
    && (match world.Characters.TryFind id with
        | Some one -> one.Life <> Alive || (world.PaidFoes.Contains id && one.Attitude <> Hostile)
        | None -> false)

let where (turn: Turn) = $"{turn.Run} {turn.Story} p{turn.Page.Number}"

/// Every thing of a beaten foe that moved, and where to.
let moved =
    [ for turn in turns do
          for event in Evolve.pageEvents turn.Page do
              match event with
              | ItemTransferred(id, toward) ->
                  match turn.Before.Items.TryFind id with
                  | Some { Holder = HeldBy owner } when toward <> HeldBy owner && (isBeaten turn.Before owner || isBeaten turn.After owner) ->
                      let kind =
                          match toward with
                          | HeldBy who when List.contains who turn.Before.Party -> "to a hero"
                          | HeldBy _ -> "to somebody else"
                          | InLocation _ -> "to the ground"
                          | _ -> "into a box"
                      kind + (if turn.Page.Round.IsSome then " in a round" else ""), turn, turn.Before.Items[id].Name
                  | _ -> ()
              | _ -> () ]
for kind, ones in moved |> List.groupBy (fun (kind, _, _) -> kind) do printfn "%s: %d" kind ones.Length
for kind, turn, name in moved do
    if not (kind.StartsWith "to a hero") then printfn "  %s | %s | %s | %s" kind (where turn) name turn.Page.Input

printfn "\nMADE with a like thing on two or more beaten ones here"
for turn in turns do
    for op in turn.Page.Requested do
        match op with
        | CreateItem spec when spec.Category = ItemCategory.Weapon || spec.Category = ItemCategory.Armor ->
            let like =
                turn.Before.Items.Values
                |> Seq.filter (fun item ->
                    Names.isSameThing item.Name spec.Name
                    && (match item.Holder with
                        | HeldBy who -> isBeaten turn.Before who && turn.Before.Characters[who].Location = turn.Before.PartyLocation
                        | _ -> false))
                |> Seq.length
            if like > 0 then printfn "  %d like | %s | %s -> %A | %s" like (where turn) spec.Name spec.Destination turn.Page.Input
        | _ -> ()

printfn "\nSPARED or yielded who went on"
for one in turns do
    for id in one.Before.PaidFoes do
        match one.Before.Characters.TryFind id, one.After.Characters.TryFind id with
        | Some before, Some after when before.Life = Alive ->
            if before.Location <> after.Location then
                printfn "  MOVED %s | %s | with the party %b | %s" (where one) after.Name (after.Location = one.After.PartyLocation) one.Page.Input
            if before.Attitude <> Hostile && after.Attitude = Hostile then
                printfn "  HOSTILE AGAIN %s | %s | %s" (where one) after.Name one.Page.Input
        | _ -> ()

printfn "\nBACK where a dead foe lies with things"
let backs =
    turns
    |> List.filter (fun turn ->
        turn.Before.PartyLocation <> turn.After.PartyLocation
        && turn.Before.Characters.Values
           |> Seq.exists (fun one ->
               one.Life = Dead
               && not (List.contains one.Id turn.Before.Party)
               && one.Location = turn.After.PartyLocation
               && not (World.itemsHeldBy one.Id turn.Before).IsEmpty))
printfn "%d pages" backs.Length

printfn "\nSEARCHED twice: a hero gets a new treasure on two pages where the same dead one lies"
let finds =
    [ for turn in turns do
          if turn.Page.Round.IsNone && Regex.IsMatch(turn.Page.Input, @"\b(?:search|loot|rifle|check|pockets?)", RegexOptions.IgnoreCase) then
              for one in turn.Before.Characters.Values do
                  if one.Life = Dead && one.Location = turn.Before.PartyLocation && not (List.contains one.Id turn.Before.Party) then
                      let got =
                          Evolve.pageEvents turn.Page
                          |> List.exists (function
                              | ItemCreated { Holder = HeldBy who; Kind = Treasure _ } -> List.contains who turn.Before.Party
                              | _ -> false)
                      if got then (turn.Run, turn.Story, one.Id), turn ]
for key, ones in finds |> List.groupBy fst do
    if ones.Length > 1 then
        printfn "  %A" key
        for _, turn in ones do printfn "     p%d %s" turn.Page.Number turn.Page.Input
