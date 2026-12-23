// Every saved page of every run, with the world before it (#390, #385, #386). No model.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Turn =
    { Run: string
      Story: string
      Page: Page
      Earlier: Page list
      Before: World
      After: World }

/// The saved stories of each run that has a pages.jsonl this build can read.
let stories (runs: string) =
    Directory.GetDirectories runs
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])

/// Turn pages of a story, in order. A gap in the numbers ends the story there.
let turns (run: string, story: StoryJudge.Story) =
    let whole =
        story.Pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd

    let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    [ for index, page in List.indexed whole do
          if index > 0 then
              { Run = run
                Story = $"{story.Scenario}/{story.Seed}"
                Page = page
                Earlier = List.take index whole
                Before = worlds[index]
                After = worlds[index + 1] } ]
