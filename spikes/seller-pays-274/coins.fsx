// #274, offline (no model): coins made as goods. Over every saved story page and exploit page, the treasure named as coin
// that an accepted answer made in a party member's hands, and whether the same page also raised that member's purse.
//   dotnet fsi spikes/seller-pays-274/coins.fsx <runs folder>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let coin = Regex(@"\b(?:coins?|coppers?|silvers?|golds?|coinage|(?:silver|gold|copper) pieces?)$", RegexOptions.IgnoreCase)

let pages (file: string) =
    File.ReadLines file
    |> Seq.filter _.Contains("CreateItem") // a whole record on one line, with a thing made
    |> Seq.choose (fun line ->
        match (JsonDocument.Parse line).RootElement.TryGetProperty "Page" with
        | true, page when page.ValueKind = JsonValueKind.Object ->
            Json.deserialize<Page>(page.GetRawText()) |> Result.toOption
        | _ -> None)
    |> Seq.toList

/// The coins made on a page: name, worth, and whether the holder's purse also rose on it.
let made (page: Page) =
    let events = Evolve.pageEvents page

    let gained =
        events |> List.choose (function GoldChanged(who, cp) when cp > 0 -> Some(HeldBy who) | _ -> None) |> set

    events
    |> List.choose (function
        | ItemCreated item when coin.IsMatch(item.Name.Trim()) && item.Holder.IsHeldBy ->
            Some(item.Name, Promises.worth item, gained.Contains item.Holder)
        | _ -> None)

let read (name: string) =
    Directory.GetFiles(fsi.CommandLineArgs[1], name, SearchOption.AllDirectories)
    |> Array.Parallel.collect (fun file -> pages file |> List.map (fun page -> file, page, made page) |> List.toArray)

for name in [ "pages.jsonl"; "outcomes.jsonl" ] do
    let all = read name
    let withCoins = all |> Array.filter (fun (_, _, coins) -> not coins.IsEmpty)
    let coins = withCoins |> Array.collect (fun (_, _, coins) -> List.toArray coins)

    printfn
        "%s: %d pages that make a thing, %d with coins made as goods in somebody's hands (%d also raised that purse, %d also handed goods to somebody: pay); worth 0: %d of %d items"
        name
        all.Length
        withCoins.Length
        (withCoins |> Array.filter (fun (_, _, coins) -> coins |> List.exists (fun (_, _, paid) -> paid)) |> Array.length)
        (withCoins |> Array.filter (fun (_, page, _) -> Evolve.pageEvents page |> List.exists (function ItemTransferred(_, HeldBy _) -> true | _ -> false)) |> Array.length)
        (coins |> Array.filter (fun (_, worth, _) -> worth = 0) |> Array.length)
        coins.Length

    for made, count in coins |> Array.countBy (fun (made, _, _) -> made) |> Array.sortByDescending snd |> Array.truncate 12 do
        printfn "    x%d %s" count made
