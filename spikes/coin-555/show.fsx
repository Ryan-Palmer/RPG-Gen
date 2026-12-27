// One saved page: its words, orders, refusals, gold, and the jobs and promises before it. No model.
//   dotnet fsi spikes/coin-555/show.fsx <run> <scenario/seed> <page>...
#load "../story-bugs/saved.fsx"
open RPGGen.Core
let run, name = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let numbers = fsi.CommandLineArgs |> Array.skip 3 |> Array.map int |> Set.ofArray
let stories = match RPGGen.Eval.StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" with Ok found -> found | Error error -> failwith error
for turn in stories |> List.filter (fun story -> $"{story.Scenario}/{story.Seed}" = name) |> List.collect (fun story -> Saved.turns (run, story)) do
    if numbers.Contains turn.Page.Number then
        let page, before = turn.Page, turn.Before
        printfn "\n##### %s %s p%d\nINPUT %s\nBEAT %s\nPAGE %s" run name page.Number page.Input page.Beat page.Narration
        printfn "ORDERS %A\nREFUSED %A\nROLLS %A" page.Requested page.Rejected page.Rolls
        printfn "EVENTS %A" (Evolve.pageEvents page)
        printfn "PURSES %A" (World.present before |> List.map (fun who -> who.Name, who.Purse, who.Attitude))
        printfn "PROMISES %A" before.Promises
        printfn "HOOKS %A" (before.Hooks |> List.map (fun hook -> hook.Key, hook.Title, hook.Holder, hook.Pay, hook.Taken))
        printfn "QUESTS %A" (before.Quests.Values |> List.ofSeq |> List.map (fun quest -> quest.Id, quest.Title, quest.Status))
