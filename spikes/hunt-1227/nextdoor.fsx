// A foe whom the page has at the heroes while the log keeps it next door: blows at it that are refused as "not here". No model.
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261224"
let until = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "99999999"

let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from && Path.GetFileName folder < until)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

/// The living foes one open way from the party, when no foe is with it.
let nextDoor (world: World) =
    let foes = world.Characters.Values |> Seq.filter (fun person -> person.Attitude = Hostile && person.Life = Alive) |> List.ofSeq
    let ways = world.Locations[world.PartyLocation].Exits |> List.map _.To

    if foes |> List.exists (fun foe -> foe.Location = world.PartyLocation) then []
    else foes |> List.filter (fun foe -> List.contains foe.Location ways)

let hits =
    turns
    |> List.choose (fun turn ->
        let foes = nextDoor turn.Before

        let refused =
            turn.Page.Rolls
            |> List.exists (function
                | Refused(_, reason) -> reason.EndsWith "not here" || (reason.StartsWith "there is no" && reason.Contains "here to attack")
                | _ -> false)

        if turn.Page.Round.IsNone && not foes.IsEmpty && refused then Some(turn, foes) else None)

/// Made on a page of a story whose party stood next door.
let made =
    turns
    |> List.collect (fun turn ->
        turn.Page.Events
        |> List.choose (function
            | CharacterCreated foe when foe.Attitude = Hostile -> Some(foe.Location = turn.After.PartyLocation, turn)
            | _ -> None))

printfn $"{turns.Length} turn pages; hostile people made: {made |> List.countBy fst}"
printfn $"{hits.Length} pages with a blow refused as 'not here' and a living foe next door only"

let runs =
    hits
    |> List.groupBy (fun (turn, _) -> turn.Run, turn.Story)
    |> List.sortByDescending (fun (_, pages) -> pages.Length)

printfn $"{runs.Length} stories, of which with two or more such pages: {runs |> List.filter (fun (_, pages) -> pages.Length > 1) |> List.length}"

for (run, story), pages in runs do
    let numbers = pages |> List.map (fun (turn, _) -> turn.Page.Number)
    let foe = (pages |> List.head |> snd |> List.head).Name
    printfn $"{run} {story} pages {numbers} {foe}"
