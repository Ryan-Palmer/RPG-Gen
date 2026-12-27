// #541: every living Hostile made on an ordinary page: in the party's place, or one way off. No model.
//   dotnet fsi spikes/next-door-541/made.fsx <out.json> [<first run stamp>]
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let out = fsi.CommandLineArgs[1]
let from = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261224"

type Made =
    { N: int; Run: string; Story: string; Page: int; Foe: string; Asked: string; At: string; Party: string; PartyMoved: bool; PlaceNew: bool; OneWay: bool
      Input: string; Before: string; Beat: string; Told: string; NextInput: string; NextTold: string; Refused: bool; NextPlace: string; Ops: string list }

let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.map (fun story -> Saved.turns story |> List.ofSeq)
    |> List.ofSeq

let all = turns |> List.concat |> List.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration)
printfn $"{all.Length} pages"

let made =
    turns
    |> List.collect (fun story ->
        story
        |> List.collect (fun turn ->
            if turn.Page.Round.IsSome then [] else
            let next = story |> List.tryFind (fun one -> one.Page.Number = turn.Page.Number + 1)
            turn.Page.Events
            |> List.choose (function
                | CharacterCreated foe when foe.Attitude = Hostile && foe.Life = Alive ->
                    let world = turn.After
                    let foe = world.Characters[foe.Id]
                    let asked = turn.Page.Requested |> List.tryPick (function CreateCharacter spec when Names.nameKey spec.Name = Names.nameKey foe.Name -> Some(string spec.Place) | _ -> None)
                    Some
                        { N = 0; Run = turn.Run; Story = turn.Story; Page = turn.Page.Number; Foe = foe.Name; Asked = asked |> Option.defaultValue ""
                          At = world.Locations[foe.Location].Name; Party = world.Locations[world.PartyLocation].Name
                          PartyMoved = turn.Before.PartyLocation <> world.PartyLocation
                          PlaceNew = not (turn.Before.Locations.ContainsKey foe.Location)
                          OneWay = world.Locations[world.PartyLocation].Exits |> List.exists (fun way -> way.To = foe.Location)
                          Input = turn.Page.Input; Before = turn.Earlier |> List.last |> _.Narration; Beat = turn.Page.Beat; Told = turn.Page.Narration
                          NextInput = next |> Option.map _.Page.Input |> Option.defaultValue ""; NextTold = next |> Option.map _.Page.Narration |> Option.defaultValue ""
                          Refused = next |> Option.exists (fun next -> next.Page.Rolls |> List.exists (function Refused(_, reason) -> reason.EndsWith "not here" || reason.Contains "here to attack" | _ -> false))
                          NextPlace = next |> Option.bind (fun next -> next.After.Characters.TryFind foe.Id |> Option.map (fun him -> $"{next.After.Locations[him.Location].Name} / party {next.After.Locations[next.After.PartyLocation].Name}")) |> Option.defaultValue ""
                          Ops = turn.Page.Requested |> List.map string }
                | _ -> None)))
    |> List.distinctBy (fun one -> one.Page, one.Foe, one.Told)
    |> List.mapi (fun index one -> { one with N = index + 1 })

let away = made |> List.filter (fun one -> one.At <> one.Party)
printfn $"{made.Length} hostile people made; {away.Length} not where the party ends the page"
for key, count in away |> List.countBy (fun one -> $"party moved {one.PartyMoved}, new place {one.PlaceNew}, one way off {one.OneWay}") do printfn $"  {key}: {count}"
File.WriteAllText(out, Json.serialize away)
