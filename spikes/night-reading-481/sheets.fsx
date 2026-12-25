// The story files for #481's blind readers, from spikes/story-reading/sheets.fsx. No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/night-reading-481/sheets.fsx <runs folder> <folder>
// Writes <folder>/stories/<code>.md, <folder>/key.json (code -> run, scenario, seed) and <folder>/batches.json.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Prompts
open RPGGen.Eval

let runs = fsi.CommandLineArgs[1]
let folder = fsi.CommandLineArgs[2]

type Group =
    | New
    | Old

type Source =
    { Code: string
      Group: Group
      Run: string
      Scenario: string
      Seed: int
      Pages: int }

let dev (story: StoryJudge.Story) =
    story.Seed = 2 && not (List.contains story.Scenario [ "bell-trouble"; "compass-trouble" ])

let any (_: StoryJudge.Story) = true

let chosen =
    [ for part in 1..4 do
          $"-481-night-{part}", New, any
      "-325-dev-new", Old, dev
      "-311e-talk", Old, any ]

let runFolder (suffix: string) = Directory.GetDirectories runs |> Array.filter _.EndsWith(suffix) |> Array.exactlyOne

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

let random = Random 481

let found =
    [ for suffix, group, wanted in chosen do
          let run = runFolder suffix

          match StoryJudge.readStories run with
          | Error error -> failwith error
          | Ok stories ->
              for story in stories |> List.filter wanted do
                  group, Path.GetFileName run, story ]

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

/// Batches for one reader: new and old shuffled together, sizes that differ by one at most.
let batches (reader: string) =
    sources
    |> List.map (fst >> _.Code)
    |> List.randomShuffleWith random
    |> List.splitInto 5
    |> List.mapi (fun index stories ->
        {| Reader = reader
           Batch = index + 1
           Stories = stories |})

File.WriteAllText(Path.Combine(folder, "key.json"), Json.serialize (sources |> List.map fst))
File.WriteAllText(Path.Combine(folder, "batches.json"), Json.serialize (batches "A" @ batches "B"))

for group, ofGroup in sources |> List.map fst |> List.groupBy _.Group do
    printfn $"{group}: {ofGroup.Length} stories, {ofGroup |> List.sumBy _.Pages} pages"
