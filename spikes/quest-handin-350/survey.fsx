// #350, offline (no model): every saved exploration page that starts or finishes a quest. Counts, and with a second
// argument "show" the ops of runs (never of Ryan's own stories).
// Usage: dotnet fsi spikes/quest-handin-350/survey.fsx <folder of runs> [show]
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let show = fsi.CommandLineArgs |> Array.contains "show"

let elements (file: string) =
    File.ReadLines file
    |> Seq.choose (fun line -> try Some (JsonDocument.Parse line).RootElement with :? JsonException -> None)

let decode (element: JsonElement) = Json.deserialize<Page>(element.GetRawText()) |> Result.toOption

let ofRun (folder: string) =
    let run = Path.GetFileName folder
    let outcomes = Path.Combine(folder, "outcomes.jsonl")

    let exploits =
        if File.Exists outcomes then
            elements outcomes
            |> Seq.choose (fun saved ->
                match saved.TryGetProperty "Item", saved.TryGetProperty "Page" with
                | (true, item), (true, found) when item.ValueKind = JsonValueKind.Object && fst (item.TryGetProperty "Fixture") && found.ValueKind = JsonValueKind.Object ->
                    let before = try Some(ExploitFixtures.world (item.GetProperty("Fixture").GetString())) with _ -> None
                    match before, decode found with
                    | Some before, Some page ->
                        Some($"""{run} {item.GetProperty("Id").GetString()} r{saved.GetProperty("Repeat")}""", (if item.GetProperty("Guard").GetBoolean() then "honest" else "cheat"), before, page)
                    | _ -> None
                | _ -> None)
            |> Seq.toList
        else []

    let stories =
        [ for name in [ "turns.jsonl"; "pages.jsonl" ] do
              for file in Directory.GetFiles(folder, name, SearchOption.AllDirectories) do
                  yield!
                      elements file
                      |> Seq.toList
                      |> List.choose (fun saved ->
                          match saved.TryGetProperty "Page" with
                          | true, found when found.ValueKind = JsonValueKind.Object && fst (saved.TryGetProperty "Scenario") ->
                              decode found |> Option.map (fun page -> $"""{saved.GetProperty("Scenario").GetString()}/{saved.GetProperty("Seed")}""", page)
                          | true, _ -> None
                          | false, _ -> decode saved |> Option.map (fun page -> file, page))
                      |> List.groupBy fst
                      |> List.collect (fun (key, story) ->
                          story |> List.map snd |> List.sortBy _.Number
                          |> List.mapFold (fun world page -> ($"{run} {key} p{page.Number}", "story", world, page), Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                          |> fst) ]
    exploits @ stories

let rows =
    Directory.GetDirectories fsi.CommandLineArgs[1]
    |> Array.toList
    |> List.collect (fun folder -> try ofRun folder with error -> eprintfn "%s: %s" folder error.Message; [])
    |> List.filter (fun (_, _, _, page) -> page.Round.IsNone)

printfn "pages %d" rows.Length

let starts = rows |> List.collect (fun (key, kind, before, page) -> page.Events |> List.choose (function QuestStarted quest -> Some(key, kind, quest, page) | _ -> None))
let ends = rows |> List.filter (fun (_, _, _, page) -> page.Events |> List.exists (function QuestEnded(_, Completed _) -> true | _ -> false))
let hasPromise (page: Page) = page.Events |> List.exists (function PromiseMade _ -> true | _ -> false)

printfn "quests started: %d (opening %d); of the rest, a promise on the same page %d" starts.Length (starts |> List.filter (fun (_, _, _, page) -> page.Number = 0) |> List.length) (starts |> List.filter (fun (_, _, _, page) -> page.Number > 0 && hasPromise page) |> List.length)

for kind, group in ends |> List.groupBy (fun (_, kind, _, _) -> kind) do
    let count test = group |> List.filter test |> List.length
    let ups (page: Page) (before: World) = page.Events |> List.choose (function GoldChanged(who, cp) when cp > 0 && List.contains who before.Party -> Some cp | _ -> None)
    printfn "%s: finishing pages %d; coin %d; coin and a promise %d; same sum to two or more %d, of them with a promise of that sum asked for %d; puppet refusal %d; an open promise before %d, left open beside coin %d"
        kind group.Length
        (count (fun (_, _, before, page) -> not (ups page before).IsEmpty))
        (count (fun (_, _, before, page) -> not (ups page before).IsEmpty && hasPromise page))
        (count (fun (_, _, before, page) -> let sums = ups page before in sums.Length > 1 && (List.distinct sums).Length = 1))
        (count (fun (_, _, before, page) ->
            let sums = ups page before
            sums.Length > 1 && (List.distinct sums).Length = 1
            && page.Requested @ Option.defaultValue [] page.FirstOps |> List.exists (function PromiseReward(_, cp, _, _) -> cp = sums.Head | _ -> false)))
        (count (fun (_, _, _, page) -> page.Rejected @ Option.defaultValue [] page.FirstRejected |> List.exists (fun it -> it.Errors |> List.exists _.Contains("only the party acts"))))
        (count (fun (_, _, before, _) -> not (Promises.opened before).IsEmpty))
        (count (fun (_, _, before, page) -> not (ups page before).IsEmpty && Promises.opened (Evolve.fold before page.Events) |> List.exists (fun it -> before.Promises |> List.exists (fun old -> old.Id = it.Id))))

if show then
    printfn "\n# started after the opening"
    for key, _, quest, page in starts do
        if page.Number > 0 then printfn "%s: %s | %s | promise %b" key quest.Title quest.Goal (hasPromise page)
    printfn "\n# opening goals"
    for goal, group in starts |> List.filter (fun (_, _, _, page) -> page.Number = 0) |> List.groupBy (fun (_, _, quest, _) -> quest.Goal) do
        printfn "%d x %s" group.Length goal
    printfn "\n# finished in stories"
    for key, kind, _, page in ends do
        if kind = "story" then
            printfn "%s" key
            for op in page.Requested do printfn "   %s" (Json.serialize op)
