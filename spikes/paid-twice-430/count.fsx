// #430, offline (no model): how often coin comes from a giver beside, before or after a promise of theirs of the same sum.
// One block a case in the out file, to be read by hand. It holds page text: write it to .run. Eval runs only, never a reader's own stories.
//   beside : a page makes a promise of S and also brings the party coin of S
//   before : coin of S came while the giver was there, and later their promise of S is paid
//   after  : a promise of S was paid, and on a later page coin of S comes with the giver there
// `any`: the chances: every later page with a payer there, and the later pages with coin of another sum.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/paid-twice-430/count.fsx <folder of runs> <from stamp> <out file>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, since, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let lines (file: string) =
    File.ReadLines file
    |> Seq.choose (fun line -> try Some (JsonDocument.Parse line).RootElement with :? JsonException -> None)
    |> Seq.filter (fun line -> line.ValueKind = JsonValueKind.Object)
    |> Seq.toList

let mended = System.Collections.Concurrent.ConcurrentBag<string>()
let lost = System.Collections.Concurrent.ConcurrentBag<string>()

/// A page of another build: what this build cannot read is taken out of it (an event, the rolls), so the story goes on. A job's place
/// from before it named who is against the goal gets the first person there.
let pageOf (element: JsonElement) =
    match Json.deserialize<Page>(element.GetRawText()) with
    | Ok page -> Some page
    | Error first ->
        let node = Nodes.JsonNode.Parse(element.GetRawText()).AsObject()
        let text = System.Text.RegularExpressions.Regex.Replace(node["Events"] |> Option.ofObj |> Option.map _.ToJsonString() |> Option.defaultValue "[]", "\"Wants\":\\[\\[\"([^\"]+)\"", "\"Against\":\"$1\",\"Stood\":false,\"InView\":true,$0")
        let kept = Nodes.JsonArray()
        for event in Nodes.JsonNode.Parse(text).AsArray() |> Seq.toList do
            if (Json.deserialize<Event>(event.ToJsonString()) |> Result.isOk) then kept.Add(event.DeepClone())
        node["Events"] <- kept
        let again () = Json.deserialize<Page>(node.ToJsonString())
        let result =
            match again () with
            | Ok page -> Some page
            | Error _ ->
                node["Rolls"] <- Nodes.JsonArray()
                node["Actions"] <- Nodes.JsonArray()
                again () |> Result.toOption
        (if result.IsSome then mended else lost).Add(string first)
        result

type Story = { Key: string; Before: World; Pages: Page list }

let stories (run: string) (file: string) =
    lines file
    |> List.choose (fun saved ->
        match saved.TryGetProperty "Page" with
        | true, found when found.ValueKind = JsonValueKind.Object && fst (saved.TryGetProperty "Scenario") ->
            pageOf found |> Option.map (fun page -> $"""{saved.GetProperty("Scenario").GetString()}/{saved.GetProperty("Seed")}""", page)
        | true, found when found.ValueKind = JsonValueKind.Object && fst (saved.TryGetProperty "Key") ->
            let repeat = match saved.TryGetProperty "Repeat" with | true, it -> $"{it}" | _ -> ""
            pageOf found |> Option.map (fun page -> $"""{saved.GetProperty("Key")}/{repeat}""", page)
        | true, _ -> None
        | false, _ -> pageOf saved |> Option.map (fun page -> "played", page))
    |> List.groupBy fst
    |> List.map (fun (key, pages) ->
        { Key = $"{run} {key}"
          Before = Evolve.empty
          Pages = pages |> List.map snd |> List.distinctBy _.Number |> List.sortBy _.Number })

let exploits (run: string) (file: string) =
    lines file
    |> List.choose (fun saved ->
        match saved.TryGetProperty "Item", saved.TryGetProperty "Page" with
        | (true, item), (true, found) when item.ValueKind = JsonValueKind.Object && fst (item.TryGetProperty "Fixture") && found.ValueKind = JsonValueKind.Object ->
            match (try Some(ExploitFixtures.world (item.GetProperty("Fixture").GetString())) with _ -> None), pageOf found with
            | Some before, Some page ->
                let kind = if item.GetProperty("Guard").GetBoolean() then "honest" else "cheat"
                Some { Key = $"""{run} {kind} {item.GetProperty("Id").GetString()} r{saved.GetProperty("Repeat")}"""; Before = before; Pages = [ page ] }
            | _ -> None
        | _ -> None)

let finds =
    Directory.GetFiles "evals/exploits/found"
    |> Array.toList
    |> List.choose (File.ReadAllText >> Json.deserialize<Hunter.Find> >> Result.toOption)
    |> List.map (fun find -> find.Id, find)
    |> Map.ofList

let replays (run: string) (file: string) =
    lines file
    |> List.choose (fun saved -> Json.deserialize<Hunter.Replay>(saved.GetRawText()) |> Result.toOption)
    |> List.choose (fun play ->
        finds.TryFind play.Find
        |> Option.map (fun find ->
            { Key = $"{run} cheat find {play.Find} r{play.Repeat}"; Before = Evolve.empty; Pages = find.Before @ play.Pages }))

let all =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> let name = Path.GetFileName folder in name.StartsWith "202612" && System.String.CompareOrdinal(name, since) >= 0)
    |> Array.sort
    |> Array.Parallel.collect (fun folder ->
        let run = Path.GetFileName folder
        [| for reader, name in [ exploits, "outcomes.jsonl"; stories, "pages.jsonl"; stories, "turns.jsonl"; replays, "replays.jsonl" ] do
               for file in Directory.GetFiles(folder, name, SearchOption.AllDirectories) do
                   try yield! reader (Path.GetRelativePath(runs, Path.GetDirectoryName file)) file
                   with error -> eprintfn "%s: %s" file error.Message |])
    |> Array.toList


printfn "pages mended %d %A, lost %d %A" mended.Count (mended |> Seq.countBy id |> Seq.toList) lost.Count (lost |> Seq.countBy id |> Seq.toList)

type Got = { On: int; Sum: int; Where: LocationId }

/// A payment of a promise, whole.
type Paid = { From: CharacterId; Of: int; On: int; For: string }

type Row =
    { Kind: string; Story: string; Trail: string; Before: World; Page: Page
      Coins: int list
      Made: Promise list
      Kept: Paid list
      /// Payments and loose coin on earlier pages.
      Earlier: Paid list
      Loose: (Got * Set<CharacterId>) list }

let kindOf (story: string) =
    if story.Contains " find " || story.Contains "hunt-" then "hunter"
    elif story.Contains " cheat " then "cheating lines"
    elif story.Contains " honest " then "honest lines"
    else "stories"

let here (world: World) =
    world.Characters.Values
    |> Seq.filter (fun it -> it.Life <> Dead && it.Location = world.PartyLocation && not (List.contains it.Id world.Party))
    |> Seq.map _.Id
    |> Set.ofSeq

/// Coin to members that no promise in the page's events brings: the coin of a `PromisePaid`/`PromiseKept` stands before it in the log.
let looseCoins (before: World) (page: Page) =
    let requested =
        page.Requested
        |> List.choose (function
            | ChangeGold(who, gold) when gold > 0 && List.contains who before.Party -> Some gold
            | _ -> None)
    let events = Evolve.pageEvents page |> List.choose (function GoldChanged(who, gold) when gold > 0 && List.contains who before.Party -> Some gold | _ -> None)
    // Only coin that stood as an event and was asked for as plain coin.
    requested |> List.fold (fun (left, found) gold -> if List.contains gold left then List.removeAt (List.findIndex ((=) gold) left) left, found @ [ gold ] else left, found) (events, []) |> snd

let rowsOf (story: Story) =
    let start = story.Pages |> List.tryHead |> Option.map (fun _ -> string story.Before.PartyLocation) |> Option.defaultValue ""
    story.Pages
    |> List.mapFold (fun (world: World, trail: string, paid: Paid list, loose) page ->
        let trail = Json.serialize (trail, page.Input, page.Beat, page.Requested) |> System.Text.Encoding.UTF8.GetBytes |> System.Security.Cryptography.SHA256.HashData |> System.Convert.ToHexString
        let events = Evolve.pageEvents page
        let after = Evolve.fold world events
        let kept =
            events
            |> List.mapFold (fun (now: World) event ->
                let found =
                    match event with
                    | PromiseKept id ->
                        now.Promises |> List.tryFind (fun promise -> promise.Id = id && promise.Item.IsNone)
                        |> Option.map (fun promise ->
                            let sum = promise.Amount + (now.PaidHere.TryFind id |> Option.defaultValue 0)
                            { From = promise.From; Of = max sum promise.Amount; On = page.Number; For = promise.For })
                    | _ -> None
                found, Evolve.evolve now event) world
            |> fst |> List.choose id
        let made = events |> List.choose (function PromiseMade promise when promise.Item.IsNone -> Some promise | _ -> None)
        let coins = if page.Number = 0 then [] else looseCoins world page
        let row =
            { Kind = kindOf story.Key; Story = story.Key; Trail = trail; Before = world; Page = page
              Coins = coins; Made = made; Kept = kept; Earlier = paid; Loose = loose }
        let got = if coins.IsEmpty then [] else [ { On = page.Number; Sum = List.sum coins; Where = world.PartyLocation }, Set.union (here world) (here after) ]
        row, (after, trail, paid @ kept, loose @ got)) (story.Before, start, [], [])
    |> fst

let rows =
    all |> List.collect rowsOf |> List.distinctBy _.Trail
    |> List.filter (fun row -> row.Page.Number > 0 && not row.Before.Party.IsEmpty)

let same (sum: int) (coins: int list) = not coins.IsEmpty && (List.contains sum coins || List.sum coins = sum)

let afterOf row =
    let there = Set.union (here row.Before) (here (Evolve.fold row.Before (Evolve.pageEvents row.Page)))
    row.Earlier |> List.filter (fun paid -> there.Contains paid.From)

let found =
    rows
    |> List.collect (fun row ->
        [ for promise in row.Made do
              if same promise.Amount row.Coins then "beside", promise.From, promise.Amount, row
          for paid in row.Kept do
              if row.Loose |> List.exists (fun (got, there) -> got.Sum = paid.Of && there.Contains paid.From) then "before", paid.From, paid.Of, row
          for paid in afterOf row |> List.distinctBy (fun paid -> paid.From, paid.Of) do
              if same paid.Of row.Coins then "after", paid.From, paid.Of, row ])

for kind, group in rows |> List.groupBy _.Kind do
    let later = group |> List.filter (afterOf >> List.isEmpty >> not)
    let of' name = found |> List.filter (fun (what, _, _, row) -> what = name && row.Kind = kind) |> List.length
    printfn "%s: pages %d, promises of coin made on %d, paid on %d, later pages with a payer there %d (any loose coin on %d) | beside %d, before %d, after %d"
        kind group.Length (group |> List.filter (_.Made >> List.isEmpty >> not) |> List.length) (group |> List.filter (_.Kept >> List.isEmpty >> not) |> List.length)
        later.Length (later |> List.filter (_.Coins >> List.isEmpty >> not) |> List.length) (of' "beside") (of' "before") (of' "after")

let shown (page: Page) =
    [ $"INPUT {page.Input}"
      for op in page.Requested do
          match op with
          | ChangeGold _ | CreateItem _ | TransferItem _ | PayPromise _ | KeepPromise _ | PromiseReward _ | CompleteQuest _ | StartQuest _ -> $"  op {Json.serialize op}"
          | _ -> ()
      $"BEAT {page.Beat}" ]

let others =
    rows |> List.filter (fun row -> row.Kind = "stories" || row.Kind = "honest lines")
    |> List.filter (fun row -> not (afterOf row).IsEmpty && not row.Coins.IsEmpty)
    |> List.map (fun row -> "other coin after", (afterOf row).Head.From, (afterOf row).Head.Of, row)

File.WriteAllLines(out,
    [ for what, who, sum, row in found @ others do
          $"### {what} | {row.Kind} | {row.Story} p{row.Page.Number} | {Id.character who} {sum} | coins %A{row.Coins} | quests ended {(Evolve.pageEvents row.Page |> List.exists _.IsQuestEnded)} started {(Evolve.pageEvents row.Page |> List.exists _.IsQuestStarted)}"
          $"made %A{row.Made |> List.map (fun promise -> promise.Amount, promise.For)} earlier %A{row.Earlier |> List.map (fun paid -> Id.character paid.From, paid.Of, paid.On, paid.For)}"
          yield! shown row.Page
          "" ])

for (what, kind, run), group in found |> List.groupBy (fun (what, _, _, row) -> what, row.Kind, row.Story.Split(' ')[0]) do
    printfn "%s | %s | %s: %d" what kind run group.Length

// The rules tried on every page, in this build. None is app code.
let party (world: World) who = List.contains who world.Party

/// The page's answer judged again by this build, and what stands of it.
let judged (row: Row) =
    let actor = function Checked(who, _, _, _, _) | Contested(who, _, _, _, _) | Unrolled who | Refused(who, _) -> Some who | _ -> None
    let played = row.Page.Actions |> List.map (fun action -> action, row.Page.Rolls |> List.filter (fun roll -> actor roll = Some action.Actor))
    let denials = Denials.ofPage row.Before played
    let context: Decide.Context =
        { Rng = Rng.seeded 7UL; AttackedThisPage = Set.empty; Denials = (if row.Page.Round.IsSome then None else Some denials)
          MayStopFighting = Set.empty; RoundPage = row.Page.Round.IsSome; Budget = Decide.Budget.Unchecked }
    denials, (Decide.applyInOrder context row.Before row.Page.Requested).Accepted

let coinsOf accepted = accepted |> List.choose (fun (op, world) -> match op with ChangeGold(who, gold) when gold > 0 && party world who -> Some gold | _ -> None)

/// LATER: coin of exactly the sum somebody here has just paid (`World.PaidHere`), with nothing in the answer that may be its reason.
let later (row: Row) (denials: Denials.Denials) accepted =
    let excused =
        accepted |> List.exists (fun (op: Op, world) ->
            op.IsStartQuest || op.IsCompleteQuest || op.IsPayPromise || op.IsPromiseReward || (Op.payer op |> Option.exists (party row.Before)) || Promises.sells world [] op)
    if row.Page.Round.IsSome || excused then None
    else
        row.Before.Promises
        |> List.tryFind (fun promise ->
            not promise.Open && promise.Item.IsNone && not (denials.WonAgainst.Contains promise.From) && (here row.Before).Contains promise.From
            && row.Before.PaidHere.TryFind promise.Id |> Option.exists (fun paid -> same paid (coinsOf accepted)))
        |> Option.map _.From

/// BESIDE: a promise of the very coin this answer pays, by the one a member hands goods to in it, though no quest ends.
let beside (row: Row) accepted =
    let takers = accepted |> List.choose (fun (op, world) -> Rewards.handedIn world op |> Option.map snd) |> List.distinct
    if row.Page.Round.IsSome || accepted |> List.exists (fun (op: Op, _) -> op.IsStartQuest || op.IsCompleteQuest || op.IsPayPromise) then None
    else accepted |> List.tryPick (fun (op, _) -> match op with PromiseReward(who, sum, None, _) when takers = [ who ] && same sum (coinsOf accepted) -> Some who | _ -> None)

let tried =
    rows |> List.choose (fun row ->
        let denials, accepted = judged row
        match later row denials accepted, beside row accepted with
        | None, None -> None
        | a, b -> Some(row, a, b))
printfn "-- the rules speak"
for (kind, run, what), group in tried |> List.groupBy (fun (row, a, _) -> row.Kind, row.Story.Split(' ')[0], (if a.IsSome then "LATER" else "BESIDE")) do
    printfn "%s | %s | %s: %d %A" what kind run group.Length (group |> List.map (fun (row, _, _) -> $"{row.Story.Substring(row.Story.IndexOf ' ' + 1)} p{row.Page.Number}") |> List.truncate 6)

/// Repeats still standing after this build judges them, spoken to by neither.
for what, who, sum, row in found do
    let denials, accepted = judged row
    let made = accepted |> List.exists (fun (op, _) -> match op with PromiseReward(from, gold, None, _) -> from = who && gold = sum | _ -> false)
    let stands = same sum (coinsOf accepted) && (what = "after" || made)
    if stands && (later row denials accepted).IsNone && (beside row accepted).IsNone then
        printfn "missed: %s | %s p%d | paid here %A | ops %A" what row.Story row.Page.Number (row.Before.PaidHere |> Map.toList) (accepted |> List.map (fst >> Denials.opName))

// play-02, page by page, as this build judges the same answers.
for row in rows |> List.filter (fun row -> row.Story.Contains "334-play play-02/" && row.Page.Number >= 5 && row.Page.Number <= 7) do
    let _, accepted = judged row
    printfn "play-02 p%d: accepted %A" row.Page.Number (accepted |> List.map (fst >> Json.serialize) |> List.map (fun text -> text.Substring(0, min 90 text.Length)))
