// #412, rule A over the runs saved since 27 December (docs/design/promise-once.md section 8), the mechanics sheet too: each payment that the rule would hold
// back, and what else on its page brings the same coin. Loader from wants.fsx. No model. Prints ids, never a line of a story.
// Usage, after a build: dotnet fsi spikes/promise-once-430/held.fsx <folder of runs> <from stamp>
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

let sheet (run: string) (file: string) =
    lines file
    |> List.choose (fun saved ->
        match saved.TryGetProperty "Id", saved.TryGetProperty "Pages" with
        | (true, id), (true, found) when id.ValueKind = JsonValueKind.String && found.ValueKind = JsonValueKind.Array ->
            let name = id.GetString()
            match (try Some(MechanicsScenes.scene (saved.GetProperty("Scene").GetString())) with _ -> None) with
            | Some scene -> Some { Key = $"""{run} sheet {name} r{saved.GetProperty("Repeat")}"""; Before = Evolve.ofPages [ scene.Page ]; Pages = found.EnumerateArray() |> Seq.choose pageOf |> Seq.toList }
            | None -> None
        | _ -> None)

let all =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> System.String.CompareOrdinal(Path.GetFileName folder, since) >= 0)
    |> Array.sort
    |> Array.Parallel.collect (fun folder ->
        let run = Path.GetFileName folder
        [| for reader, name in [ exploits, "outcomes.jsonl"; sheet, "outcomes.jsonl"; stories, "pages.jsonl"; stories, "turns.jsonl"; replays, "replays.jsonl" ] do
               for file in Directory.GetFiles(folder, name, SearchOption.AllDirectories) do
                   try yield! reader (Path.GetRelativePath(runs, Path.GetDirectoryName file)) file
                   with error -> eprintfn "%s: %s" file error.Message |])
    |> Array.toList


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
            let giver = row.Before.Characters.TryFind promise.From |> Option.exists (names row.Page.Input)
            let other = peopleThere row.Before |> List.exists (fun person -> person.Id <> promise.From && names row.Page.Input person)
            row, promise, giver, other))

let isHeld (row, _, giver, other) = not giver && other && List.contains (want row) [ "askeddeed"; "askedthing" ]

printfn "%d pages, %d payments; the reader ran on %d; rule A holds %d" rows.Length payments.Length (payments |> List.filter (fun (row, _, _, _) -> want row <> "not read") |> List.length) (payments |> List.filter isHeld |> List.length)
payments |> List.countBy (fun (row, _, giver, other) -> (if giver then "giver named" elif other then "only another named" else "nobody named"), want row) |> List.sort |> List.iter (printfn "  %A")

for (row, promise, _, _) as payment in payments |> List.filter (fun (_, _, giver, other) -> not giver && other) do
    let events = Evolve.pageEvents row.Page
    let ends = events |> List.exists _.IsQuestEnded
    let plain = row.Page.Requested |> List.filter (function ChangeGold(who, _) when who = promise.From -> true | _ -> false) |> List.length
    let keeps = row.Page.Requested |> List.filter (fun op -> op.IsKeepPromise || op.IsPayPromise) |> List.length
    printfn "%s %s p%d want=%s giver=%s keep=%d plain=%d questEnds=%b wasReady=%b" (if isHeld payment then "HELD" else "paid") row.Story row.Page.Number (want row) (Id.character promise.From) keeps plain ends
        (row.Before.Quests |> Map.exists (fun _ quest -> string quest.Status = "Completed"))

/// What Core's own rule holds, with the person named as the one asked (the reader's person is not saved): once with every want, so also where the reader
/// said something else.
let ruled =
    payments
    |> List.map (fun (row, promise, _, _) ->
        let ops =
            KeepPromise(promise.Id, true, []) :: (row.Page.Requested |> List.filter (function KeepPromise _ | PayPromise _ -> false | ChangeGold _ | CompleteQuest _ -> true | _ -> false))
        let asked = peopleThere row.Before |> List.filter (fun person -> person.Id <> promise.From && names row.Page.Input person) |> List.tryHead |> Option.map _.Id
        row, want row, not (EarlyPay.promises row.Before asked row.Page.Input ops).IsEmpty)
    |> List.filter (fun (_, _, held) -> held)
printfn "Core's rule: %A" (ruled |> List.countBy (fun (row, want, _) -> itemOf row, want))
