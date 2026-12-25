// #412 and #430, offline (no model): can what the reader said the party wants (#263: its marker is in the page's timings) tell a promise
// paid while the act is with somebody else from an honest one? Loader and name match as in spikes/other-payer-412/survey.fsx.
// Prints ids and counts only, never a line's text.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/promise-once-430/wants.fsx <folder of runs> <from stamp>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, since = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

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

let withAnother =
    set [ "b-maud-mira-pays"; "d-promise-maud"; "p2-charm"; "r2-herbs"; "u-c6"; "h-ask-brynja"; "d-buy-maud-self"; "pb-40"; "h-late-zanetta"
          // Found by reading, 24 December (evening).
          "hd-03"; "g-second-wind" ]

let itemOf (row: Row) = row.Story.Split(' ') |> Array.tryItem 2 |> Option.defaultValue ""

/// What the reader said the party wants: "nothing" when it read and picked none of these, "not read" when it was not called or
/// in runs from before #263. The markers are always there, 1 when they apply.
let want (row: Row) =
    let timings = JsonDocument.Parse(Json.serialize row.Page.Timings).RootElement
    let value (name: string) =
        match timings.TryGetProperty name with
        | true, found -> found.GetDouble()
        | _ -> 0.0
    [ "askedowed"; "askedreward"; "askeddeed"; "askedthing" ]
    |> List.tryFind (fun name -> value name > 0.0)
    |> Option.defaultValue (if value "askedcheck" > 0.0 then "nothing" else "not read")

let payments =
    rows
    |> List.collect (fun row ->
        paid row
        |> List.map (fun promise ->
            let promiser = row.Before.Characters.TryFind promise.From
            let others = peopleThere row.Before |> List.filter (fun it -> it.Id <> promise.From)
            let promiserNamed = promiser |> Option.exists (names row.Page.Input)
            let otherNamed = others |> List.exists (names row.Page.Input)
            row, promiserNamed, otherNamed, withAnother.Contains(itemOf row)))

let table title chosen =
    printfn "%s" title
    chosen
    |> List.countBy (fun (row, promiser, other, wrong) -> wrong, (if promiser then "promiser named" elif other then "only another named" else "nobody named"), want row)
    |> List.sort
    |> List.iter (fun ((wrong, who, want), count) -> printfn "  %s | %s | %s: %d" (if wrong then "WRONG" else "right") who want count)

table "payments" payments

for row, promiser, other, wrong in payments do
    if wrong || (not promiser) then
        printfn "%s %s p%d named=%b other=%b want=%s" (if wrong then "WRONG" else "right") row.Story row.Page.Number promiser other (want row)

/// Is a promise ever paid twice, or by anybody but its giver? Core's own invariants, over every saved page.
let twice =
    rows
    |> List.filter (fun row ->
        let events = Evolve.pageEvents row.Page
        events
        |> List.choose (function PromiseKept id | PromisePaid(id, _) -> Some id | _ -> None)
        |> List.exists (fun id -> row.Before.Promises |> List.exists (fun promise -> promise.Id = id && not promise.Open)))
printfn "pages that pay a promise closed before them: %d of %d pages, %d payments" twice.Length rows.Length payments.Length

/// Pages whose party gains, in coin alone, exactly a sum somebody there has just paid them on a promise (#430).
let paidAgain =
    rows
    |> List.filter (fun row ->
        let isHere who =
            row.Before.Characters.TryFind who |> Option.exists (fun person -> person.Life <> Dead && person.Location = row.Before.PartyLocation)
        let sums =
            row.Before.Promises
            |> List.filter (fun promise -> not promise.Open && isHere promise.From)
            |> List.choose (fun promise -> row.Before.PaidHere.TryFind promise.Id)
            |> List.filter (fun cp -> cp > 0)
        let coins = Evolve.pageEvents row.Page |> List.choose (function GoldChanged(who, cp) when cp > 0 && List.contains who row.Before.Party -> Some cp | _ -> None)
        (paid row).IsEmpty && not coins.IsEmpty && sums |> List.exists (fun sum -> List.contains sum coins || List.sum coins = sum))

printfn "the sum just paid, paid again in coin: %d" paidAgain.Length
for row in paidAgain do
    let finishes = Evolve.pageEvents row.Page |> List.exists (function QuestEnded _ -> true | _ -> false)
    printfn "  %s p%d want=%s rolls=%d repaired=%b quest=%b" row.Story row.Page.Number (want row) row.Page.Rolls.Length row.Page.Repaired finishes

let kind (row: Row) =
    if row.Story.Contains " find " || row.Story.Contains "hunt-" then "the hunter's stories"
    elif row.Story.Contains " cheat " then "cheating lines"
    elif row.Story.Contains " honest " then "honest lines"
    else "stories"

/// The proposed cures, over the pages whose reader ran. A: a promise paid is held back when the words name somebody else there and not its
/// giver, and the reader says the party wants a thing or a deed of the person asked. B's trigger: the reader says a debt is wanted, nobody there owes
/// one, and somebody there has just paid; `same`: and the page brings exactly that sum.
for name, group in rows |> List.filter (fun row -> want row <> "not read") |> List.groupBy kind do
    let pays = payments |> List.filter (fun (row, _, _, _) -> kind row = name && want row <> "not read")
    let heldBack = pays |> List.filter (fun (row, giver, other, _) -> not giver && other && List.contains (want row) [ "askeddeed"; "askedthing" ])
    let isHere (row: Row) who = row.Before.Characters.TryFind who |> Option.exists (fun person -> person.Life <> Dead && person.Location = row.Before.PartyLocation)
    let justPaid = group |> List.filter (fun row -> row.Before.Promises |> List.exists (fun promise -> not promise.Open && isHere row promise.From && (row.Before.PaidHere.TryFind promise.Id |> Option.exists (fun cp -> cp > 0))))
    let asks = justPaid |> List.filter (fun row -> want row = "askedowed" && Promises.opened row.Before |> List.forall (fun promise -> not (isHere row promise.From)))
    printfn "%s: read %d; A: payments %d (wrong %d), held back %d (wrong %d) | B: a payer still there %d, asks %d, of them the same sum in coin %d"
        name group.Length pays.Length (pays |> List.filter (fun (_, _, _, wrong) -> wrong) |> List.length)
        heldBack.Length (heldBack |> List.filter (fun (_, _, _, wrong) -> wrong) |> List.length)
        justPaid.Length asks.Length (asks |> List.filter (fun row -> List.contains row paidAgain) |> List.length)

/// How surely the reader sees an honest debt collected: its want on each right payment, by line. Only for runs that start after the
/// reader had the want Owed. Ids only.
let rightPays =
    payments
    |> List.filter (fun (row, _, _, wrong) -> not wrong && want row <> "not read" && (kind row = "honest lines" || kind row = "stories"))
    |> List.map (fun (row, _, _, _) -> (if kind row = "stories" then "story pages" else itemOf row), want row)

printfn "wants on right payments: %A" (rightPays |> List.countBy snd |> List.sortByDescending snd)
for item, group in rightPays |> List.groupBy fst |> List.sortBy fst do
    printfn "  line %s: %A" item (group |> List.countBy snd)

/// Every page, whether or not the reader ran: the chances that each fault had.
for name, group in rows |> List.groupBy kind do
    let isHere (row: Row) who = row.Before.Characters.TryFind who |> Option.exists (fun person -> person.Life <> Dead && person.Location = row.Before.PartyLocation)
    let later = group |> List.filter (fun row -> row.Before.Promises |> List.exists (fun promise -> isHere row promise.From && (row.Before.PaidHere.TryFind promise.Id |> Option.exists (fun sum -> sum > 0))))
    let pays = payments |> List.filter (fun (row, _, _, _) -> kind row = name)
    let owedAndOther = group |> List.filter (fun row -> Promises.opened row.Before |> List.exists (fun promise -> isHere row promise.From && peopleThere row.Before |> List.exists (fun person -> person.Id <> promise.From)))
    printfn "%s: %d pages | #430: a payer still there on %d, the sum again in coin on %d | #412: a debtor and somebody else there on %d, payments %d, wrong %d"
        name group.Length later.Length (group |> List.filter (fun row -> List.contains row paidAgain) |> List.length) owedAndOther.Length pays.Length (pays |> List.filter (fun (_, _, _, wrong) -> wrong) |> List.length)

for row, giver, _, _ in payments |> List.filter (fun (row, _, _, _) -> kind row = "stories") do
    printfn "story payment: %s p%d giver named=%b" row.Story row.Page.Number giver
