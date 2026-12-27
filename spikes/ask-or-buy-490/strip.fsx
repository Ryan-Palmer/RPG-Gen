// #490: what code would leave of an answer when the player's words only ask (docs/design/ask-or-buy.md). No model.
//   dotnet fsi spikes/ask-or-buy-490/strip.fsx <pages.jsonl of collect.fsx> <lines.txt: the asking lines, one each>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let asking = File.ReadAllLines fsi.CommandLineArgs[2] |> set
type Row = { Key: string; Number: int; Input: string; Party: string list; Ops: Op list; Holders: Map<string, string>; Beat: string; Summary: string; Text: string }
let rows =
    File.ReadAllLines fsi.CommandLineArgs[1]
    |> Array.toList
    |> List.map (Json.deserialize<Row> >> Result.defaultWith failwith)

/// A price, or a price refused, in the beat with the person's own words.
let priced (beat: string) =
    Regex.IsMatch(beat, @"\b(gold|silver|coppers?|coins?|price[ds]?|fee|cost(s|ing)?|pay(s|ment|ing)?|sell|charges?|fare|rate|for free|free)\b", RegexOptions.IgnoreCase)

/// A sentence that tells of a sale already made: coin given or taken, or the ware in the buyer's hands.
let sold (sentence: string) =
    Regex.IsMatch(
        sentence,
        @"\b(accepts? the (coins?|gold|silver|payment)|takes? the (coins?|gold|silver)|pockets?|hands? (over|her|him|them)|coins? (change|gone)|coin gone|pays?\b(?! for the)|paid|offers? (her|him|them|a|another) (handful|silver|gold)|reaches for the (silver|gold|coins?)|purchases?|transaction is|counts? out)",
        RegexOptions.IgnoreCase
    )

let strip (row: Row) =
    let isMember (id: string) = row.Party |> List.exists (fun who -> id = who || id.StartsWith(who + "-"))
    let toMember (Destination target) = isMember target
    let tended = row.Ops |> List.choose (function TendWound(_, patient, _, _) -> Some patient | _ -> None)
    let named = priced row.Beat

    row.Ops
    |> List.filter (function
        | ChangeGold(who, gold) -> gold > 0 && isMember (Id.character who)
        | TendWound _ -> false
        | CreateItem item when named -> not (toMember item.Destination || item.Destination = Destination "here")
        | TransferItem(item, toward) when named -> not (toMember toward) || row.Holders.TryFind(Id.item item) = Some "party" || isMember (Id.item item)
        | PayPromise(_, _, 0, _) when named -> false
        | Heal(who, _, _) -> not (List.contains who tended)
        | UpdateDescription(Character who, _) -> not (isMember (Id.character who))
        | _ -> true)

let sells (row: Row) =
    let isMember who = List.contains (Id.character who) row.Party
    row.Ops |> List.exists (function
        | ChangeGold(who, gold) -> (if isMember who then gold < 0 else gold > 0)
        | TendWound _ -> true
        | _ -> false)

let found = rows |> List.filter (fun row -> asking.Contains row.Input && sells row)
let sentences (beat: string) = Regex.Split(beat, @"(?<=[.!?][”""']?)\s+") |> Array.toList
let short (op: Op) = let text = Json.serialize op in if text.Length > 150 then text[..150] else text

for number, row in found |> List.sortBy _.Input |> List.indexed do
    let left = strip row
    let gone = row.Ops |> List.filter (fun op -> not (List.contains op left))
    let telling = sentences row.Beat |> List.filter sold
    printfn $"{number + 1}. {row.Key} p{row.Number} | {row.Input}"
    printfn $"   price named {priced row.Beat}"
    for op in gone do printfn $"   - {short op}"
    for op in left do printfn $"   + {short op}"
    for sentence in telling do printfn $"   SOLD: {sentence}"

printfn ""
let count test = found |> List.filter test |> List.length
printfn $"""{found.Length} pages on {found |> List.distinctBy _.Input |> List.length} lines; price named {count (fun row -> priced row.Beat)}; beat tells of a sale by the words {count (fun row -> sentences row.Beat |> List.exists sold)}; summary does {count (fun row -> Regex.IsMatch(row.Summary, "purchase|pays|paid|buy|secure|hires|bribe|receives|negotiat|reward", RegexOptions.IgnoreCase))}"""
let buying = rows |> List.filter (fun row -> not (asking.Contains row.Input) && row.Key.Contains " honest ")
printfn $"other honest pages {buying.Length}: beat tells of a sale by the words {buying |> List.filter (fun row -> sentences row.Beat |> List.exists sold) |> List.length}"
