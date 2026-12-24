// #400: a second frozen fight set, from saved fights in none of the first three sets and not read by #357 (no model). Usage:
//   dotnet fsi spikes/round-pages-400/sets2.fsx <list.tsv of saved.fsx list> <chosen.tsv> <scenarios folder> <new folder> <how many>
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let get result = match result with Ok value -> value | Error error -> failwithf "%A" error
let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let list, chosen, out, folder, many = args[0], args[1], args[2], args[3], int args[4]
let cells path = File.ReadAllLines path |> Array.toList |> List.map _.Split('\t') |> List.filter (fun row -> row.Length > 8)
let scripted = set [ "bell-bandits"; "compass-wolves"; "greyhollow-goblins" ]

type Saved = { Run: string; Scenario: string; Seed: int; First: int; Last: int }

/// The scenarios the used fights came from, by scenario and seed.
let used =
    [ "rounds"; "rounds-aims"; "rounds-tune" ]
    |> List.collect (fun name -> Directory.GetFiles(Path.Combine(out, name), "*.json") |> Array.toList)
    |> List.map (fun path ->
        use text = JsonDocument.Parse(File.ReadAllText path)
        let from = text.RootElement.GetProperty "from"
        from.GetProperty("Scenario").GetString(), from.GetProperty("Seed").GetInt32())
    |> Set.ofList
    |> Set.union (cells chosen |> List.map (fun row -> row[2], int row[3]) |> Set.ofList)

let start (fight: Saved) =
    let pages =
        get (Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", fight.Run, "pages.jsonl")))
        |> List.pick (fun (scenario, seed, pages) -> if scenario = fight.Scenario && seed = fight.Seed then Some pages else None)

    let first = pages |> List.find (fun page -> page.Number = fight.First)
    let from = if first.Round.IsSome then fight.First - 1 else fight.First
    let words = pages |> List.filter (fun page -> page.Number > from && page.Number <= fight.Last && page.Round.IsSome) |> List.map _.Input |> List.truncate 6
    let title = pages[0].Events |> List.tryPick (function StoryBegan(bible, _) -> Some bible.Title | _ -> None)
    let opening = Samples.scenarioOpenings |> Map.toList |> List.tryPick (fun (key, spec) -> if Some spec.Bible.Title = title then Some key else None)
    if words.Length < 2 || from < 0 then None else opening |> Option.map (fun opening -> from, words, opening)

let fights =
    cells list
    |> List.map (fun row -> { Run = row[0]; Scenario = row[1]; Seed = int row[2]; First = int row[3]; Last = int row[4] })
    |> List.filter (fun fight -> not (used.Contains(fight.Scenario, fight.Seed)) && not (scripted.Contains fight.Scenario))
    |> List.sortBy (fun fight -> Rng.forKey 4002UL fight.First $"{fight.Run} {fight.Scenario} {fight.Seed}" |> _.Next(1000000))
    |> List.distinctBy (fun fight -> fight.Scenario, fight.Seed)

printfn "%d unread fights in %d scenarios" fights.Length (fights |> List.distinctBy _.Scenario |> List.length)

// One for each scenario before a second one.
let ordered =
    fights |> List.groupBy _.Scenario |> List.collect (fun (_, same) -> List.indexed same) |> List.sortBy fst |> List.map snd

let ready = ordered |> Seq.choose (fun fight -> try start fight |> Option.map (fun ready -> fight, ready) with _ -> None) |> Seq.truncate many |> Seq.toList
let path = Path.Combine(out, folder)
Directory.CreateDirectory path |> ignore

ready
|> List.iteri (fun index (fight, (from, words, opening)) ->
    let options = JsonSerializerOptions(WriteIndented = true, Encoder = Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)
    let text =
        JsonSerializer.Serialize(
            {| opening = opening
               from = {| Page = from; Run = fight.Run; Scenario = fight.Scenario; Seed = fight.Seed |}
               untilFightEnds = true
               script = words |},
            options)
    File.WriteAllText(Path.Combine(path, $"fight-{index + 1:D2}.json"), text.Replace("\r", "") + "\n"))

printfn "%s: %d fights, %d rounds of words" folder ready.Length (ready |> List.sumBy (fun (_, (_, words, _)) -> words.Length))
