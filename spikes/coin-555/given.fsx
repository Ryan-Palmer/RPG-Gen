// #555: does the 7 gold that wall 6 wrote for the giver count as given for the job? No model.   dotnet fsi spikes/coin-555/given.fsx
#load "../story-bugs/saved.fsx"
open RPGGen.Core
let story = match RPGGen.Eval.StoryJudge.readStories "I:/Repos/RPGGen/evals/runs/20261227-193827-hunt2-5" with Ok found -> found |> List.find (fun story -> story.Scenario = "wall") | Error error -> failwith error
let upTo number = story.Pages |> List.filter (fun page -> page.Number <= number)
printfn "as logged: %A" (JobPayment.terms (upTo 6) |> List.map (fun terms -> terms.Sum, terms.Given))
let right = upTo 6 |> List.map (fun page -> { page with Events = page.Events |> List.map (function GoldChanged(_, 7) -> GoldChanged(CharacterId "marn", 7) | event -> event) })
printfn "with the coin in Marn's purse: %A" (JobPayment.terms right |> List.map (fun terms -> terms.Sum, terms.Given))
