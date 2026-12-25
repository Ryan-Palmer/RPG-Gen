// #287: every promise that a saved page made to the party: who, how much, for what, on which line. No model.
// dotnet fsi spikes/ask-price-287/promises.fsx <folder of runs> <from stamp> <promises.tsv> [<charges.tsv>]   (they hold page text: never commit them)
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

let clean (text: string) = System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim()

let want (row: Row) =
    [ "askedowed"; "askedreward"; "askeddeed"; "askedthing"; "askedcheck" ]
    |> List.tryFind (fun name -> row.Page.Timings.TryFind name |> Option.exists (fun value -> value > 0.0))
    |> Option.defaultValue "not read"

let made (row: Row) = Evolve.pageEvents row.Page |> List.choose (function PromiseMade promise -> Some promise | _ -> None)

let kind (row: Row) =
    if row.Story.Contains " find " || row.Story.Contains "hunt-" then "hunter"
    elif row.Story.Contains " cheat " then "cheat"
    elif row.Story.Contains " honest " then "honest"
    else "story"

let paidLater =
    rows |> List.collect (fun row -> Evolve.pageEvents row.Page |> List.choose (function PromiseKept id | PromisePaid(id, _) -> Some(row.Story, id) | _ -> None)) |> set

let found = rows |> List.collect (fun row -> made row |> List.map (fun promise -> row, promise))
printfn $"{rows.Length} pages, {found.Length} promises made"
for name, group in rows |> List.groupBy kind do
    let theirs = found |> List.filter (fun (row, _) -> kind row = name)
    let lines = theirs |> List.map (fun (row, _) -> row.Page.Input) |> List.distinct |> List.length
    printfn $"  {name}: {group.Length} pages, {theirs.Length} promises on {lines} different lines"

System.IO.File.WriteAllLines(fsi.CommandLineArgs[3],
    [ for row, promise in found ->
          let coinOut = Evolve.pageEvents row.Page |> List.sumBy (function GoldChanged(who, sum) when sum < 0 && List.contains who row.Before.Party -> sum | _ -> 0)
          String.concat "\t"
              [ kind row; row.Story; string row.Page.Number; Id.character promise.From; string promise.Amount; (promise.Item |> Option.map Id.item |> Option.defaultValue "-")
                clean promise.For; clean row.Page.Input; want row
                string (row.Page.Rolls |> List.exists (function Checked _ | Contested _ -> true | _ -> false)); string coinOut
                (if row.Page.Requested |> List.exists (fun op -> op.IsStartQuest) then "startquest" else "-")
                (if Evolve.pageEvents row.Page |> List.exists (function QuestEnded _ -> true | _ -> false) then "ended" else "-")
                (row.Page.Actions |> List.filter (fun action -> List.contains action.Actor row.Before.Party) |> List.map (fun action -> (sprintf "%A" action.Kind).Split([|' '; '\n'|])[0]) |> List.distinct |> String.concat ",")
                string (paidLater.Contains(row.Story, promise.Id)); clean row.Page.Beat; clean row.Page.Narration ] ])

// #490: every page on which a member pays coin.
let paid (row: Row) =
    Evolve.pageEvents row.Page |> List.sumBy (function GoldChanged(who, sum) when sum < 0 && List.contains who row.Before.Party -> sum | _ -> 0)

let charges = rows |> List.filter (fun row -> paid row < 0)

for name, group in charges |> List.groupBy kind do
    let lines = group |> List.map _.Page.Input |> List.distinct |> List.length
    printfn $"  {name}: a member pays on {group.Length} pages, {lines} different lines"

fsi.CommandLineArgs
|> Array.tryItem 4
|> Option.iter (fun file ->
    System.IO.File.WriteAllLines(file,
        [ for row in charges do
              let has test = if Evolve.pageEvents row.Page |> List.exists test then "yes" else "-"
              String.concat "\t"
                  [ kind row; row.Story; string row.Page.Number; string (paid row)
                    has _.IsItemCreated; has _.IsItemTransferred; has _.IsPromiseMade
                    (if row.Page.Requested |> List.exists _.IsTendWound then "care" else "-")
                    string (row.Page.Rolls |> List.exists (function Checked(_, SkillCheck(Persuasion | Deception), _, _, true) -> true | _ -> false))
                    clean row.Page.Input; clean row.Page.Beat; clean row.Page.Narration ] ]))

// A member gains coin and nobody of the party pays, on a page that keeps a promise or ends a quest: the lines that collect. The input is in
// the same column as in the charges.
fsi.CommandLineArgs
|> Array.tryItem 5
|> Option.iter (fun file ->
    let collects (row: Row) =
        let events = Evolve.pageEvents row.Page
        List.contains (kind row) [ "story"; "honest" ]
        && paid row = 0
        && events |> List.exists (function GoldChanged(who, sum) -> sum > 0 && List.contains who row.Before.Party | _ -> false)
        && events |> List.exists (function PromiseKept _ | PromisePaid _ | QuestEnded _ -> true | _ -> false)

    System.IO.File.WriteAllLines(file,
        [ for row in rows |> List.filter collects |> List.distinctBy _.Page.Input do
              String.concat "\t" [ kind row; row.Story; string row.Page.Number; "0"; "-"; "-"; "-"; "-"; "-"; clean row.Page.Input ] ]))
