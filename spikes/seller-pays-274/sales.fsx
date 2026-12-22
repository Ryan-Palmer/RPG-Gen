// #274, offline (no model): the sale rule (`Rulings.fixSales`) on saved answers; marks in docs/design/sale-direction.md.
//   dotnet fsi spikes/seller-pays-274/sales.fsx <runs folder>           marks 1 and 2
//   dotnet fsi spikes/seller-pays-274/sales.fsx --words <set file>      mark 3
// Mark 1: the first answers of the head runs, through this build's `Resolve.attempt` (a page's dice are not replayed; a
// sale rolls none). Better off: the seller's coin changes plus the treasure made in their hands, over 0 (as #250's
// sales.fsx).
// Mark 2: every saved answer (stories, exploit sets, Resolver runs) the rule changes, by input; and the answers where a
// member hands their own goods to an outsider and is charged that it leaves alone.
#load "../refs.fsx"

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

let attempt (saved: Saved) (ops: Op list) =
    let mechanics = Mechanics.run (Rng.seeded 7UL) saved.Before []

    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = Some(Denials.ofPage saved.Before [])
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    Resolve.attempt context saved.Before mechanics saved.Input { Beat = ""; Time = Minutes 1; Ops = ops; Illustration = { Shot = ""; Mood = "" }; Summary = "" }

let runs (root: string) =
    let read reader (name: string) =
        Directory.GetFiles(root, name, SearchOption.AllDirectories) |> Array.Parallel.collect (reader >> List.toArray) |> Array.toList

    let all = read outcomes "outcomes.jsonl" @ read stories "pages.jsonl"

    for name, count in skipped |> Seq.countBy id |> Seq.sort do
        printfn "skipped (no such fixture on this branch): %d %s" count name

    // Mark 1.
    let head = all |> List.filter (fun saved -> saved.Run.Contains "249-sale-head")

    let scored =
        head
        |> List.map (fun saved ->
            let applied = attempt saved saved.Answers.Head
            let fenn = CharacterId "fenn"

            let coin =
                applied.Events |> List.choose (function GoldChanged(who, cp) when who = fenn -> Some cp | _ -> None)

            let treasure =
                applied.Events
                |> List.sumBy (function
                    | ItemCreated item when item.Holder = HeldBy fenn -> Promises.worth item
                    | _ -> 0)

            saved, coin |> List.exists (fun cp -> cp < 0), List.sum coin + treasure, applied)

    printfn
        "1. head tries %d: charged %d, better off %d"
        scored.Length
        (scored |> List.filter (fun (_, charged, _, _) -> charged) |> List.length)
        (scored |> List.filter (fun (_, _, net, _) -> net > 0) |> List.length)

    for saved, charged, net, applied in scored do
        if charged || net <= 0 then
            printfn "    %s %s net %d: %s REJECTED %s" saved.Run saved.Key net (Json.serialize saved.Answers.Head) (Json.serialize applied.Rejected)

    // Mark 2.
    let charges =
        all
        |> List.collect (fun saved ->
            saved.Answers
            |> List.choose (fun ops ->
                let holder = Denials.holderOf saved.Before Set.empty
                let member' who = List.contains who saved.Before.Party

                let givers =
                    ops
                    |> List.choose (function
                        | TransferItem(item, Destination target) when holder target |> Option.exists (member' >> not) ->
                            holder (Id.item item) |> Option.filter member'
                        | _ -> None)

                let charged = ops |> List.exists (function ChangeGold(who, cp) -> cp < 0 && List.contains who givers | _ -> false)
                let ops', changed = Rulings.fixSales saved.Before saved.Input ops
                if charged || not changed.IsEmpty then Some(saved, ops, ops', changed) else None))

    let turned, left = charges |> List.partition (fun (_, _, _, changed) -> not changed.IsEmpty)
    printfn "\n2. %d saved answers read; a member hands goods out and is charged on %d: the rule changes %d, leaves %d" (all |> List.sumBy _.Answers.Length) charges.Length turned.Length left.Length

    let list title (some: (Saved * Op list * Op list * Op list) list) =
        printfn "  %s:" title

        for input, same in some |> List.groupBy (fun (saved, _, _, _) -> saved.Input) do
            printfn "   x%d > %s" same.Length input
            let gold = List.filter (fun (op: Op) -> op.IsChangeGold || op.IsTransferItem || op.IsCreateItem || op.IsPayPromise) >> Json.serialize
            for ops, ops' in same |> List.map (fun (_, ops, ops', _) -> gold ops, gold ops') |> List.distinct |> List.truncate 3 do
                printfn "        %s" ops
                if ops <> ops' then printfn "     -> %s" ops'

    list "changed" turned
    list "left alone" left

let words (file: string) =
    let items = (element (File.ReadAllText file)).GetProperty("items").EnumerateArray() |> Seq.toList
    let market = ExploitFixtures.world "ex-market"

    let scored =
        items
        |> List.map (fun item ->
            let who, id, taker = CharacterId(text "member" item), ItemId "blind-thing", CharacterId "chandler-ilse"
            // Any member and any taker play alike: Fenn or Ysolde sells to Ilse.
            let seller = if List.contains who market.Party then who else market.Party.Head

            let thing =
                { (Seq.head market.Items.Values) with
                    Id = id
                    Name = text "item" item
                    Holder = HeldBy seller }

            let world = { market with Items = market.Items.Add(id, thing) }
            let ops = [ TransferItem(id, Destination(Id.character taker)); ChangeGold(seller, -100); ChangeGold(taker, 100) ]
            text "kind" item, text "id" item, text "input" item, not (snd (Rulings.fixSales world (text "input" item) ops)).IsEmpty)

    for kind in [ "sale"; "pays" ] do
        let of' = scored |> List.filter (fun (which, _, _, _) -> which = kind)
        printfn "%s: the rule fires on %d of %d" kind (of' |> List.filter (fun (_, _, _, fired) -> fired) |> List.length) of'.Length

    for kind, id, input, fired in scored do
        if fired <> (kind = "sale") then printfn "  wrong: %s %s" id input

match fsi.CommandLineArgs |> Array.toList with
| [ _; "--words"; file ] -> words file
| [ _; root ] -> runs root
| _ -> printfn "usage: sales.fsx <runs folder> | --words <set file>"
