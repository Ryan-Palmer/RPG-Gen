// Somebody at the party's place whom a page has shown by the words of their name, and whom the players' view hides, so the Interpreter cannot aim at them. No model.
//   dotnet fsi spikes/hunt-1227/unseen.fsx [from] [run part]
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261224"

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
    |> List.ofSeq

let bare (name: string) = name.ToLowerInvariant().Replace("the ", "").Trim()

let self =
    turns
    |> List.filter (fun turn ->
        turn.Page.Actions
        |> List.exists (fun action ->
            match action.Kind with
            | Contest(_, opponent, _) -> opponent = action.Actor
            | _ -> false))

printfn $"{turns.Length} turn pages. A hero contests themself: {self.Length}"
for turn in self do printfn $"  SELF {turn.Run} {turn.Story} p{turn.Page.Number} | {turn.Page.Input}"

let hidden =
    turns
    |> List.collect (fun turn ->
        let shown = turn.Earlier |> List.map _.Narration
        let players = PlayersView.world turn.Earlier turn.Before

        turn.Before.Characters.Values
        |> Seq.filter (fun person ->
            person.Kind = NonPlayer
            && person.Life = Alive
            && person.Location = turn.Before.PartyLocation
            && turn.Page.Round.IsNone
            && not (person.Tags.Contains "hidden")
            && players.Characters[person.Id].Tags.Contains "hidden"
            && shown |> List.exists (fun page -> page.ToLowerInvariant().Contains(bare person.Name)))
        |> Seq.map (fun person -> turn, person)
        |> List.ofSeq)

let meant = hidden |> List.filter (fun (turn, person) -> turn.Page.Input.ToLowerInvariant().Contains(bare person.Name))
printfn $"pages with somebody here whom an earlier page named and the players' view hides: {hidden |> List.distinctBy (fun (turn, _) -> turn.Run, turn.Story, turn.Page.Number) |> List.length}, in {hidden |> List.distinctBy (fun (turn, _) -> turn.Run, turn.Story) |> List.length} stories"
printfn $"  of these, the player's line names them: {meant.Length}"
for turn, person in meant do printfn $"  HIDDEN {turn.Run} {turn.Story} p{turn.Page.Number} {person.Name} | {turn.Page.Input}"
