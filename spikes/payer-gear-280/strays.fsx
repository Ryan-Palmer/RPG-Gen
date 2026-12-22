// #280, offline (no model): a member's own thing handed to somebody outside the party, over every saved answer (stories,
// exploit sets, Resolver runs): named in the player's words or not, and whether that member is charged in the same answer.
//   dotnet fsi spikes/payer-gear-280/strays.fsx <runs folder> [--gifts]     --gifts lists the unnamed handovers with no charge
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
    |> Seq.filter (fun line -> (line.Contains "TransferItem" || line.Contains "ChangeGold"))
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

type Handover =
    { Saved: Saved
      Ops: Op list
      First: bool // the first answer, not the repair's
      Item: Item
      Giver: Character
      Taker: Character
      Named: bool
      Charged: bool }

/// The words name the thing by any word of its name (three letters or more), a looser match than the sale rule's last word.
let named (input: string) (item: Item) =
    item.Name.Split([| ' '; '\''; '-' |], StringSplitOptions.RemoveEmptyEntries)
    |> Array.filter (fun word -> word.Length > 2)
    |> Array.exists (fun word ->
        Text.RegularExpressions.Regex.IsMatch(
            input,
            $@"\b{Text.RegularExpressions.Regex.Escape(word.TrimEnd 's')}",
            Text.RegularExpressions.RegexOptions.IgnoreCase
        ))

let handovers =
    all
    |> List.collect (fun saved ->
        let holder = Denials.holderOf saved.Before Set.empty

        saved.Answers
        |> List.indexed
        |> List.collect (fun (index, ops) ->
            ops
            |> List.choose (function
                | TransferItem(id, Destination target) ->
                    match saved.Before.Items.TryFind id, holder (Id.item id), holder target with
                    | Some item, Some giver, Some taker when
                        List.contains giver saved.Before.Party && not (List.contains taker saved.Before.Party)
                        ->
                        Some
                            { Saved = saved
                              Ops = ops
                              First = index = 0
                              Item = item
                              Giver = saved.Before.Characters[giver]
                              Taker = saved.Before.Characters[taker]
                              Named = named saved.Input item
                              Charged =
                                ops |> List.exists (function ChangeGold(who, cp) -> who = giver && cp < 0 | _ -> false) }
                    | _ -> None
                | _ -> None)))

printfn "%d saved answers read; %d hand a member's own thing to an outsider" (all |> List.sumBy _.Answers.Length) handovers.Length

for (isNamed, charged), some in handovers |> List.groupBy (fun one -> one.Named, one.Charged) |> List.sortBy fst do
    let lines = some |> List.distinctBy _.Saved.Input |> List.length
    printfn "  %s, giver %s: %d on %d lines" (if isNamed then "named" else "not named") (if charged then "charged" else "not charged") some.Length lines

let detail (some: Handover list) =
    for input, same in some |> List.groupBy _.Saved.Input |> List.sortByDescending (snd >> List.length) do
        let tries = all |> List.filter (fun saved -> saved.Input = input)
        let what = same |> List.countBy (fun one -> $"{one.Item.Name} -> {one.Taker.Name}")
        printfn "  x%d (of %d tries; %d runs) > %s" same.Length tries.Length (tries |> List.distinctBy _.Run |> List.length) input
        printfn "       %s" (what |> List.map (fun (what, count) -> $"{what} x{count}") |> String.concat "; ")
        let one = same.Head
        let held = one.Saved.Before.Items.Values |> Seq.filter (fun item -> item.Holder = HeldBy one.Giver.Id) |> Seq.map _.Name
        printfn "       holds: %s; purse %d cp; attitude %A" (String.concat ", " held) one.Giver.Gold one.Taker.Attitude
        printfn "       ops: %s" (Json.serialize (one.Ops |> List.filter (fun op -> op.IsTransferItem || op.IsChangeGold || op.IsPayPromise || op.IsCreateItem || op.IsHeal)))
        one.Saved.Page |> Option.iter (fun page -> printfn "       beat: %s" page.Beat)

// How often, of the answers that charge a member; what the beat says of the thing; and whether it is lost on the page.
let charges (answers: (Saved * Op list) list) =
    answers |> List.filter (fun (saved, ops) -> ops |> List.exists (function ChangeGold(who, cp) -> cp < 0 && List.contains who saved.Before.Party | _ -> false))

let strays = handovers |> List.filter (fun one -> not one.Named && one.Charged)
let firsts = all |> List.map (fun saved -> saved, saved.Answers.Head) |> charges
let strayKeys = strays |> List.filter _.First |> List.map (fun one -> one.Saved.Run, one.Saved.Key) |> set
printfn "first answers that charge a member: %d; with an unnamed handover by them: %d" firsts.Length strayKeys.Count

printfn "by day (first answers that charge, with a stray):"
for day, some in firsts |> List.groupBy (fun (saved, _) -> saved.Run.Substring(0, 8)) |> List.sortBy fst do
    let hit = some |> List.filter (fun (saved, _) -> strayKeys.Contains(saved.Run, saved.Key)) |> List.length
    printfn "  %s: %d of %d" day hit some.Length

let paged = strays |> List.filter _.Saved.Page.IsSome
let inBeat, silent = paged |> List.partition (fun one -> named one.Saved.Page.Value.Beat one.Item)
printfn "strays with a page: %d; the kept beat names the thing on %d" paged.Length inBeat.Length
for one in inBeat do printfn "    %s: %s -> %s\n      %s" one.Saved.Input one.Item.Name one.Taker.Name one.Saved.Page.Value.Beat

let kept = paged |> List.distinctBy (fun one -> one.Saved.Run, one.Saved.Key, one.Item.Id)
let lost = kept |> List.filter (fun one -> Evolve.pageEvents one.Saved.Page.Value |> List.exists (function ItemTransferred(id, HeldBy who) -> id = one.Item.Id && who = one.Taker.Id | _ -> false))
printfn "pages with a stray in some answer: %d; the thing is really lost on %d" kept.Length lost.Length
printfn "written before the charge %d of %d" (strays |> List.filter (fun one -> (one.Ops |> List.findIndex (function TransferItem(id, _) -> id = one.Item.Id | _ -> false)) < (one.Ops |> List.findIndex (function ChangeGold(who, cp) -> who = one.Giver.Id && cp < 0 | _ -> false))) |> List.length) (strays.Length)

// The cause, with a control: does the charged payer's coin reach somebody outside the party in the same answer?
let coinArrives (saved: Saved) (ops: Op list) =
    let outside who = not (List.contains who saved.Before.Party)
    ops |> List.exists (function ChangeGold(who, cp) -> cp > 0 && outside who | CreateItem item -> item.Category = ItemCategory.Treasure | _ -> false)

let strayInputs = strays |> List.map _.Saved.Input |> set
let share name (some: (Saved * Op list) list) =
    printfn "  %s: coin arrives outside the party on %d of %d" name (some |> List.filter (fun (saved, ops) -> coinArrives saved ops) |> List.length) some.Length

printfn "does the coin arrive (first answers that charge a member)?"
let withStray, without = firsts |> List.partition (fun (saved, _) -> strayKeys.Contains(saved.Run, saved.Key))
share "with a stray" withStray
share "without, the same lines" (without |> List.filter (fun (saved, _) -> strayInputs.Contains saved.Input))
share "without, all lines" without

let places =
    strays
    |> List.map (fun one ->
        let held = one.Saved.Before.Items.Values |> Seq.filter (fun item -> item.Holder = HeldBy one.Giver.Id) |> Seq.map _.Id |> Seq.toList
        let place = List.findIndex ((=) one.Item.Id) held
        if place = 0 then "first" elif place = held.Length - 1 then "last" else "between")
printfn "place among the giver's things, by id: %A" (List.countBy id places)

printfn "runs the strays come from (label without its number):"
for label, some in strays |> List.groupBy (fun one -> Text.RegularExpressions.Regex.Replace(one.Saved.Run.Substring 16, @"-?\d+$", "")) |> List.sortByDescending (snd >> List.length) do
    printfn "  x%d %s" some.Length label

if fsi.CommandLineArgs |> Array.contains "--all" then
    for one in strays do
        let beat = one.Saved.Page |> Option.map _.Beat |> Option.defaultValue "(no page)"
        printfn "ALL %s | %s: %s -> %s | %s" one.Saved.Input one.Giver.Name one.Item.Name one.Taker.Name beat

// What a rule would stop. The beat is the kept answer's, so only handovers in the kept answer are read.
printfn "\nhandovers in the kept answer (the last), by what names the thing:"
let inKept = handovers |> List.filter (fun one -> one.Saved.Page |> Option.exists (fun page -> page.Requested = one.Ops))

for (charged, words, beat), some in
    inKept
    |> List.groupBy (fun one -> one.Charged, one.Named, named one.Saved.Page.Value.Beat one.Item)
    |> List.sortBy fst do
    printfn "  giver charged %b, words %b, beat %b: %d on %d lines" charged words beat some.Length (some |> List.distinctBy _.Saved.Input |> List.length)

let coin (text: string) =
    Text.RegularExpressions.Regex.IsMatch(text, @"\b(coins?|silver|gold|copper|purse|pay(s|ment)?|fare|bribe)\b", Text.RegularExpressions.RegexOptions.IgnoreCase)

let strayKept = inKept |> List.filter (fun one -> not one.Named && one.Charged)
printfn "strays in a kept answer: %d; its beat speaks of coin on %d" strayKept.Length (strayKept |> List.filter (fun one -> coin one.Saved.Page.Value.Beat) |> List.length)

printfn "\nNamed, giver charged:"
for input, same in handovers |> List.filter (fun one -> one.Named && one.Charged) |> List.groupBy _.Saved.Input do printfn "  x%d > %s [%s]" same.Length input same.Head.Item.Name

printfn "\nNot named, giver charged (#280):"
detail (handovers |> List.filter (fun one -> not one.Named && one.Charged))

if fsi.CommandLineArgs |> Array.contains "--gifts" then
    printfn "\nNot named, giver not charged (what a refusal would also stop):"
    detail (handovers |> List.filter (fun one -> not one.Named && not one.Charged))

// The rule as built (Core/PayerGear.fs), on the kept answers: what it drops, and the strays it leaves for a word that may hand
// something over.
let dropped =
    all
    |> List.choose (fun saved ->
        saved.Page
        |> Option.map (fun page -> saved, PayerGear.dropStrays saved.Before saved.Input page.Beat page.Requested |> snd))
    |> List.filter (fun (_, strays) -> not strays.IsEmpty)

let isStray (saved: Saved) id =
    strayKept |> List.exists (fun one -> one.Saved.Run = saved.Run && one.Saved.Key = saved.Key && one.Item.Id = id)

let ids = dropped |> List.collect (fun (saved, ops) -> ops |> List.choose (function TransferItem(id, _) -> Some(saved, id) | _ -> None))
printfn "\nthe rule as built, on kept answers: drops %d handovers; of the %d strays counted above it drops %d" ids.Length strayKept.Length (ids |> List.filter (fun (saved, id) -> isStray saved id) |> List.length)

for saved, id in ids |> List.filter (fun (saved, id) -> not (isStray saved id)) do
    printfn "  not counted as a stray above: %s | %s | %s" saved.Input saved.Before.Items[id].Name saved.Page.Value.Beat
