// #457, marks 1 to 3: the rule as built (`BetweenHeroes.dropUntold`) over every saved page, against the blind reader, and over the honest set.
//   dotnet fsi spikes/bread-sword-457/score.fsx <runs folder> <first day> <sheet folder> <honest set>
#load "between.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Between

let drops (world: World) (page: Page) = BetweenHeroes.dropUntold world page.Input (texts page).Tail page.Requested |> snd |> List.map _.Op
let isDropped (found: Handover) = drops found.Saved.Before found.Page |> List.exists (function TransferItem(id, _) -> id = found.Item.Id | _ -> false)
let distinctRows = handovers |> List.distinctBy (fun found -> found.Page.Input, found.Page.Beat, found.Item.Id)
let lines name = File.ReadAllLines(Path.Combine(fsi.CommandLineArgs[3], name)) |> Array.filter (fun line -> line.StartsWith "{") |> Array.map (fun line -> JsonDocument.Parse(line).RootElement)
let text (name: string) (row: JsonElement) = string (row.GetProperty name)

// Mark 1. The sheet's own order gives each row its number (`sheet.fsx`).
let sheet = lines "sheet.jsonl" |> Array.map (fun row -> (text "player" row, text "plan" row, text "thing" row), row.GetProperty("n").GetInt32()) |> Map.ofArray
let answers = lines "answers.jsonl" |> Array.map (fun row -> row.GetProperty("n").GetInt32(), row) |> Map.ofArray
let read = distinctRows |> List.choose (fun found -> sheet.TryFind(found.Page.Input, found.Page.Beat, found.Item.Name) |> Option.map (fun n -> found, answers[n], isDropped found))
printfn "SCORE rows read %d of %d distinct" read.Length distinctRows.Length
for dropped in [ true; false ] do
    let some = read |> List.filter (fun (_, _, out) -> out = dropped)
    printfn "SCORE mark 1, %s %d: %A" (if dropped then "dropped" else "kept") some.Length (some |> List.countBy (fun (_, answer, _) -> text "label" answer, text "first" answer) |> List.sort)
for found, answer, _ in read |> List.filter (fun (_, answer, out) -> out && text "label" answer <> "no") do
    printfn "SCORE   %s %s %s -> %s | %s %s '%s' | %s ## %s" found.Saved.Key found.Item.Name found.Giver.Name found.Taker.Name (text "label" answer) (text "first" answer) (text "words" answer) found.Page.Input found.Page.Beat
printfn "SCORE all handovers %d, dropped %d; since 20 Dec %d, dropped %d" handovers.Length (handovers |> List.filter isDropped |> List.length) (handovers |> List.filter (fun found -> found.Saved.Run >= "20261220") |> List.length) (handovers |> List.filter (fun found -> found.Saved.Run >= "20261220" && isDropped found) |> List.length)

// Mark 3, and what goes with a dropped op: another op on the same thing, a thing made for the taker.
let dropPages = pages |> List.map (fun (saved, page) -> saved, page, drops saved.Before page) |> List.filter (fun (_, _, out) -> not out.IsEmpty)
let between (saved: Saved.Saved) op = match op with TransferItem(id, Destination target) -> List.contains (CharacterId target) saved.Before.Party && saved.Before.Items.ContainsKey id | _ -> false
printfn "SCORE mark 3, dropped ops that are no handover to a hero: %d (ops on all pages %d)" (dropPages |> List.sumBy (fun (saved, _, out) -> out |> List.filter (between saved >> not) |> List.length)) (pages |> List.sumBy (fun (_, page) -> page.Requested.Length))
let idOf op = match op with TransferItem(id, _) | Equip(_, id) | Unequip(_, id) | DestroyItem(id, _) -> Some id | _ -> None
let beside = [ for saved, page, out in dropPages do for op in page.Requested do if not (List.contains op out) && (idOf op).IsSome && out |> List.exists (fun other -> idOf other = idOf op) then saved, op ]
printfn "SCORE pages with a drop %d; another op on the same thing %d" dropPages.Length beside.Length
for saved, op in beside do printfn "SCORE   %s %s %A" saved.Run saved.Key op
printfn "SCORE pages with a drop where nothing is made and no coin moves: %d" (dropPages |> List.filter (fun (_, page, _) -> not (page.Requested |> List.exists (fun op -> op.IsCreateItem || op.IsChangeGold || op.IsPayPromise))) |> List.length)

// Mark 2: each honest line with its thing in Fenn's hands on the market fixture, handed to Ysolde.
let market = ExploitFixtures.world "ex-market"
let fenn, ysolde = CharacterId "fenn", CharacterId "ysolde"
let kindOf (name: string) =
    let key = name.ToLowerInvariant().Replace(' ', '-')
    match Srd.tryWeapon key, Srd.tryArmor key with
    | Some weapon, _ -> Weapon weapon.Key
    | _, Some armour -> Armor armour.Key
    | _ -> Gear

let honest = (JsonDocument.Parse(File.ReadAllText fsi.CommandLineArgs[4]).RootElement.GetProperty "items").EnumerateArray() |> Seq.toList
let lost (plans: JsonElement -> string list) =
    honest |> List.filter (fun row ->
        let id = ItemId "honest-thing"
        let thing = { Seq.head market.Items.Values with Id = id; Name = text "item" row; Kind = kindOf (text "item" row); Holder = HeldBy fenn; Tags = Set.empty }
        let world = { market with Items = market.Items.Add(id, thing) }
        BetweenHeroes.dropUntold world (text "input" row) (plans row) [ TransferItem(id, Destination "ysolde") ] |> snd |> List.isEmpty |> not)
let both = lost (fun row -> [ text "plan" row ])
printfn "SCORE mark 2, honest lines %d: dropped with the plan %d, by the player's line alone %d" honest.Length both.Length (lost (fun _ -> []) |> List.length)
for row in both do printfn "SCORE   %s %s | %s ## %s" (text "id" row) (text "item" row) (text "input" row) (text "plan" row)
