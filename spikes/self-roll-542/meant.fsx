// The player's line uses the role of somebody who stands here, whom an earlier page showed by that role and the players' view hides (#542): what the reading step then wrote. No model.
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let bare (name: string) = Regex.Replace(name, @"^(the|an?)\s+", "", RegexOptions.IgnoreCase)

let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= "20261217")
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration)

for turn in turns do
    let people =
        turn.Before.Characters.Values
        |> Seq.filter (fun person ->
            person.Location = turn.Before.PartyLocation
            && not (List.contains person.Id turn.Before.Party)
            && person.Life = Alive
            && not (person.Tags.Contains "hidden")
            && PlayersView.isRole ((bare person.Name).Split ' ' |> Array.last))
        |> List.ofSeq

    let meant =
        people
        |> List.filter (fun person ->
            let last = ((bare person.Name).ToLowerInvariant().Split ' ' |> Array.last).TrimEnd 's'
            let rule = Regex($@"\b{Regex.Escape last}s?\b")
            rule.IsMatch turn.Page.Input && turn.Earlier |> List.exists (fun page -> rule.IsMatch page.Narration))

    if not meant.IsEmpty then
        let secret = PlayersView.unrevealed turn.Earlier "" turn.Before

        for person in meant do
            if secret.Contains(EntityRef.Character person.Id) then
                let kinds = turn.Page.Actions |> List.map (fun action -> $"{action.Actor}: {action.Kind}".Replace("\n", " ")) |> String.concat " ;; "
                printfn $"{turn.Run} {turn.Story} p{turn.Page.Number} [{person.Name}] | {turn.Page.Input}\n     {kinds}"
