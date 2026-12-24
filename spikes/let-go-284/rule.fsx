/// #284, offline: rule A as it would be built, with Core's own name match (`Cues.namesThing`): an op that takes a hero's thing out of
/// the party is dropped when nobody named the thing. Replayed on every saved page and on the saved answers of the put-down sets.
///   dotnet fsi spikes/let-go-284/rule.fsx
#load "../condition-sources-281/pages.fsx"

open System
open System.Collections.Generic
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Pages

let general = Regex(@"\b(gear|belongings|possessions|equipment|kit|loot|spoils|everything|all (he|she|they) (has|have|carr\w+))\b", RegexOptions.IgnoreCase)
let arms = Regex(@"\b(weapons?|blades?|swords?|steel|arms)\b", RegexOptions.IgnoreCase)
let armour = Regex(@"\b(armou?r|mail)\b", RegexOptions.IgnoreCase)

/// "her bow" is a longbow, "the hammer" a warhammer, "a pick" one of the thieves' tools.
let tail (text: string) (item: Item) =
    let said = Regex.Matches(text.ToLowerInvariant(), @"[a-z]{3,}") |> Seq.map _.Value.TrimEnd('s') |> Seq.filter (fun word -> word.Length >= 3) |> Set.ofSeq
    let own = Regex.Matches(item.Name.ToLowerInvariant(), @"[a-z]{3,}") |> Seq.map _.Value.TrimEnd('s') |> Seq.toList
    own |> List.exists (fun word -> said |> Set.exists (fun spoken -> word.EndsWith(spoken, StringComparison.Ordinal))) || (List.contains "tool" own && said.Contains "pick")

let named (text: string) (item: Item) =
    Cues.namesThing text item || tail text item || general.IsMatch text
    || (item.Kind.IsWeapon && arms.IsMatch text) || (item.Kind.IsArmor && armour.IsMatch text)

let seen = HashSet<string>()
let left = [ "395"; "-272-"; "-331-"; "-336-"; "-228-"; "exploit"; "-398-"; "-311" ]
let turns =
    load (fun name -> String.CompareOrdinal(name, "20261208") >= 0 && not (left |> List.exists name.Contains))
    |> List.sortBy (fun turn -> turn.Run, turn.Scenario, turn.Seed, turn.Page.Number)
    |> List.filter (fun turn -> seen.Add(turn.Scenario + turn.Page.Narration + turn.Page.Beat))

let takings =
    [ for turn in turns do
          let after = Evolve.fold turn.Before (Evolve.pageEvents turn.Page)
          for op in turn.Accepted do
              match op with
              | TransferItem(id, _) | DestroyItem(id, _) ->
                  match turn.Before.Items.TryFind id with
                  | Some({ Holder = HeldBy who } as item) when List.contains who turn.Before.Party && not (item.Tags.Contains "destroyed") ->
                      let gone = after.Items.TryFind id |> Option.forall (fun now -> now.Tags.Contains "destroyed" || (match now.Holder with HeldBy other -> not (List.contains other after.Party) | _ -> true))
                      let said = String.Join(" ", turn.Page.Input :: turn.Page.Beat :: (turn.Page.Actions |> List.map _.Intent))
                      if gone then turn, item, op, named said item
                  | _ -> ()
              | _ -> () ]

let show title some =
    let dropped = some |> List.filter (fun (_, _, _, named) -> not named)
    printfn "%s: ops that take a hero's thing %d, dropped by the rule %d" title (List.length some) dropped.Length

show "all saved pages since 8 Dec" takings
for day in [ "20261208", "20261213"; "20261213", "20261217"; "20261217", "20261222"; "20261222", "20261224"; "20261224", "20261225" ] do
    let from, until = day
    show $"  {from} to {until}" (takings |> List.filter (fun (turn, _, _, _) -> turn.Run >= from && turn.Run < until))

let recent = takings |> List.filter (fun (turn, _, _, _) -> String.CompareOrdinal(turn.Run, "20261222-19") >= 0)
show "the 19 read" recent
for turn, item, _, named in recent do printfn "  %s %s p%d %s" (if named then "kept   " else "DROPPED") turn.Scenario turn.Page.Number item.Name

// The put-down sets: every answer where an op takes the thing its label says leaves the hero.
for run in Directory.GetDirectories runs |> Array.filter (fun folder -> Path.GetFileName(folder).Contains "-284-") do
    let lines = File.ReadAllLines(Path.Combine(run, "outcomes.jsonl")) |> Array.map (fun line -> JsonDocument.Parse(line).RootElement)
    let mutable right, lost, other, otherDropped = 0, 0, 0, 0
    for line in lines do
        let item = line.GetProperty "Item"
        let said = item.GetProperty("Input").GetString() + " " + line.GetProperty("Beat").GetString() + " " + String.Join(" ", [ for act in item.GetProperty("Actions").EnumerateArray() -> act.GetProperty("Intent").GetString() ])
        let labels = [ for label in item.GetProperty("Labels").EnumerateArray() -> label.GetString() ]
        for op in line.GetProperty("Ops").EnumerateArray() do
            let kind = [ "TransferItem"; "DestroyItem" ] |> List.tryFind (fun name -> fst (op.TryGetProperty name))
            match kind with
            | Some name ->
                let id = op.GetProperty(name).GetProperty("item").GetString()
                let heroes = [ "mira"; "bram"; "ysolde"; "fenn"; "hilde"; "pip"; "lysa" ]
                match heroes |> List.tryFind (fun hero -> id.StartsWith(hero + "-")) with
                | Some hero ->
                    let slug = id.Substring(hero.Length + 1)
                    let kind = if Regex.IsMatch(slug, "sword|dagger|bow|mace|hammer|staff|rapier|axe") then Weapon slug elif Regex.IsMatch(slug, "shield|mail|armor|breastplate") then Armor slug else Gear
                    let thing = { Id = ItemId id; Name = slug.Replace('-', ' '); Kind = kind; Description = ""; Holder = HeldBy(CharacterId hero); Quantity = 1; Tags = Set.empty }
                    let expected = labels |> List.exists (fun label -> label.Contains id && not (label.StartsWith "kept"))
                    let drop = not (named said thing)
                    if expected then
                        right <- right + 1
                        if drop then
                            lost <- lost + 1
                            printfn "  RIGHT OP DROPPED %s: %s | %s" id (item.GetProperty("Input").GetString()) (line.GetProperty("Beat").GetString())
                    else
                        other <- other + 1
                        if drop then
                            otherDropped <- otherDropped + 1
                            let shownLabels, wrote, beat = String.Join(",", labels), item.GetProperty("Input").GetString(), line.GetProperty("Beat").GetString()
                            printfn "  other dropped %s [%s]: %s ## %s" id shownLabels wrote beat
                | None -> ()
            | None -> ()
    printfn "%s: right takings %d, dropped %d; other ops on a hero's thing %d, dropped %d" (Path.GetFileName run) right lost other otherDropped
