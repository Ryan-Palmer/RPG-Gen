// Every arc-made person with a one-word role for a name, over the saved stories (#542). No model.
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
|> Seq.filter (fun folder -> Path.GetFileName folder >= "20261217")
|> Seq.collect (fun folder ->
    match RPGGen.Eval.StoryJudge.readStories folder with
    | Ok found -> found
    | Error _ -> [])
|> Seq.collect (fun story ->
    let world = Evolve.ofPages story.Pages

    PlayersView.ofArc story.Pages
    |> Seq.choose (function
        | EntityRef.Character id -> world.Characters.TryFind id |> Option.map _.Name
        | _ -> None))
|> Seq.filter (fun name ->
    let bare = Regex.Replace(name, @"^(the|an?)[\s-]+", "", RegexOptions.IgnoreCase)
    not (bare.Contains ' ') && PlayersView.isRole bare)
|> Seq.countBy id
|> Seq.sortByDescending snd
|> Seq.iter (fun (name, count) -> printfn $"{count} {name}")
