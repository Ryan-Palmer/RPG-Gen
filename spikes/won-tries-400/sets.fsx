// #400: the pair's fights: saved fights in no set yet whose words give two tries or more (no model). The newest fight of
// each scenario and seed first, then a second one, to 28 at most; at most six rounds of words. Usage, after a build:
//   dotnet fsi spikes/won-tries-400/sets.fsx <folder of used sets>[,<folder>...] <new folder> <runs before this stamp>
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let used, out, before =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | [ used; out; before ] -> used.Split ',' |> Array.toList, out, before
    | _ -> failwith "used folders, new folder, stamp"

let runs = "I:/Repos/RPGGen/evals/runs"

let spent =
    used
    |> List.collect (fun folder -> Directory.GetFiles(folder, "*.json") |> Array.toList)
    |> List.map (fun path ->
        use text = JsonDocument.Parse(File.ReadAllText path)
        let from = text.RootElement.GetProperty "from"
        from.GetProperty("Scenario").GetString(), from.GetProperty("Seed").GetInt32())
    |> Set.ofList

/// Every line of the used sets: other runs cut the same saved fights again under other names.
let spentLines =
    used
    |> List.collect (fun folder -> Directory.GetFiles(folder, "*.json") |> Array.toList)
    |> List.collect (fun path ->
        use text = JsonDocument.Parse(File.ReadAllText path)
        [ for line in text.RootElement.GetProperty("script").EnumerateArray() -> line.GetString() ])
    |> Set.ofList

/// Half of its lines or more were used before.
let isSpent (words: string list) =
    2 * (words |> List.filter spentLines.Contains |> List.length) >= words.Length

let scripted = set [ "bell-bandits"; "compass-wolves"; "greyhollow-goblins" ]
let isFightSet (scenario: string) = scenario.StartsWith "foe-" || Regex.IsMatch(scenario, @"^fight-\d\d$")
let isOwn (run: string) = Regex.IsMatch(run, "-400.*(head|new|tune|recheck)")

type Fight = { Run: string; Scenario: string; Seed: int; From: int; Words: string list; Tries: int; Opening: string }

/// Each fight of a story: its round pages, from round 1.
let fightsOf (pages: Page list) =
    pages
    |> List.filter _.Round.IsSome
    |> List.fold
        (fun fights page ->
            match fights with
            | current :: rest when page.Round <> Some 1 -> (page :: current) :: rest
            | _ -> [ page ] :: fights)
        []
    |> List.map List.rev

let ready (run: string) (scenario: string, seed: int, pages: Page list) =
    let title = pages.Head.Events |> List.tryPick (function StoryBegan(bible, _) -> Some bible.Title | _ -> None)
    let opening = Samples.scenarioOpenings |> Map.toList |> List.tryPick (fun (key, spec) -> if Some spec.Bible.Title = title then Some key else None)
    let party = (Evolve.ofPages pages).Party

    fightsOf pages
    |> List.map (List.truncate 6)
    |> List.choose (fun rounds ->
        let tries =
            rounds
            |> List.sumBy (fun page ->
                page.Actions |> List.filter (fun act -> List.contains act.Actor party && (act.Kind.IsCheck || act.Kind.IsContest)) |> List.length)

        match opening with
        | Some opening when rounds.Length >= 2 && tries >= 2 && rounds.Head.Number > 0 && not (isSpent (rounds |> List.map _.Input)) ->
            Some { Run = run; Scenario = scenario; Seed = seed; From = rounds.Head.Number - 1; Words = rounds |> List.map _.Input; Tries = tries; Opening = opening }
        | _ -> None)
    |> List.sortByDescending _.Tries
    |> List.tryHead

let found =
    Directory.GetDirectories runs
    |> Array.map Path.GetFileName
    |> Array.filter (fun run -> String.CompareOrdinal(run, before) < 0 && not (isOwn run) && File.Exists(Path.Combine(runs, run, "pages.jsonl")))
    |> Array.sortDescending
    |> Array.collect (fun run ->
        match (try Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with _ -> Error "unread") with
        | Error _ -> [||]
        | Ok stories ->
            stories
            |> List.filter (fun (scenario, seed, pages) ->
                not pages.IsEmpty && not (spent.Contains(scenario, seed)) && not (scripted.Contains scenario) && not (isFightSet scenario))
            |> List.choose (fun story -> try ready run story with _ -> None)
            |> List.toArray)
    // Fights that open with the same words are one, whatever the run called them.
    |> Array.distinctBy (fun fight -> List.head fight.Words)
    // One for each scenario and seed before a second one.
    |> Array.groupBy (fun fight -> fight.Scenario, fight.Seed)
    |> Array.collect (fun (_, same) -> same |> Array.truncate 2 |> Array.indexed)
    |> Array.sortBy fst
    |> Array.map snd
    |> Array.truncate 28
    |> Array.sortBy (fun fight -> fight.Scenario, fight.Seed)

Directory.CreateDirectory out |> ignore

found
|> Array.iteri (fun index fight ->
    let options = JsonSerializerOptions(WriteIndented = true, Encoder = Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)

    let text =
        JsonSerializer.Serialize(
            {| opening = fight.Opening
               from = {| Page = fight.From; Run = fight.Run; Scenario = fight.Scenario; Seed = fight.Seed |}
               untilFightEnds = true
               script = fight.Words |},
            options)

    File.WriteAllText(Path.Combine(out, $"fight-{index + 1:D2}.json"), text.Replace("\r", "") + "\n")
    printfn "%02d %s s%d %s: %d rounds, %d tries" (index + 1) fight.Scenario fight.Seed fight.Run fight.Words.Length fight.Tries)

printfn "%d fights, %d rounds of words, %d tries" found.Length (found |> Array.sumBy _.Words.Length) (found |> Array.sumBy _.Tries)
