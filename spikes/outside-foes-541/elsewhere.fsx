// #541, way 2: how many ordinary pages would the page's writer read a changed fact on, if "X appears" named the place of somebody made
// elsewhere? And how many of those are Hostile (way 1 asks about these)? No model.
//   dotnet fsi spikes/outside-foes-541/elsewhere.fsx [<first run stamp>]
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261224"

let pages =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone)
    |> Seq.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

let made place attitude =
    pages
    |> List.filter (fun turn ->
        turn.Page.Events
        |> List.exists (function
            | CharacterCreated who when who.Kind = NonPlayer && attitude who.Attitude -> (turn.After.Characters[who.Id].Location = turn.After.PartyLocation) = place
            | _ -> false))
    |> List.length

printfn $"{pages.Length} pages; somebody made here {made true (fun _ -> true)}, elsewhere {made false (fun _ -> true)}; Hostile here {made true ((=) Hostile)}, Hostile elsewhere {made false ((=) Hostile)}"
