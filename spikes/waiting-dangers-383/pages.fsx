// #383: each page of saved stories with what the state knew of a danger. No model. Build first.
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

let member' (world: World) id = Slice.name world id

for story in stories do
    let turns = Saved.turns story

    let text =
        [ for turn in turns do
              let page, world = turn.Page, turn.After
              let here (w: World) =
                  [ for one in w.Characters.Values do
                        if one.Location = w.PartyLocation && not (List.contains one.Id w.Party) then
                            $"""{one.Name} [{one.Attitude}, {one.Life}, block {Option.defaultValue "none" one.StatBlock}, {Encounter.xp one} XP, may {Dangers.mayThreaten one}, cast {Dangers.isCast w one.Id}, tags {Set.toList one.Tags}]""" ]
              $"===== p{page.Number} round {page.Round} at {World.placeName turn.Before turn.Before.PartyLocation}"
              $"INPUT: {page.Input}"
              for action in page.Actions do $"ACT {member' turn.Before action.Actor}: {action.Intent} | %A{action.Kind}".ReplaceLineEndings(" ")
              for roll in page.Rolls do $"ROLL %A{roll}".ReplaceLineEndings " "
              $"BEAT: {page.Beat}"
              $"PAGE: {page.Narration}"
              $"HERE: {here world}"
              $"""XP limit {Dangers.limit world}; safe {StoryArc.isSafe world}; hostile elsewhere {[ for one in world.Characters.Values do if one.Attitude = Hostile && one.Location <> world.PartyLocation then one.Name ]}"""
              $"DANGER: %A{world.Notebook.Danger |> Option.map (fun danger -> danger.Foe, danger.Stage)}".ReplaceLineEndings " "
              $"SCENE: %A{world.Notebook.Scene |> Option.map _.Question}"
              $"PENDING: %A{world.Notebook.Pending}".ReplaceLineEndings " " ]

    let _, saved = story
    File.WriteAllLines(Path.Combine(out, $"{Path.GetFileName runFolder}-{saved.Scenario}-{saved.Seed}.txt"), text)
