// The story files for the blind readers (#358; docs/design/story-reading-sheet.md sections 1 and 2). No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/story-reading/sheets.fsx <runs folder> <folder>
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
    | Soak
    | Long
    | Short

type Source =
    { Code: string
      Group: Group
      Run: string
      Scenario: string
      Seed: int
      Pages: int }

let any (_: StoryJudge.Story) = true

let chosen =
    [ for story in
          [ "compass-cooperative"; "greyhollow-adversarial"; "bell-chaotic" ]
          @ [ "compass-adversarial"; "greyhollow-cooperative"; "compass-chaotic" ] do
          $"-soak32-{story}", Soak, any
      "-288-head1", Long, any
      "-288-head2", Long, any
      "-325-dev-new", Short, any
      "-281-dev-new", Short, (fun story -> story.Seed = 1)
      "20261223-105237-297-combat-clear", Short, any
      "-311e-talk", Short, any
      "-311e-lone", Short, any ]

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

let storyText (code: string) (group: Group) (story: StoryJudge.Story) =
    let worlds =
        story.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    let writer =
        match group with
        | Short -> "The player's lines were written beforehand, before the story existed."
        | Soak
        | Long -> "The player read each page before writing the next line."

    $"# Story {code}"
    :: writer
    :: List.map2 pageText (List.truncate story.Pages.Length worlds) story.Pages
    |> String.concat "\n\n"

let random = Random 358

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
            storyText code group story)
        codes
        found

Directory.CreateDirectory(Path.Combine(folder, "stories")) |> ignore

for source, text in sources do
    File.WriteAllText(Path.Combine(folder, "stories", source.Code + ".md"), text)

/// Batches for one reader: shuffled, then short stories dealt out so that the sizes differ by one at most.
let batches (reader: string) =
    let ofGroup group =
        sources
        |> List.map fst
        |> List.filter (fun source -> source.Group = group)
        |> List.map _.Code
        |> List.randomShuffleWith random

    (ofGroup Soak |> List.chunkBySize 1)
    @ (ofGroup Long |> List.chunkBySize 2)
    @ (ofGroup Short |> List.splitInto 10)
    |> List.mapi (fun index stories ->
        {| Reader = reader
           Batch = index + 1
           Stories = stories |})

File.WriteAllText(Path.Combine(folder, "key.json"), Json.serialize (sources |> List.map fst))
File.WriteAllText(Path.Combine(folder, "batches.json"), Json.serialize (batches "A" @ batches "B"))

for group, ofGroup in sources |> List.map fst |> List.groupBy _.Group do
    printfn $"{group}: {ofGroup.Length} stories, {ofGroup |> List.sumBy _.Pages} pages"
