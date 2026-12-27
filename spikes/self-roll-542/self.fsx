// Every saved page where a hero rolls a contest against themself (#542): the words, who the reading step could see, and who else was there. No model.
//   dotnet fsi spikes/self-roll-542/self.fsx [from]
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261210"

let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration)

let mutable pages = 0
let mutable contests = 0

for turn in turns do
    pages <- pages + 1

    for action in turn.Page.Actions do
        match action.Kind with
        | Contest(kind, opponent, opposing) ->
            contests <- contests + 1

            if List.contains opponent turn.Before.Party then
                let players = PlayersView.world turn.Earlier turn.Before

                let others =
                    turn.Before.Characters.Values
                    |> Seq.filter (fun person ->
                        person.Location = turn.Before.PartyLocation && not (List.contains person.Id turn.Before.Party))
                    |> Seq.map (fun person ->
                        let isHidden = players.Characters[person.Id].Tags.Contains "hidden"
                        let state = if person.Life = Alive then "" else $"({person.Life})"
                        let secret = if person.Tags.Contains "hidden" then "[TAGGED]" elif isHidden then "[SECRET]" else ""
                        $"{person.Name}{state}{secret}")
                    |> String.concat ", "

                let rolls =
                    turn.Page.Rolls
                    |> List.choose (function
                        | Contested(who, roll, against, opposed, isWon) when who = action.Actor ->
                            Some $"rolled {roll.Total} v {opposed.Total} won {isWon}"
                        | Refused(who, reason) when who = action.Actor -> Some $"refused {reason}"
                        | _ -> None)
                    |> String.concat "; "

                let label = if opponent = action.Actor then "SELF" else "COMPANION"
                let round = if turn.Page.Round.IsSome then " ROUND" else ""
                printfn $"{label}{round} {turn.Run} {turn.Story} p{turn.Page.Number}\n   says: {turn.Page.Input}\n   does: {kind} / {opposing} | {action.Intent}\n   {rolls}\n   here: {others}"
        | _ -> ()

printfn $"{pages} pages, {contests} contests"
