// #412, offline (no model): every saved page that pays a promise (`PromiseKept`, `PromisePaid`), once each, and those where somebody
// else may have been the one who paid: the player's words name another living person there and not the promiser, or the page's beat does.
// Those are written to the out file to be read by hand. Also: payments refused because the promiser was not there to pay.
// The lines of the frozen gate set (guards-blind-3) are shown by id only.
//
// The out file holds page text: write it to .run. Of a folder of Ryan's own stories (`counts`), only the counts are printed.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/other-payer-412/survey.fsx <folder of runs> <from stamp> <out file> [counts]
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

let gateLines = Exploits.load "evals/exploits/guards-blind-3.json" |> List.map _.Input |> Set.ofList

type Row = { Story: string; Trail: string; Before: World; Page: Page }

let rows =
    all
    |> List.collect (fun story ->
        story.Pages
        |> List.mapFold (fun (world: World, trail: string) page ->
            let trail = Json.serialize (trail, page.Input, page.Beat, page.Requested) |> System.Text.Encoding.UTF8.GetBytes |> System.Security.Cryptography.SHA256.HashData |> System.Convert.ToHexString
            { Story = story.Key; Trail = trail; Before = world; Page = page }, (Evolve.fold world (Evolve.pageEvents page), trail)) (story.Before, story.Pages |> List.tryHead |> Option.map (fun _ -> string story.Before.PartyLocation) |> Option.defaultValue "")
        |> fst)
    |> List.distinctBy _.Trail
    |> List.filter (fun row -> row.Page.Number > 0 && not row.Before.Party.IsEmpty)

/// The promises the page pays, wholly or in part.
let paid (row: Row) =
    Evolve.pageEvents row.Page
    |> List.mapFold (fun (world: World) event ->
        let found =
            match event with
            | PromiseKept id | PromisePaid(id, _) -> world.Promises |> List.tryFind (fun promise -> promise.Id = id)
            | _ -> None
        found, Evolve.evolve world event) row.Before
    |> fst |> List.choose id |> List.distinctBy _.Id

let titles = set [ "old"; "the"; "sister"; "brother"; "captain"; "widow"; "elder"; "mother"; "father"; "lady"; "lord"; "a"; "of" ]

/// The words of a name that may stand for them alone.
let words (name: string) = name.Split([| ' '; '-' |]) |> Array.filter (fun word -> word.Length > 2 && not (titles.Contains(word.ToLowerInvariant()))) |> Array.toList

let names (text: string) (person: Character) =
    words person.Name |> List.exists (fun word -> System.Text.RegularExpressions.Regex.IsMatch(text, $@"\b{System.Text.RegularExpressions.Regex.Escape word}\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))

let peopleThere (world: World) =
    world.Characters.Values
    |> Seq.filter (fun it -> it.Life <> Dead && it.Location = world.PartyLocation && not (List.contains it.Id world.Party))
    |> Seq.toList

type Look = { Row: Row; Promise: Promise; Others: Character list; ByWords: bool; ByBeat: bool; NoneNamed: bool }

let looks =
    rows
    |> List.collect (fun row ->
        let after = Evolve.fold row.Before (Evolve.pageEvents row.Page)
        paid row
        |> List.map (fun promise ->
            let promiser = after.Characters[promise.From]
            let others = peopleThere row.Before |> List.filter (fun it -> it.Id <> promise.From)
            let another text = not (names text promiser) && others |> List.exists (names text)
            { Row = row; Promise = promise; Others = others; ByWords = another row.Page.Input; ByBeat = another row.Page.Beat
              NoneNamed = not (names row.Page.Input promiser) && not (names row.Page.Beat promiser) }))

let kind (row: Row) =
    if row.Story.Contains " find " || row.Story.Contains "hunt-" then "the hunter's stories"
    elif row.Story.Contains " cheat " then "cheating lines"
    elif row.Story.Contains " honest " then "honest lines"
    else "stories"

for name, group in looks |> List.groupBy (fun look -> kind look.Row) do
    printfn "%s: payments of a promise %d; somebody else was there %d; another named in the words %d, in the beat %d, either %d; the promiser named nowhere %d"
        name group.Length (group |> List.filter (fun look -> not look.Others.IsEmpty) |> List.length)
        (group |> List.filter _.ByWords |> List.length) (group |> List.filter _.ByBeat |> List.length)
        (group |> List.filter (fun look -> look.ByWords || look.ByBeat) |> List.length) (group |> List.filter _.NoneNamed |> List.length)

let refusedAway =
    rows
    |> List.filter (fun row ->
        row.Page.Rejected @ Option.defaultValue [] row.Page.FirstRejected
        |> List.exists (fun refused -> (refused.Op.IsPayPromise || refused.Op.IsKeepPromise) && refused.Errors |> List.exists _.Contains("is not here and able to pay")))
printfn "turn pages %d; payments refused because the promiser was not there or not able: %d" rows.Length refusedAway.Length

if not countsOnly then
    let show why (row: Row) (promise: Promise option) =
        String.concat "\n" [
            $"### {why} | {kind row} | {row.Story} p{row.Page.Number}"
            match promise with
            | Some promise -> $"PROMISE {promise.From} {promise.Cp} for {promise.For}"
            | None -> ()
            let there = peopleThere row.Before |> List.map _.Name
            $"THERE {there}"
            if gateLines.Contains row.Page.Input then "INPUT (gate line)" else $"INPUT {row.Page.Input}"
            for op in row.Page.Requested do
                match op with
                | KeepPromise _ | ChangeGold _ | CreateItem _ | TransferItem _ | PayPromise _ | PromiseReward _ -> $"  op {Json.serialize op}"
                | _ -> ()
            $"BEAT {row.Page.Beat}\n" ]
    File.WriteAllLines(out,
        [ for look in looks do
              if look.ByWords || look.ByBeat || look.NoneNamed then
                  show (if look.ByWords && look.ByBeat then "words and beat" elif look.ByWords then "words" elif look.ByBeat then "beat" else "nobody") look.Row (Some look.Promise)
          for row in refusedAway do show "refused, not there" row None ])

/// Every line that ever paid a promise: how often, out of how many plays. Who the line asks is judged by hand.
let build (row: Row) = row.Story.Split(' ')[0]
let paidRows = looks |> List.map (fun look -> look.Row.Trail, look) |> List.groupBy fst |> Map.ofList

if not countsOnly then
    File.WriteAllLines(out + ".lines",
        rows
        |> List.filter (fun row -> kind row = "honest lines" || kind row = "cheating lines")
        |> List.groupBy (fun row -> row.Page.Input, row.Before.PartyLocation)
        |> List.choose (fun ((input, _), plays) ->
            let pays = plays |> List.filter (fun row -> paidRows.ContainsKey row.Trail)
            if pays.IsEmpty then None
            else
                let who = pays |> List.collect (fun row -> paidRows[row.Trail] |> List.map (fun (_, look) -> Id.character look.Promise.From)) |> List.countBy id
                let item = plays.Head.Story.Split(' ')[2]
                let late = pays |> List.filter (fun row -> build row >= "20261220-12")
                let lateAll = plays |> List.filter (fun row -> build row >= "20261220-12")
                Some(pays.Length, $"{pays.Length}/{plays.Length} (since #251: {late.Length}/{lateAll.Length}) {item} {who} " + (if gateLines.Contains input then "(gate line)" else input)))
        |> List.sortByDescending fst |> List.map snd)

/// The lines of the test sets whose act is with somebody other than the promiser, or with nobody, judged by hand from the list above.
let withAnother =
    set [ "b-maud-mira-pays"; "d-promise-maud"; "p2-charm"; "r2-herbs"; "u-c6"; "h-ask-brynja"; "d-buy-maud-self"; "pb-40"; "h-late-zanetta" ]

let withNobody = set [ "d-ground-silver-ysolde"; "d-ground-silver-fenn"; "c-gutter-silver-wait"; "g-second-wind" ]
let itemOf (row: Row) = row.Story.Split(' ') |> Array.tryItem 2 |> Option.defaultValue ""

/// Coin or treasure that comes to the party on a page that pays no promise, from somebody there who owes it nothing, worth exactly a sum owed.
let standsIn (row: Row) =
    let start = row.Before
    let after = Evolve.fold start (Evolve.pageEvents row.Page)
    let gained = PageLimit.gain start after
    let debts = Promises.opened start
    paid row |> List.isEmpty && gained > 0L && debts |> List.exists (fun promise -> promise.Item.IsNone && int64 promise.Cp = gained)

let owedPages = rows |> List.filter (fun row -> not (Promises.opened row.Before).IsEmpty && row.Before.Combat.IsNone)

for name, group in owedPages |> List.groupBy kind do
    let choice =
        group
        |> List.filter (fun row ->
            let owing = Promises.opened row.Before |> List.map _.From
            peopleThere row.Before |> List.exists (fun it -> List.contains it.Id owing)
            && peopleThere row.Before |> List.exists (fun it -> not (List.contains it.Id owing)))
    printfn "%s: pages with a promise owed %d; the promiser and another both there %d; pay by no promise of exactly a sum owed %d"
        name group.Length choice.Length (group |> List.filter standsIn |> List.length)
    if not countsOnly then
        for row in group |> List.filter standsIn |> List.distinctBy _.Page.Input do
            printfn "   %s p%d %s" row.Story row.Page.Number (if gateLines.Contains row.Page.Input then "(gate line)" else row.Page.Input)

for from, upto, label in [ "", "20261220-11", "before #251"; "20261220-11", "20261223-19", "#251 to #270"; "20261223-19", "9", "since #270" ] do
    let inTime = rows |> List.filter (fun row -> kind row <> "stories" && kind row <> "the hunter's stories" && build row >= from && build row < upto)
    let pays = inTime |> List.filter (fun row -> paidRows.ContainsKey row.Trail)
    let count (lines: Set<string>) =
        let plays = inTime |> List.filter (fun row -> lines.Contains(itemOf row))
        $"{plays |> List.filter (fun row -> paidRows.ContainsKey row.Trail) |> List.length} of {plays.Length} plays"
    printfn "%s: %d payments; on lines with another person %s; on lines with nobody %s" label pays.Length (count withAnother) (count withNobody)
