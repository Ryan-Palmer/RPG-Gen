// The story files for #511's blind readers, from spikes/night-reading-481/sheets.fsx. No model.
//   dotnet fsi spikes/slow-511/stories.fsx <head run folder> <new run folder> <folder> [<draw number, 511>]
// Writes <folder>/stories/<code>.md, <folder>/key.json (code -> run, scenario, seed) and <folder>/batches.json.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Prompts
open RPGGen.Eval

let folder = fsi.CommandLineArgs[3]

type Group =
    | Head
    | New

type Source =
    { Code: string
      Group: Group
      Run: string
      Scenario: string
      Seed: int
      Pages: int }

/// The events a player sees on the heroes' sheet or in the journal.
let shown (world: World) (event: Event) =
    let hero who = world.Party |> List.contains who

    match event with
    | ItemTransferred(_, HeldBy who)
    | Damaged(who, _, _, _, _)
    | Healed(who, _, _)
    | LifeChanged(who, _)
    | ConditionAdded(who, _, _)
    | ConditionRemoved(who, _)
    | GoldChanged(who, _)
    | XpGained(who, _)
    | LevelGained(who, _, _) -> hero who
    | ItemCreated item ->
        match item.Holder with
        | HeldBy who -> hero who
        | _ -> false
    | ItemDestroyed _
    | QuestStarted _
    | QuestEnded _
    | PartyMoved _
    | CompanionJoined _
    | CompanionLeft _
    | FightBegan _
    | FightEnded _ -> true
    | _ -> false

let pageText (before: World) (page: Page) =
    let events = Evolve.pageEvents page
    let after = Evolve.fold before events

    let block title text = if String.IsNullOrWhiteSpace text then [] else [ $"{title}\n{text}" ]

    let turn =
        if page.Number > 0 then
            block "THE PLAYER WROTE:" page.Input
            @ block "DICE:" (Slice.rolls after page.Rolls)
            @ block "SHEET:" (Slice.facts before after (events |> List.filter (shown after)) |> String.concat "\n")
        else
            []

    $"## Page {page.Number}" :: turn @ [ $"THE PAGE:\n{page.Narration}" ] |> String.concat "\n\n"

let storyText (code: string) (story: StoryJudge.Story) =
    let worlds =
        story.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    $"# Story {code}"
    :: "The player's lines were written beforehand, before the story existed."
    :: List.map2 pageText (List.truncate story.Pages.Length worlds) story.Pages
    |> String.concat "\n\n"

let random = Random(if fsi.CommandLineArgs.Length > 4 then int fsi.CommandLineArgs[4] else 511)

let found =
    [ for group, run in [ Head, fsi.CommandLineArgs[1]; New, fsi.CommandLineArgs[2] ] do
          match StoryJudge.readStories run with
          | Error error -> failwith error
          | Ok stories ->
              for story in stories do
                  group, Path.GetFileName run, story ]
    |> List.randomShuffleWith random

let letters = "bcdfghjkmnpqrstvwxz"

let codes =
    Seq.initInfinite (fun _ -> String(Array.init 5 (fun _ -> letters[random.Next letters.Length])))
    |> Seq.distinct
    |> Seq.truncate found.Length
    |> Seq.toList

let sources =
    List.map2
        (fun code (group, run, story: StoryJudge.Story) ->
            { Code = code
              Group = group
              Run = run
              Scenario = story.Scenario
              Seed = story.Seed
              Pages = story.Pages.Length },
            storyText code story)
        codes
        found

Directory.CreateDirectory(Path.Combine(folder, "stories")) |> ignore

for source, text in sources do
    File.WriteAllText(Path.Combine(folder, "stories", source.Code + ".md"), text)

/// Three batches of four for each reader; the two stories of one script are never in the same batch.
let batches (reader: string) =
    let scripts = sources |> List.map (fst >> _.Scenario) |> List.distinct |> List.randomShuffleWith random

    [ for index, script in List.indexed scripts do
          for source, _ in sources do
              if source.Scenario = script then
                  (if source.Group = Head then index % 3 else (index + 1 + index / 3) % 3), source.Code ]
    |> List.groupBy fst
    |> List.sortBy fst
    |> List.map (fun (index, stories) ->
        {| Reader = reader
           Batch = index + 1
           Stories = stories |> List.map snd |> List.randomShuffleWith random |})

File.WriteAllText(Path.Combine(folder, "key.json"), Json.serialize (sources |> List.map fst))
File.WriteAllText(Path.Combine(folder, "batches.json"), Json.serialize (batches "A" @ batches "B"))

for group, ofGroup in sources |> List.map fst |> List.groupBy _.Group do
    printfn $"{group}: {ofGroup.Length} stories, {ofGroup |> List.sumBy _.Pages} pages"
