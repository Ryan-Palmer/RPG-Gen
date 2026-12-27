// #541: the foes that #286's danger step has brought in from next door in saved runs, with the page that was the warning. No model.
//   dotnet fsi spikes/next-door-541/brought.fsx <out.json> [<first run stamp>]
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let from = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261222"

let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.filter _.Page.Round.IsNone
    |> Seq.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

let brought =
    turns
    |> List.choose (fun turn ->
        match turn.Before.Notebook.Danger, turn.After.Notebook.Danger with
        | before, Some({ Stage = DangerStage.Warned on } as danger) when on = turn.Page.Number && before <> Some danger ->
            let moved = turn.Page.Arced |> Option.defaultValue [] |> List.exists (function CharacterMoved(who, _) -> who = danger.Foe | _ -> false)
            if moved then Some {| Run = turn.Run; Story = turn.Story; Page = turn.Page.Number; Foe = turn.After.Characters[danger.Foe].Name; Told = turn.Page.Narration |} else None
        | _ -> None)

let warned = turns |> List.filter (fun turn -> match turn.After.Notebook.Danger with Some { Stage = DangerStage.Warned on } -> on = turn.Page.Number | _ -> false)
printfn $"{turns.Length} pages; warnings {warned.Length}; of them with a foe brought from elsewhere {brought.Length}"
File.WriteAllText(fsi.CommandLineArgs[1], Json.serialize brought)
