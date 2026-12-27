// Could code have taken a move out on the pages that tell an arrival (#552)? `JobVisit.stopped` takes it with no mark when somebody at a job stops the party. No model.
#load "../story-bugs/saved.fsx"
open RPGGen.Core
let pages =
    [ "20261227-192916-hunt2-2", "quarry/1", [ 8; 9 ]; "20261227-193232-hunt2-3", "quarry/1", [ 10; 12; 14 ]; "20261227-193500-hunt2-4", "quarry/1", [ 15 ]
      "20261227-193827-hunt2-5", "wall/1", [ 2; 7 ]; "20261227-193232-hunt2-3", "act2/1", [ 27 ]
      "20261225-111252-511-stories2-head", "compass-shore-walk/512", [ 4 ]; "20261227-164052-hunt-typed-3", "compass-typed/1", [ 18 ]
      "20261224-045457-406-dev-new-s2", "bell-canals/2", [ 7 ]; "20261225-002617-393-play-dev-new", "bell-canals/1", [ 7 ]; "20261225-054350-380-head-s3", "bell-canals/3", [ 7 ] ]
for run, story, numbers in pages do
    let found = match RPGGen.Eval.StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" with Ok found -> found | Error problem -> failwithf "%A" problem
    for turn in found |> List.collect (fun one -> Saved.turns (run, one)) |> List.filter (fun turn -> turn.Story = story && List.contains turn.Page.Number numbers) do
        let speaker = JobVisit.speaker turn.Before turn.Earlier turn.Page.Rolls
        let held = JobVisit.held turn.Before turn.Earlier
        let refused = turn.Page.Events |> List.exists _.IsGoalRefused
        let tried = (turn.Page.Requested @ Option.defaultValue [] turn.Page.FirstOps) |> List.filter (JobVisit.stopping (Denials.holderOf turn.Before Set.empty) turn.Before held >> List.isEmpty >> not)
        printfn "%s %s p%d: speaker %A; held %d; ops for the goal %d; goal refused %b; repaired %b" run story turn.Page.Number (speaker |> Option.map (fun one -> Id.character one.Person, one.IsLast)) held.Length tried.Length refused turn.Page.Repaired
