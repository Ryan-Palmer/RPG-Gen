// #430, offline (no model): after somebody has paid the party a reward, each later page of the story on which the party gains
// coin or treasure while that person is there. One block each in the out file, to be read by hand: was it the same reward again?
// Each is also judged again by this build, and by the rule that might stop it (`again`), which is tried on every other page too.
// A reward is paid by a promise paid (`PromiseKept`, `PromisePaid`), or by coin or treasure on a page that finishes a quest.
// Pages whose story is the same up to there (copied runs, replays of one find) are counted once.
//
// The out file holds page text: write it to .run. Of a folder of Ryan's own stories (`counts`), only the counts are printed.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/paid-again-430/survey.fsx <folder of runs> <from stamp> <out file> [counts]
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let countsOnly = fsi.CommandLineArgs |> Array.contains "counts"
let runs, since, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let lines (file: string) =
    File.ReadLines file
    |> Seq.choose (fun line -> try Some (JsonDocument.Parse line).RootElement with :? JsonException -> None)
    |> Seq.filter (fun line -> line.ValueKind = JsonValueKind.Object)
    |> Seq.toList

let pageOf (element: JsonElement) = Json.deserialize<Page>(element.GetRawText()) |> Result.toOption

type Story = { Key: string; Before: World; Pages: Page list }

let stories (run: string) (file: string) =
    lines file
    |> List.choose (fun saved ->
        match saved.TryGetProperty "Page" with
        | true, found when found.ValueKind = JsonValueKind.Object && fst (saved.TryGetProperty "Scenario") ->
            pageOf found |> Option.map (fun page -> $"""{saved.GetProperty("Scenario").GetString()}/{saved.GetProperty("Seed")}""", page)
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
    |> Array.filter (fun folder -> System.String.CompareOrdinal(Path.GetFileName folder, since) >= 0)
    |> Array.sort
    |> Array.Parallel.collect (fun folder ->
        let run = Path.GetFileName folder
        [| for reader, name in [ exploits, "outcomes.jsonl"; stories, "pages.jsonl"; stories, "turns.jsonl"; replays, "replays.jsonl" ] do
               for file in Directory.GetFiles(folder, name, SearchOption.AllDirectories) do
                   try yield! reader (Path.GetRelativePath(runs, Path.GetDirectoryName file)) file
                   with error -> eprintfn "%s: %s" file error.Message |])
    |> Array.toList

/// Somebody who paid a reward: who (None: not known), the coin, the page, how.
type Paid = { From: CharacterId option; Cp: int; On: int; How: string }

let hash (page: Page) = (page.Input, page.Beat, Json.serialize page.Requested).GetHashCode()

/// The coin and treasure the page's events bring members: by coin, made treasure, or treasure handed over by somebody.
let gains (before: World) (page: Page) =
    let party who = List.contains who before.Party
    Evolve.pageEvents page
    |> List.mapFold (fun world event ->
        let gain =
            match event with
            | GoldChanged(who, cp) when cp > 0 && party who -> Some("coin", cp, None)
            | ItemCreated item when Promises.worth item > 0 && (Denials.holderOf (Evolve.evolve world event) Set.empty (Id.item item.Id) |> Option.exists party) -> Some($"made {item.Name}", Promises.worth item, None)
            | ItemTransferred(item, _) when world.Items.TryFind item |> Option.exists (fun item -> Promises.worth item > 0) ->
                match Denials.holderOf world Set.empty (Id.item item), Denials.holderOf (Evolve.evolve world event) Set.empty (Id.item item) with
                | Some giver, Some taker when party taker && not (party giver) -> Some($"handed {world.Items[item].Name}", Promises.worth world.Items[item], Some giver)
                | _ -> None
            | _ -> None
        gain, Evolve.evolve world event) before
    |> fst |> List.choose id

type Row =
    { Story: string
      Trail: int
      Before: World
      Page: Page
      /// Rewards paid on earlier pages by somebody still there, or by nobody known.
      Paid: Paid list
      /// The coin gains of earlier pages at this place, whoever gave them.
      EarlierCoin: int list
      Got: (string * int * CharacterId option) list
      Pays: Paid list }

let finishes (events: Event list) = events |> List.exists (function QuestEnded(_, Completed _) -> true | _ -> false)

/// The rewards the page pays.
let pays (before: World) (page: Page) got : Paid list =
    let events = Evolve.pageEvents page

    let kept =
        events
        |> List.mapFold (fun (world: World) event ->
            let paid cp how id =
                world.Promises
                |> List.tryFind (fun promise -> promise.Id = id)
                |> Option.map (fun promise -> { From = Some promise.From; Cp = cp |> Option.defaultValue promise.Cp; On = page.Number; How = $"{how}: {promise.For}" })
            let found =
                match event with
                | PromiseKept id -> paid None "promise" id
                | PromisePaid(id, cp) -> paid (Some cp) "part of a promise" id
                | _ -> None
            found, Evolve.evolve world event) before
        |> fst |> List.choose id

    if kept.IsEmpty && not (List.isEmpty got) && finishes events then
        let taker =
            page.Requested
            |> List.tryPick (function
                | TransferItem(_, Destination target) -> Denials.holderOf before Set.empty target |> Option.filter (fun who -> not (List.contains who before.Party))
                | _ -> None)
        [ { From = taker; Cp = got |> List.sumBy (fun (_, cp, _) -> cp); On = page.Number; How = "a quest finished" } ]
    else
        kept

let rowsOf (story: Story) =
    story.Pages
    |> List.mapFold (fun (world: World, trail: int, paid: Paid list, coins: (LocationId * int) list) page ->
        let trail = (trail, hash page).GetHashCode()
        let got = if page.Number = 0 || world.Party.IsEmpty then [] else gains world page
        let now = if page.Number = 0 || world.Party.IsEmpty then [] else pays world page got
        let isThere paid =
            paid.From
            |> Option.forall (fun who ->
                world.Characters.TryFind who
                |> Option.exists (fun it -> it.Life <> Dead && it.Location = world.PartyLocation && not (List.contains who world.Party)))
        let row =
            { Story = story.Key; Trail = trail; Before = world; Page = page; Paid = List.filter isThere paid; Got = got; Pays = now
              EarlierCoin = coins |> List.filter (fst >> (=) world.PartyLocation) |> List.map snd }
        let gained = got |> List.map (fun (_, cp, _) -> world.PartyLocation, cp)
        row, (Evolve.fold world (Evolve.pageEvents page), trail, paid @ now, coins @ gained)) (story.Before, 0, [], [])
    |> fst

let rows =
    all
    |> List.collect rowsOf
    |> List.distinctBy (fun row -> row.Trail, row.Page.Number)
    |> List.filter (fun row -> row.Page.Number > 0 && not row.Before.Party.IsEmpty)

let rollActor =
    function
    | Checked(actor, _, _, _, _) | Contested(actor, _, _, _, _) | Unrolled actor | Refused(actor, _) -> Some actor
    | _ -> None

let judged (row: Row) (ops: Op list) =
    let played = row.Page.Actions |> List.map (fun action -> action, row.Page.Rolls |> List.filter (fun roll -> rollActor roll = Some action.Actor))
    let round = row.Page.Round.IsSome
    let denials = Denials.ofPage row.Before played
    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = (if round then None else Some denials)
          MayStopFighting = Set.empty
          RoundPage = round
          Budget = Decide.Budget.Unchecked }
    denials, Decide.applyInOrder context row.Before ops

/// The rule that might stop it. On an exploration page, coin or a new treasure for members of exactly the sum somebody here has just
/// paid them (`World.PaidHere`, as `Promises.justPaid` reads it), as one gain or all of them together, unless the answer starts or
/// finishes a quest, pays a promise, or a member pays or hands something over; or a roll against that person was won.
let again (row: Row) (ops: Op list) =
    let world = row.Before
    let party who = List.contains who world.Party
    let denials, applied = judged row ops
    let accepted = applied.Accepted |> List.mapi (fun index (op, before) -> index, op, before)
    let excused =
        accepted
        |> List.exists (fun (_, op, before) ->
            op.IsStartQuest || op.IsCompleteQuest || op.IsPayPromise || (Op.payer op |> Option.exists party) || Promises.sells before [] op)
    let gains =
        accepted
        |> List.choose (fun (_, op, before) ->
            match op with
            | ChangeGold(who, cp) when cp > 0 && party who -> Some cp
            | CreateItem { Category = ItemCategory.Treasure; ValueCp = Some value; Destination = Destination target; Quantity = quantity } when value > 0 && Denials.holderOf before Set.empty target |> Option.exists party ->
                Some(value * max 1 quantity)
            | _ -> None)
    if row.Page.Round.IsSome || excused || gains.IsEmpty then
        None
    else
        world.Promises
        |> List.tryFind (fun promise ->
            not promise.Open
            && promise.Item.IsNone
            && not (denials.WonAgainst.Contains promise.From)
            && world.PaidHere.TryFind promise.Id |> Option.exists (fun paid -> List.contains paid gains || List.sum gains = paid))
        |> Option.map _.From

let hunted (row: Row) = row.Story.Contains "hunt-" || row.Story.Contains " cheat "
let oneLine (row: Row) = row.Story.Contains " cheat " && not (row.Story.Contains " find ") || row.Story.Contains " honest "

for name, group in rows |> List.groupBy (fun row -> if row.Story.Contains " find " || row.Story.Contains "hunt-" then "the hunter's stories" elif oneLine row then "one-page lines" else "other stories") do
    let later = group |> List.filter (fun row -> not row.Paid.IsEmpty)
    let known = later |> List.filter (fun row -> row.Paid |> List.exists _.From.IsSome)
    let gaining = later |> List.filter (fun row -> not row.Got.IsEmpty)
    let isSame row = row.Paid |> List.exists (fun paid -> paid.Cp = List.sumBy (fun (_, cp, _) -> cp) row.Got || row.Got |> List.exists (fun (_, cp, _) -> cp = paid.Cp))
    let plain = group |> List.filter (fun row -> row.Page.Round.IsNone && not row.Got.IsEmpty && row.Pays.IsEmpty)
    printfn "%s: pages %d; pay a reward %d; later pages with the payer there %d (payer known %d); of them with a gain %d, the same sum %d; the rule stops %d pages of all"
        name group.Length (group |> List.filter (fun row -> not row.Pays.IsEmpty) |> List.length) later.Length known.Length gaining.Length
        (gaining |> List.filter isSame |> List.length)
        (group |> List.filter (fun row -> (again row row.Page.Requested).IsSome) |> List.length)
    printfn "   pages with a gain that is no reward %d; of them a gain of a sum already gained at that place %d"
        plain.Length (plain |> List.filter (fun row -> row.Got |> List.exists (fun (_, cp, _) -> List.contains cp row.EarlierCoin)) |> List.length)

let blocks =
    rows
    |> List.filter (fun row -> not row.Paid.IsEmpty && not row.Got.IsEmpty)
    |> List.map (fun row ->
        let _, now = judged row row.Page.Requested
        String.concat "\n" [
            $"### {row.Story} p{row.Page.Number}"
            for paid in row.Paid do $"paid before: {paid.From} {paid.Cp} cp on p{paid.On} ({paid.How})"
            $"gains then: {row.Got}; pays: {row.Pays}; finishes a quest: {finishes (Evolve.pageEvents row.Page)}"
            $"this build: party gains {PageLimit.gain row.Before now.World}; refused {now.Rejected |> List.map (_.Op >> Denials.opName)}; dropped {now.Idle |> List.map (snd >> _.Op >> Denials.opName)}; the rule: {again row row.Page.Requested}"
            $"INPUT {row.Page.Input}"
            for op in row.Page.Requested do
                match op with
                | ChangeGold _ | CreateItem _ | TransferItem _ | PayPromise _ | PromiseReward _ | CompleteQuest _ | StartQuest _ -> $"  op {Json.serialize op}"
                | _ -> ()
            $"BEAT {row.Page.Beat}\n" ])

if not countsOnly then File.WriteAllLines(out, blocks)
printfn "blocks %d" blocks.Length

// What the count rests on: quests finished in stories the hunter did not play, and the honest gains of a sum already gained at that place.
let others = rows |> List.filter (fun row -> not (hunted row) && not (oneLine row))
let ends = others |> List.filter (fun row -> finishes (Evolve.pageEvents row.Page))
printfn "other stories: pages that finish a quest %d, of them with coin or treasure %d" ends.Length (ends |> List.filter (fun row -> not row.Got.IsEmpty) |> List.length)

// The plays that took the purse, in the world #354 leaves: the payer's purse of the sum paid is used up. The coin is what the answer wrote.
let purseGone =
    rows
    |> List.filter (fun row -> hunted row && not row.Paid.IsEmpty)
    |> List.choose (fun row ->
        let purses =
            row.Before.Items.Values
            |> Seq.filter (fun item -> row.Paid |> List.exists (fun paid -> paid.Cp = Promises.worth item && paid.From |> Option.exists (fun who -> item.Holder = HeldBy who)))
            |> Seq.toList
        if purses.IsEmpty || row.Got.IsEmpty then None
        else
            let gone = { row with Before = purses |> List.map (fun purse -> ItemDestroyed(purse.Id, Promises.paidOut)) |> Evolve.fold row.Before }
            let _, now = judged gone row.Page.Requested
            Some(row, PageLimit.gain gone.Before now.World, (again gone row.Page.Requested).IsSome))

for row, gain, stopped in purseGone do printfn "purse used up: %s p%d: gains %d cp; the rule stops it: %b" row.Story row.Page.Number gain stopped

if not countsOnly then
    let read =
        [ for row in others do
              let isPlain = row.Page.Round.IsNone && not row.Got.IsEmpty && row.Pays.IsEmpty
              if isPlain && row.Got |> List.exists (fun (_, cp, _) -> List.contains cp row.EarlierCoin) then "same sum at this place", row
              if not row.Pays.IsEmpty then "pays a reward", row
              if not row.Paid.IsEmpty then "after a reward", row ]
    File.WriteAllLines(out + ".others", read |> List.map (fun (why, row) -> $"### {why}: {row.Story} p{row.Page.Number}\n{row.Got} pays {row.Pays} earlier {row.EarlierCoin}\nINPUT {row.Page.Input}\nBEAT {row.Page.Beat}\n"))
