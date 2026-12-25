// #528, M6: the stories played on: for each page off the opening, the heroes' hit points, whom the note named, and every sentence
// with a word for a wound. No model.
//   dotnet fsi spikes/wounds-528/stories.fsx <run> <wounds|wounds-2>
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let run = fsi.CommandLineArgs[1]

let saved =
    File.ReadLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl"
    |> Seq.map (fun line -> match Json.deserialize<Scorecard.SavedPage> line with Ok saved -> saved | Error error -> failwith error)
    |> Seq.toList

for scenario in Runner.loadScenarios (Path.Combine(__SOURCE_DIRECTORY__, $"../../evals/scenarios/{fsi.CommandLineArgs[2]}")) do
    let start = Runner.startPages "I:/Repos/RPGGen" scenario
    let played = saved |> List.filter (fun page -> page.Scenario = scenario.Name && page.Page.Number >= start.Length) |> List.map _.Page |> List.sortBy _.Number
    let pages = start @ played
    printfn "\n# %s, from page %d" scenario.Name (start.Length - 1)

    for page in played do
        let before = List.truncate page.Number pages
        let after = Evolve.fold (Evolve.ofPages before) page.Events
        let note = if page.Round.IsSome || page.Beat = "" then None else BadWounds.toTell before page.Events after
        let named = note |> Option.map (fun hero -> "NOTE " + hero.Name) |> Option.defaultValue ""
        let health = after.Party |> List.map (fun who -> let hero = after.Characters[who] in $"{hero.Name} {hero.Hp.Current}/{hero.Hp.Max} {hero.Life}") |> String.concat ", "
        printfn "\n%d %s %s %s\n  > %s" page.Number health (if page.Round.IsSome then "ROUND" else "") named (page.Input.Replace("\n", " "))

        for sentence in Regex.Split(page.Narration, @"(?<=[.!?])\s+") do
            if Regex.IsMatch(sentence, @"\b(wound|hurt|injur|bleed|blood|pain|limp|ache|aching|throb|bruis|gash|wince|grimac)", RegexOptions.IgnoreCase) then
                printfn "  - %s" sentence
