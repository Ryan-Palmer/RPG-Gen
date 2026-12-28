// #383: each page of a run's stories with what the state knew and the note that the Resolver was given. No model. Build first.
// dotnet fsi pages.fsx <run folder> <out folder>. The output is story text: never commit it.
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let runFolder, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let stories =
    match RPGGen.Eval.StoryJudge.readStories runFolder with
    | Ok found -> found |> List.map (fun story -> Path.GetFileName runFolder, story)
    | Error error -> failwith $"{error}"

let flat (text: string) = text.ReplaceLineEndings " "

let kinds (page: Page) =
    page.Events |> List.map (fun event -> let text = $"%A{event}" in text.Split([| ' '; '\n'; '\r' |]) |> Array.head) |> String.concat " "

for story in stories do
    let turns = Saved.turns story

    let text =
        [ for turn in turns do
              let page, before, world = turn.Page, turn.Before, turn.After
              let someone (one: Character) = $"{one.Name} [{one.Attitude}, {one.Life}, {Encounter.xp one} XP, cast {Dangers.isCast world one.Id}]"
              let others = world.Characters.Values |> Seq.filter (fun one -> not (List.contains one.Id world.Party)) |> List.ofSeq
              $"===== p{page.Number} round {page.Round.IsSome} at {World.placeName before before.PartyLocation} -> {World.placeName world world.PartyLocation}"
              $"INPUT: {flat page.Input}"
              for action in page.Actions do flat $"ACT {Slice.name before action.Actor}: {action.Intent}"
              for roll in page.Rolls do
                  match roll with
                  | Checked(who, _, _, _, outcome) -> $"ROLL {Slice.name before who} {outcome}"
                  | other -> (flat $"ROLL %A{other}") |> fun line -> line.Substring(0, min 160 line.Length)
              if page.Number > 0 then
                  for line in (NotebookPrompts.notebookNote before turn.Earlier false false false).Split '\n' do
                      if line.Trim() <> "" && not (line.StartsWith "DM NOTES") then "  NOTE " + line
              $"BEAT: {flat page.Beat}"
              "EVENTS: " + kinds page
              $"PAGE: {flat page.Narration}"
              $"""HERE: {others |> List.filter (fun one -> one.Location = world.PartyLocation) |> List.map someone}"""
              $"""ELSE: {others |> List.filter (fun one -> one.Location <> world.PartyLocation) |> List.map (fun one -> $"{someone one} at {World.placeName world one.Location}")}"""
              sprintf "DANGER: %A" (world.Notebook.Danger |> Option.map (fun danger -> danger.Foe, danger.Stage)) |> flat ]

    let _, saved = story
    File.WriteAllLines(Path.Combine(out, $"{Path.GetFileName runFolder}-{saved.Scenario}-{saved.Seed}.txt"), text)
