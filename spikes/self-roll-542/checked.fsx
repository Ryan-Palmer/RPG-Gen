// Marks A and B (#542): every saved contest through `Mechanics.notAgainstSelf`. No model.
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let contests =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= "20261210" && not ((Path.GetFileName folder).Contains "-542-"))
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration)
    |> Seq.collect _.Page.Actions
    |> Seq.filter _.Kind.IsContest
    |> List.ofSeq

let isSelf (action: PlannedAction) =
    match action.Kind with
    | Contest(_, opponent, _) -> opponent = action.Actor
    | _ -> false

let own, others = contests |> List.partition isSelf

let isRight (action: PlannedAction) =
    match action.Kind, (Mechanics.notAgainstSelf action).Kind with
    | Contest(kind, _, _), Check(_, asked, Medium, Normal, None) -> kind = asked
    | _ -> false

printfn $"A: {own |> List.filter isRight |> List.length} of {own.Length} become a Medium check of the same skill"
printfn $"B: {others |> List.filter (fun action -> Mechanics.notAgainstSelf action <> action) |> List.length} of {others.Length} others change"
