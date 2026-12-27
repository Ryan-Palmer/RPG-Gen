// The purses after each page of a story, and the pages that gave experience. No model.   dotnet fsi spikes/hunt-1227b/purses.fsx <run> <scenario/seed> [from page]
#load "../story-bugs/saved.fsx"
open RPGGen.Core
let run, name = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let first = fsi.CommandLineArgs |> Array.tryItem 3 |> Option.map int |> Option.defaultValue 1
let stories = match RPGGen.Eval.StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" with Ok found -> found | Error error -> failwith error
for turn in stories |> List.filter (fun story -> $"{story.Scenario}/{story.Seed}" = name) |> List.collect (fun story -> Saved.turns (run, story)) do
    if turn.Page.Number >= first then
        let purses = turn.After.Characters.Values |> Seq.map (fun person -> $"{person.Name} {person.Purse}") |> String.concat ", "
        let gains = turn.Page.Events |> List.filter _.IsXpGained
        printfn "p%d at %s: %s | xp %A | promises %A" turn.Page.Number (Id.location turn.After.PartyLocation) purses gains (turn.After.Promises |> Seq.length)
