// The unread pages for #472: one saved turn page a story, from stories with no beat among the 300 that readers saw, nor in any
// #381 or #387 set. Only pages whose dice today's code rolls again as saved. No model; prints counts, never a page's text.
//   dotnet fsi spikes/beat-noise-472/draw.fsx <rows.jsonl>     (writes tune-pages.json and gate-pages.json beside this file)
#load "../same-images-381/common.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Common

let runs = "I:/Repos/RPGGen/evals/runs"

type Row = { Story: string; Number: int; Beat: string }
type Chosen = { Run: string; Scenario: string; Seed: int; Page: int }

let rows =
    Jsonl.read<Row> fsi.CommandLineArgs[1]
    |> orFail
    |> List.filter (fun row -> not (row.Story.Contains "-395") && not (row.Story.Contains "soak32"))

/// The same draw as sample.fsx.
let read = rows |> List.distinctBy _.Beat |> List.randomSampleWith (Random 472) 300 |> List.map _.Story |> Set.ofList

/// Stories with a page printed while the ticket was studied.
let printed =
    [ "bell-night"; "greyhollow-descent"; "compass-shore" ]
    |> List.map (fun scenario -> $"20261222-034819-263-dev-new-s1/{scenario}-s1")
    |> Set.ofList

let spentRuns =
    Path.Combine(__SOURCE_DIRECTORY__, "..", "story-reading", "key.json")
    |> File.ReadAllText
    |> Json.deserialize<Source list>
    |> orFail
    |> List.map _.Run
    |> Set.ofList

let free =
    rows
    |> List.filter (fun row -> not (read.Contains row.Story) && not (printed.Contains row.Story) && not (spentRuns.Contains(row.Story.Split('/')[0])))
    |> List.groupBy (fun row -> row.Story.Split('/')[0])

/// The dice seed and the difficulty of a saved story, as beats.fsx reads them.
let headerOf (source: Source) : uint64 * StoryDifficulty option =
    let file = Path.Combine(runs, source.Run, "stories", $"{source.Scenario}-s{source.Seed}", "story.json")

    if File.Exists file then
        let header = File.ReadAllText file |> Json.deserialize<StoryHeader> |> orFail
        header.Seed, header.Difficulty
    else
        Rng.scenarioSeed source.Scenario source.Seed, None

/// Pages of one run that can be asked again: the dice come out as saved.
let usable (run: string, rows: Row list) =
    let stories = rows |> List.map _.Story |> Set.ofList
    let numbers = rows |> List.map (fun row -> row.Story, row.Number) |> Set.ofList

    [ for story in StoryJudge.readStories (Path.Combine(runs, run)) |> orFail do
          let code = $"{run}/{story.Scenario}-s{story.Seed}"

          if stories.Contains code then
              let source = { Code = code; Group = ""; Run = run; Scenario = story.Scenario; Seed = story.Seed; Pages = story.Pages.Length }

              let seed, difficulty = headerOf source

              for turn in turnsOf source story.Pages |> List.filter isTurn do
                  if numbers.Contains((code, turn.Number)) then
                      let rolls = (Mechanics.runWith difficulty (Rng.forPageMixed seed turn.Number) turn.Before turn.Page.Actions).Rolls

                      if turn.Page.Rolls.Length >= rolls.Length && List.truncate rolls.Length turn.Page.Rolls = rolls then
                          code, { Run = run; Scenario = story.Scenario; Seed = story.Seed; Page = turn.Number } ]

let pages = free |> List.collect usable
let random = Random 4720
let one = pages |> List.groupBy fst |> List.map (fun (_, turns) -> turns |> List.map snd |> List.randomChoiceWith random)
printfn $"{read.Count} stories read, {free |> List.sumBy (snd >> List.map _.Story >> List.distinct >> List.length)} free, {one.Length} with a page whose dice come out as saved"

let drawn = one |> List.randomShuffleWith random |> List.truncate 180
let gate, tune = drawn |> List.splitAt (min 120 drawn.Length)

for name, set in [ "gate-pages.json", gate; "tune-pages.json", tune ] do
    File.WriteAllText(Path.Combine(__SOURCE_DIRECTORY__, name), Json.serialize set)
    printfn "%s %d: %A" name set.Length (set |> List.countBy _.Scenario)
