// A roll put to somebody here when the player's words name only somebody who is not here. No model.
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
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

/// The words name this one: the whole name, or its first or last word with a capital.
let isNamed (text: string) (person: Character) =
    person.Name :: (person.Name.Split ' ' |> List.ofArray |> List.filter (fun word -> word.Length > 3 && word <> "The"))
    |> List.exists (fun name -> Regex.IsMatch(text, $@"\b{Regex.Escape name}\b"))

let against (action: PlannedAction) =
    match action.Kind with
    | Check(_, _, _, _, Some(ObstacleId target)) -> Some(CharacterId target)
    | Contest(_, opponent, _) -> Some opponent
    | Attack(target, _) -> Some target
    | _ -> None

let mutable named = 0

for turn in turns do
    let world = turn.Before
    let people = world.Characters.Values |> Seq.filter (fun person -> not (List.contains person.Id world.Party)) |> List.ofSeq
    let here, away = people |> List.partition (fun person -> person.Location = world.PartyLocation && person.Life = Alive)
    let text = turn.Page.Input
    let gone = away |> List.filter (isNamed text)

    if turn.Page.Round.IsNone && not gone.IsEmpty && not (here |> List.exists (isNamed text)) then
        named <- named + 1

        for action in turn.Page.Actions do
            match against action |> Option.bind world.Characters.TryFind with
            | Some person when here |> List.exists (fun other -> other.Id = person.Id) ->
                let kind = if action.Kind.IsAttack then "attack" else "roll"
                printfn $"{turn.Run} {turn.Story} p{turn.Page.Number} named {gone.Head.Name} ({gone.Head.Life}); rolled against {person.Name} | {text} | {action.Intent} | {kind}"
            | _ -> ()

printfn $"{turns.Length} turn pages, {named} name only somebody who is away"
