// Saved stories that ended an act, and what the next act has waiting. No model.
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core

for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort |> Array.filter (fun run -> Path.GetFileName run >= "20261222") do
    if File.Exists $"{run}/pages.jsonl" && File.ReadAllText($"{run}/pages.jsonl").Contains "\"ActEnded\"" then
        match RPGGen.Eval.StoryJudge.readStories run with
        | Error _ -> ()
        | Ok stories ->
            for story in stories do
                let turns = Saved.turns (run, story)
                let ended =
                    turns
                    |> List.filter (fun turn -> Evolve.pageEvents turn.Page |> List.exists _.IsActEnded)
                if not ended.IsEmpty then
                    let last = List.last turns
                    let pages = ended |> List.map (fun turn -> turn.Page.Number)
                    let world = ended.Head.After
                    let arc = world.Arc
                    let acts = arc |> Option.map (fun arc -> arc.Acts |> List.map (fun act -> act.Number, act.Began, act.Ended, act.Detailed)) |> Option.defaultValue []
                    let beats = arc |> Option.map (fun arc -> arc.Beats |> List.filter (fun beat -> beat.Act = 2) |> List.length) |> Option.defaultValue 0
                    printfn $"{Path.GetFileName run} {story.Scenario}/{story.Seed} ended {pages} of {last.Page.Number}; beats2 {beats}; quests {world.Quests.Count}; %A{acts}"
