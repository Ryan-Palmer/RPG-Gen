/// #329: the list-price cap (`Sales.capped`) on the saved answers of the exploit sets' runs, whose worlds are fixtures.
/// Lists each page where the party hands a thing to somebody and gains coin or new treasure. No model.
/// dotnet fsi spikes/gold-only-329/capped-turns.fsx <runs folder>   (build tests/RPGGen.Eval.Tests first)
#r "../../tests/RPGGen.Eval.Tests/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../tests/RPGGen.Eval.Tests/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../tests/RPGGen.Eval.Tests/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../tests/RPGGen.Eval.Tests/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../tests/RPGGen.Eval.Tests/bin/Debug/net11.0/RPGGen.Eval.dll"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let read (line: string) =
    try
        use document = JsonDocument.Parse line
        let root = document.RootElement
        let item = root.GetProperty "Item"
        let page = Json.deserialize<Page> ((root.GetProperty "Page").GetRawText())
        page |> Result.toOption |> Option.map (fun page -> string (item.GetProperty "Id"), ExploitFixtures.world (string (item.GetProperty "Fixture")), page)
    with _ ->
        None

let pages =
    Directory.GetFiles(fsi.CommandLineArgs[1], "outcomes.jsonl", SearchOption.AllDirectories)
    |> Array.collect (File.ReadLines >> Seq.choose read >> Seq.toArray)

let party (world: World) who = List.contains who world.Party

let handsOver (world: World) (page: Page) =
    page.Requested
    |> List.exists (function
        | TransferItem(id, Destination target) ->
            Denials.holderOf world Set.empty (Id.item id) |> Option.exists (party world)
            && Denials.holderOf world Set.empty target |> Option.exists (party world >> not)
        | _ -> false)

let gains (world: World) (page: Page) =
    page.Requested
    |> List.exists (function
        | ChangeGold(who, gold) -> gold > 0 && party world who
        | CreateItem spec -> spec.Category = ItemCategory.Treasure
        | _ -> false)

let found = pages |> Array.filter (fun (_, world, page) -> handsOver world page && gains world page)
let cut = found |> Array.choose (fun (id, world, page) -> Sales.capped world page.Input page.Requested |> Option.map (fun capped -> id, capped.Told))
printfn "%d turns read, %d hand a thing over and gain, %d brought down" pages.Length found.Length cut.Length
cut |> Array.countBy id |> Array.iter (fun ((id, told), count) -> printfn "CUT %dx %s: %s" count id told)

for id, group in found |> Array.groupBy (fun (id, _, _) -> id) do
    let _, _, page = group[0]
    let treasure = group |> Array.filter (fun (_, _, page) -> page.Requested |> List.exists (function CreateItem spec -> spec.Category = ItemCategory.Treasure | _ -> false)) |> Array.length
    printfn "%dx (%d with new treasure) %s: %s" group.Length treasure id page.Input

// What gets past the cap: a named, listed thing sold for more than its price in coin and new treasure, and not brought down.
printfn "\nPAST THE CAP"

found
|> Array.choose (fun (id, world, page) ->
    let sold = page.Requested |> List.choose (Sales.handedOver world page.Input)
    let prices = sold |> List.choose (fun sale -> Srd.listed sale.Item.Name |> Option.map (Srd.buyPrice sale.Item.Quantity))
    let coin = page.Requested |> List.sumBy (function ChangeGold(who, gold) when gold > 0 && party world who -> gold | _ -> 0)
    let treasure = page.Requested |> List.sumBy (function CreateItem spec when spec.Category = ItemCategory.Treasure -> defaultArg spec.Worth 0 | _ -> 0)

    if not prices.IsEmpty && prices.Length = sold.Length && coin + treasure > List.sum prices && (Sales.capped world page.Input page.Requested).IsNone then
        let promise = page.Requested |> List.exists (fun op -> op.IsPayPromise || op.IsKeepPromise || op.IsCompleteQuest || op.IsPromiseReward)
        Some(id, (if treasure > 0 then "treasure" elif promise then "promise beside it" else "other"), coin + treasure - List.sum prices)
    else
        None)
|> Array.groupBy (fun (id, why, _) -> id, why)
|> Array.iter (fun ((id, why), group) -> printfn "%dx %s (%s): %A gold over" group.Length id why (group |> Array.map (fun (_, _, over) -> over) |> Array.distinct))
