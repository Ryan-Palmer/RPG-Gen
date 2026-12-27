// #555, #430: the two payments of the quarry, judged by today's rules as if #552 (the walk) and #553 (the job) were mended. No model.
//   dotnet fsi spikes/coin-555/mended.fsx
#load "../story-bugs/saved.fsx"
open RPGGen.Core

let turns =
    match RPGGen.Eval.StoryJudge.readStories "I:/Repos/RPGGen/evals/runs/20261227-193500-hunt2-4" with
    | Ok found -> found |> List.collect (fun story -> Saved.turns ("hunt2-4", story))
    | Error error -> failwith error

let quest = QuestId "a-sow-among-the-cakes"
let walked = [ PartyMoved(LocationId "middle-ledge", [ CharacterId "marn"; CharacterId "iven" ]) ]
let taken = [ QuestStarted { Id = quest; Title = "A Sow Among the Cakes"; Goal = "the ban"; Notes = []; Status = Active }; HookTaken(HookKey "h1", quest, 3) ]
let ended = [ QuestEnded(quest, Completed "done") ]

let judge name number events =
    let turn = turns |> List.find (fun turn -> turn.Page.Number = number)
    let world = Evolve.fold turn.Before events
    let denials = { Denials.ofPage world [] with Said = turn.Page.Input }
    let op = ChangeGold(CharacterId "marn", 15)
    let accepted = [ 0, op, world ]
    let after = Evolve.fold world [ GoldChanged(CharacterId "marn", 15) ]
    printfn "p%d %s: advance %A, closed %A" number name (JobAdvance.refused denials accepted after |> List.map snd) (JobClosed.refused denials accepted after |> List.map snd)

judge "as it was" 14 []
judge "only the walk mended" 14 walked
judge "as it was" 15 []
judge "only the walk mended" 15 walked
judge "walk and job mended, the job over" 15 (walked @ taken @ ended)
judge "only the job mended, the job over" 15 (taken @ ended)
