// #541, mark 4: what the danger step asks after every saved ordinary page. Run in the old and the new build, then compare. No model.
//   dotnet fsi spikes/next-door-541/asks.fsx <out.txt> [<first run stamp>]
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let from = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261222"

/// The foes that the page made and left one way off.
let madeNextDoor (turn: Saved.Turn) =
    let ways = turn.After.Locations[turn.After.PartyLocation].Exits |> List.map _.To

    turn.Page.Events
    |> List.exists (function
        | CharacterCreated foe ->
            turn.After.Characters.TryFind foe.Id
            |> Option.exists (fun foe -> foe.Attitude = Hostile && foe.Location <> turn.After.PartyLocation && List.contains foe.Location ways)
        | _ -> false)

let lines =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect (fun story ->
        Saved.turns story
        |> List.ofSeq
        |> List.filter _.Page.Round.IsNone
        |> List.map (fun turn ->
            // The page without its own plot step's danger, as the step finds it.
            let page = { turn.Page with Plotted = turn.Before.Notebook |> Some }
            let asked =
                match Dangers.question (turn.Earlier @ [ page ]) with
                | Some(Dangers.Threatens foe) -> $"threatens {foe.Id}"
                | Some(Dangers.Answered foe) -> $"answered {foe.Id}"
                | None -> "none"

            $"{turn.Run}\t{turn.Story}\t{turn.Page.Number}\t{madeNextDoor turn}\t{asked}"))

File.WriteAllLines(fsi.CommandLineArgs[1], lines)
