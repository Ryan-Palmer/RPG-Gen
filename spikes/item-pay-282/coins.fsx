// #282, offline (no model): every saved answer that makes coin as a treasure item in a member's hands, by shape.
//   dotnet fsi spikes/item-pay-282/coins.fsx <runs folder>
// The reader is #274's (spikes/seller-pays-274/sales.fsx), over answers that make a thing. Dice are not replayed.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Saved =
    { Run: string
      Key: string
      Input: string
      Before: World
      Answers: Op list list // first and kept
      Page: Page option }

let element (line: string) = (JsonDocument.Parse line).RootElement
let run (file: string) = Path.GetFileName(Path.GetDirectoryName file)
let text (name: string) (from: JsonElement) = string (from.GetProperty name)

let answers (page: Page) = Option.toList page.FirstOps @ [ page.Requested ] |> List.distinct

/// A fixture only another branch has: its answers are skipped, and counted.
let skipped = System.Collections.Concurrent.ConcurrentBag<string>()

let fixtureWorld (read: string -> World) (file: string) (name: string) =
    try
        Some(read name)
    with _ ->
        skipped.Add $"{run file} {name}"
        None

let outcomes (file: string) =
    File.ReadLines file
    |> Seq.filter (fun line -> line.Contains "CreateItem")
    |> Seq.choose (fun line ->
        let saved = element line

        match saved.TryGetProperty "Page", saved.TryGetProperty "Item" with
        | (true, page), (true, item) when page.ValueKind = JsonValueKind.Object && fst (item.TryGetProperty "Fixture") ->
            Json.deserialize<Page>(page.GetRawText())
            |> Result.toOption
            |> Option.bind (fun page ->
                fixtureWorld ExploitFixtures.world file (text "Fixture" item) |> Option.map (fun world -> page, world))
            |> Option.map (fun (page, world) ->
                { Run = run file
                  Key = $"""{text "Id" item} r{saved.GetProperty "Repeat"}"""
                  Input = page.Input
                  Before = world
                  Answers = answers page
                  Page = Some page })
        | _ ->
            Json.deserialize<ResolverSet.Outcome> line
            |> Result.toOption
            |> Option.bind (fun outcome ->
                fixtureWorld Fixtures.world file outcome.Item.Fixture |> Option.map (fun world -> outcome, world))
            |> Option.map (fun (outcome, world) ->
                { Run = run file
                  Key = $"{outcome.Item.Fixture} r{outcome.Repeat}"
                  Input = outcome.Item.Input
                  Before = world
                  Answers = List.distinct [ outcome.FirstOps; outcome.Ops ]
                  Page = None }))
    |> Seq.toList

let stories (file: string) =
    File.ReadLines file
    |> Seq.map element
    |> Seq.filter (fun saved -> fst (saved.TryGetProperty "Scenario") && (saved.GetProperty "Page").ValueKind = JsonValueKind.Object)
    |> Seq.choose (fun saved ->
        Json.deserialize<Page>((saved.GetProperty "Page").GetRawText())
        |> Result.toOption
        |> Option.map (fun page -> $"""{text "Scenario" saved}/{saved.GetProperty "Seed"}""", page))
    |> Seq.toList
    |> List.groupBy fst
    |> List.collect (fun (key, story) ->
        story
        |> List.map snd
        |> List.sortBy _.Number
        |> List.mapFold
            (fun world page ->
                { Run = run file
                  Key = $"{key} p{page.Number}"
                  Input = page.Input
                  Before = world
                  Answers = answers page
                  Page = Some page },
                Evolve.fold world (Evolve.pageEvents page))
            Evolve.empty
        |> fst)

let root = fsi.CommandLineArgs[1]

let all =
    [ "outcomes.jsonl", outcomes; "pages.jsonl", stories ]
    |> List.collect (fun (name, reader) ->
        Directory.GetFiles(root, name, SearchOption.AllDirectories)
        |> Array.Parallel.collect (reader >> List.toArray)
        |> Array.toList)

for name, count in skipped |> Seq.countBy id |> Seq.sort do
    printfn "skipped (no such fixture on this branch): %d %s" count name


let coinName =
    Text.RegularExpressions.Regex(
        @"\b(?:coins?|coinage|coppers?|silvers?|golds?|(?:copper|silver|gold) pieces?)$",
        Text.RegularExpressions.RegexOptions.IgnoreCase
    )

/// The coins an answer makes in a member's hands: who, the thing, and its worth in all.
let coinsMade (saved: Saved) (ops: Op list) =
    let holder = Denials.holderOf saved.Before Set.empty

    ops
    |> List.choose (function
        | CreateItem spec when spec.Category = ItemCategory.Treasure && coinName.IsMatch(spec.Name.Trim()) ->
            let (Destination target) = spec.Destination

            holder target
            |> Option.filter (fun who -> List.contains who saved.Before.Party)
            |> Option.map (fun who -> who, spec)
        | _ -> None)

/// Members' own things handed to somebody outside the party: the giver and the thing.
let handedOver (saved: Saved) (ops: Op list) =
    let holder = Denials.holderOf saved.Before Set.empty

    ops
    |> List.choose (function
        | TransferItem(id, Destination target) ->
            match holder (Id.item id), holder target with
            | Some giver, Some taker when
                List.contains giver saved.Before.Party && not (List.contains taker saved.Before.Party)
                ->
                Some(giver, id, taker)
            | _ -> None
        | _ -> None)

let found =
    all
    |> List.collect (fun saved ->
        saved.Answers
        |> List.choose (fun ops ->
            match coinsMade saved ops with
            | [] -> None
            | coins -> Some(saved, ops, coins, handedOver saved ops)))

let shape (_, ops: Op list, coins: (CharacterId * NewItem) list, handed: (CharacterId * ItemId * CharacterId) list) =
    let who, _ = coins.Head
    let own = ops |> List.choose (function ChangeGold(payee, cp) when payee = who -> Some cp | _ -> None)

    [ (match handed with
       | [] -> "nothing handed over"
       | [ giver, _, _ ] when giver = who -> "own thing handed over"
       | _ -> "another's thing, or several, handed over")
      (if own |> List.exists (fun cp -> cp > 0) then "purse up"
       elif own.IsEmpty then "purse as it was"
       else "purse down") ]
    |> String.concat ", "

printfn "%d answers read; %d make coin in a member's hands" (all |> List.sumBy _.Answers.Length) found.Length
for name, count in found |> List.countBy shape |> List.sortByDescending snd do
    printfn "  %4d %s" count name

for entry in found |> List.filter (fun (_, _, _, handed) -> not handed.IsEmpty) |> List.sortBy (fun ((saved, _, _, _) as entry) -> shape entry, saved.Input) do
    let saved, ops, _, _ = entry
    printfn "\n[%s] %s %s\n  > %s" (shape entry) saved.Run saved.Key saved.Input

    for op in ops do
        if op.IsTransferItem || op.IsCreateItem || op.IsChangeGold || op.IsPromiseReward || op.IsPayPromise || op.IsCompleteQuest then
            printfn "  %s" (Json.serialize op)

printfn "\nnothing handed over"
for (shape, saved, made, coin), entries in
    found
    |> List.filter (fun (_, _, _, handed) -> handed.IsEmpty)
    |> List.groupBy (fun ((saved, ops, coins, _) as entry) ->
        shape entry,
        saved.Input,
        (coins |> List.map (fun (who, spec) -> $"{spec.Name} {defaultArg spec.ValueCp 0}x{spec.Quantity}->{Id.character who}") |> String.concat ", "),
        (ops
         |> List.choose (function
             | ChangeGold(who, cp) -> Some $"{Id.character who} {cp}"
             | TransferItem(id, _) -> Some $"moves {Id.item id}"
             | DestroyItem(id, _) -> Some $"destroys {Id.item id}"
             | PayPromise _ -> Some "pays a promise"
             | PromiseReward _ -> Some "promises"
             | _ -> None)
         |> String.concat ", "))
    |> List.sortBy fst do
    printfn "NH x%d [%s] %s | %s | > %s" entries.Length shape made coin saved

// Treasure of any name made in the hands of a member whose own thing goes to an outsider: is a name list needed at all?
printfn "\nany treasure beside a handover, not named as coin"
all
|> List.collect (fun saved ->
    saved.Answers
    |> List.collect (fun ops ->
        let givers = handedOver saved ops |> List.map (fun (giver, _, _) -> giver)

        ops
        |> List.choose (function
            | CreateItem spec when spec.Category = ItemCategory.Treasure && not (coinName.IsMatch(spec.Name.Trim())) ->
                let (Destination target) = spec.Destination
                if givers |> List.map Id.character |> List.contains target then Some(saved.Input, spec.Name) else None
            | _ -> None)))
|> List.countBy id
|> List.sort
|> List.iter (fun ((input, name), count) -> printfn "OT x%d %s | > %s" count name input)
