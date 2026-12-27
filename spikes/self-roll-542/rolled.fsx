// Mark A in play's own dice (#542): each saved self-contest, as a Medium check, through `Mechanics.run` in its saved world. No model.
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let acts =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= "20261210")
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration)
    |> Seq.filter _.Page.Round.IsNone
    |> Seq.collect (fun turn ->
        turn.Page.Actions
        |> List.filter (fun action ->
            match action.Kind with
            | Contest(_, opponent, _) -> opponent = action.Actor
            | _ -> false)
        |> List.map (fun action -> turn, action))
    |> List.ofSeq

/// Won, lost or refused with these dice.
let roll (seed: uint64) (action: PlannedAction) (turn: Saved.Turn) =
    match (Mechanics.run (Rng.forPageMixed seed turn.Page.Number) turn.Before [ action ]).Rolls with
    | Checked(_, _, _, _, isWon) :: _
    | Contested(_, _, _, _, isWon) :: _ -> if isWon then "won" else "lost"
    | Refused(_, reason) :: _ -> $"refused: {reason}"
    | other -> $"{other}"

// 200 throws of each act, as it was and as it is now.
for label, change in [ "against oneself", id; "Medium check", Mechanics.notAgainstSelf ] do
    let outcomes =
        [ for turn, action in acts do
              for seed in 1UL..200UL -> roll seed (change action) turn ]

    for outcome, count in outcomes |> List.countBy id do
        printfn $"{label}: {outcome} {float count / 200.0:F1} of {acts.Length}"
