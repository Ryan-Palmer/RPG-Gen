// #274, offline (no model): how often the sale question (Core/Sales.fs) would be asked on saved answers, and by which
// lines; docs/design/sale-direction.md sections 8 and 9.
//   dotnet fsi spikes/seller-pays-274/sales.fsx <runs folder>
// Every saved answer (stories, exploit sets, Resolver runs) is read; a page's dice are not replayed. Until 22 Dec this
// script scored the word rule (sections 4 and 5): see it at 725e5fb1.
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
    |> Seq.filter (fun line -> line.Contains "ChangeGold" && line.Contains "TransferItem")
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

/// The wider case, as built before the plain shape (f2321cc7): a named thing leaves for an outsider and its owner is
/// charged, whatever else the answer holds. Returns the owner and the taker of the first such thing.
let charged (saved: Saved) (ops: Op list) =
    let holder = Denials.holderOf saved.Before Set.empty

    let named (id: ItemId) =
        saved.Before.Items.TryFind id
        |> Option.exists (fun item ->
            Text.RegularExpressions.Regex.IsMatch(
                saved.Input,
                $@"\b{Text.RegularExpressions.Regex.Escape(Array.last (item.Name.Split ' '))}(?:s|es)?\b",
                Text.RegularExpressions.RegexOptions.IgnoreCase
            ))

    ops
    |> List.tryPick (function
        | TransferItem(id, Destination target) when named id ->
            match holder (Id.item id), holder target with
            | Some owner, Some taker when
                List.contains owner saved.Before.Party
                && not (List.contains taker saved.Before.Party)
                && ops |> List.exists (function ChangeGold(who, cp) -> who = owner && cp < 0 | _ -> false)
                ->
                Some(owner, taker)
            | _ -> None
        | _ -> None)

/// What stands beside the sale in an answer the plain shape leaves alone.
let beside (saved: Saved) (ops: Op list) (owner: CharacterId, taker: CharacterId) =
    [ if ops |> List.exists _.IsPromiseReward then "a promise"
      if ops |> List.exists _.IsPayPromise then "a promise paid"
      if ops |> List.exists _.IsCreateItem then "a thing or coins made"
      if (ops |> List.filter _.IsTransferItem).Length > 1 then "more than one handover"
      if not (ops |> List.exists (function ChangeGold(who, cp) -> who = taker && cp > 0 | _ -> false)) then "no gain for the buyer"
      if (ops |> List.filter _.IsChangeGold).Length > 2 then "other coin" ]
    |> String.concat ", "

let found =
    all
    |> List.collect (fun saved ->
        saved.Answers
        |> List.choose (fun ops ->
            charged saved ops
            |> Option.map (fun sale -> saved, (Sales.asked saved.Before saved.Input ops).IsSome, beside saved ops sale)))

let report name (some: (Saved * bool * string) list) =
    let plain, left = some |> List.partition (fun (_, asked, _) -> asked)
    printfn "%s: a charged owner's named thing leaves on %d answers; asked %d, left as written %d" name some.Length plain.Length left.Length

    for why, count in left |> List.countBy (fun (_, _, why) -> why) |> List.sortByDescending snd do
        printfn "    %d with %s" count why

printfn "%d saved answers read" (all |> List.sumBy _.Answers.Length)
report "all" found
report "head's 30 sale tries" (found |> List.filter (fun (saved, _, _) -> saved.Run.Contains "249-sale-head"))

for input, count in found |> List.filter (fun (_, asked, _) -> asked) |> List.countBy (fun (saved, _, _) -> saved.Input) do
    printfn "  asked x%d > %s" count input
