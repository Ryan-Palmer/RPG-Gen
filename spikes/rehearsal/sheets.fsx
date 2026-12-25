// The story files for the rehearsal's blind readers (docs/design/rehearsal-test.md). No model.
//   dotnet fsi spikes/rehearsal/sheets.fsx <runs folder> <folder> <draw number> <new run>[,<new run>...] <old run>[,<old run>...] [<readers, AB>]
// A run is the end of its folder's name. Writes <folder>/stories/<code>.md, <folder>/key.json (code -> run, scenario, seed), <folder>/batches.json,
// and for each reader a folder of their own, <folder>/readers/<letter><batch>/, with the brief and their two stories.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Prompts
open RPGGen.Eval

let runs = fsi.CommandLineArgs[1]
let folder = fsi.CommandLineArgs[2]
let suffixes (index: int) = fsi.CommandLineArgs[index].Split ',' |> Array.toList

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

let chosen = [ for run in suffixes 4 -> run, New ] @ [ for run in suffixes 5 -> run, Old ]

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
    :: "The player read each page before writing the next line."
    :: List.map2 pageText (List.truncate story.Pages.Length worlds) story.Pages
    |> String.concat "\n\n"

let random = Random(int fsi.CommandLineArgs[3])

let found =
    [ for suffix, group in chosen do
          let run = runFolder suffix

          match StoryJudge.readStories run with
          | Error error -> failwith error
          | Ok stories ->
              for story in stories do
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

/// Batches of two for one reader. Two stories of one world and seed never meet: their openings are too alike.
let rec batchesOf (codes: string list) =
    let shuffled = codes |> List.randomShuffleWith random |> List.chunkBySize 2
    let placed code = sources |> List.pick (fun (source, _) -> if source.Code = code then Some(source.Scenario.Split('-')[0], source.Seed) else None)
    if shuffled |> List.exists (fun pair -> (pair |> List.map placed |> List.distinct).Length < pair.Length) then batchesOf codes else shuffled

let batches (reader: string) =
    sources
    |> List.map (fst >> _.Code)
    |> batchesOf
    |> List.mapi (fun index stories ->
        {| Reader = reader
           Batch = index + 1
           Stories = stories |})

File.WriteAllText(Path.Combine(folder, "key.json"), Json.serialize (sources |> List.map fst))
let readers = fsi.CommandLineArgs |> Array.tryItem 6 |> Option.defaultValue "AB"
let drawn = readers |> Seq.collect (string >> batches) |> Seq.toList
File.WriteAllText(Path.Combine(folder, "batches.json"), Json.serialize drawn)

for group, ofGroup in sources |> List.map fst |> List.groupBy _.Group do
    printfn $"{group}: {ofGroup.Length} stories, {ofGroup |> List.sumBy _.Pages} pages"

for batch in drawn do
    let own = Path.Combine(folder, "readers", $"{batch.Reader}{batch.Batch}")
    Directory.CreateDirectory own |> ignore
    File.Copy(Path.Combine(__SOURCE_DIRECTORY__, "reader.md"), Path.Combine(own, "reader.md"), true)
    for code in batch.Stories do File.Copy(Path.Combine(folder, "stories", code + ".md"), Path.Combine(own, code + ".md"), true)
    let names = String.concat " " batch.Stories
    printfn $"{batch.Reader}{batch.Batch}: {names}"
