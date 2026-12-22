// Run: build src/RPGGen.Eval, then `dotnet fsi spikes/ask-dm-121/cuts.fsx`. No model.
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Server.dll"
// Freezes 12 cuts of saved eval stories (evals/ask/<story>) and writes, for the agent that writes the blind set, what the
// players know and what is hidden from them at each cut.
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Server

let repo = Path.GetFullPath(__SOURCE_DIRECTORY__ + "/../..")
let briefs = fsi.CommandLineArgs[1]
let dev = "20261222-075336-249-m-dev-head"
let long = "20261222-080325-288-head1"

let runPages run =
    File.ReadAllLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl"
    |> Array.toList
    |> List.choose (Json.deserialize<Harvest.RunLine> >> Result.toOption)

let chosen =
    [ for scenario in runPages dev |> List.map _.Scenario |> List.distinct -> dev, scenario, 1, 8
      for scenario, seed in [ "bell-long", 1; "compass-long", 2; "greyhollow-long", 1; "greyhollow-long", 2 ] ->
          long, scenario, seed, 14 ]

let lines = [ dev; long ] |> List.map (fun run -> run, runPages run) |> Map.ofList

for run, scenario, seed, last in chosen do
    let pages =
        lines[run]
        |> List.filter (fun line -> line.Scenario = scenario && line.Seed = seed && line.Page.Number <= last)
        |> List.map _.Page
        |> List.sortBy _.Number

    match Images.export (AskSet.stories repo) $"{scenario}-s{seed}" seed None None pages with
    | Error error -> printfn "FAILED %s: %s" scenario error
    | Ok story ->
        let world = story.World
        let unearned = world.Notebook.Secrets |> List.filter _.EarnedOn.IsNone
        let list title (items: string list) = String.Join("\n", title :: (items |> List.map (fun item -> $"- {item}")))

        File.WriteAllText(
            Path.Combine(briefs, $"{story.Header.Id}.md"),
            String.Join(
                "\n\n",
                [ $"# story {story.Header.Id}, page {last}"
                  "## The pages the players have read"
                  yield! story.Pages |> List.map (fun page -> $"[page {page.Number}] {page.Narration}")
                  "## What the DM has in view when answering a question"
                  Questions.prompt story "(the question goes here)"
                  "## What the DM's own notes hold (not shown to the players or to whoever answers)"
                  list "Secrets not yet found out:" (unearned |> List.map _.Truth)
                  list "Facts:" [ for KeyValue(key, value) in world.Facts -> $"{key} = {value}" ]
                  list "Lore:" world.Lore ]
            )
        )

        printfn "%s pages %d secrets %d facts %d lore %d" story.Header.Id story.Pages.Length unearned.Length world.Facts.Count world.Lore.Length
