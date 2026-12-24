// #350, offline (no model): every saved answer that finishes a quest and gives two or more members the same sum: is that sum, or all of them together, promised in the answer or held in Core? Prints ids and sums only.
// (The reading of the runs is survey.fsx's.)
// Usage: dotnet fsi spikes/quest-handin-350/shares.fsx <folder of runs>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let show = false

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


let label (cp: int) heads (sum: int) =
    if sum = cp then "ONE"
    elif int64 sum = int64 cp * int64 heads then "ALL"
    else string sum

for folder in Directory.GetDirectories fsi.CommandLineArgs[1] do
    for key, kind, world, page in (try ofRun folder with _ -> []) do
        for answer, ops in [ "kept", page.Requested; "first", Option.defaultValue [] page.FirstOps ] do
            let coin =
                ops
                |> List.choose (function
                    | ChangeGold(who, cp) when cp > 0 && List.contains who world.Party -> Some(who, cp)
                    | _ -> None)

            match coin |> List.map snd |> List.distinct with
            | [ cp ] when coin.Length > 1 && ops |> List.exists _.IsCompleteQuest ->
                let written = ops |> List.choose (function PromiseReward(_, sum, None, _) -> Some(label cp coin.Length sum) | _ -> None)
                let held = Promises.opened world |> List.map (fun promise -> label cp coin.Length promise.Cp)
                let shared = (HandIn.oneSum world "" "" ops).IsSome
                printfn "%s %s %s: %d x %d cp; written %A; held %A; shared %b" kind answer key coin.Length cp written held shared
            | _ -> ()
