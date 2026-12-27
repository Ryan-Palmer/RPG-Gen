// #502 step 1, offline: what the state says of each place in spent.json (arc places come in without a page's LocationCreated).
// dotnet fsi places.fsx <runs folder> <turns.json> <turns-2.json> <out.json>: "run|story|page|place" -> description
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Turn = { Run: string; Story: string; Page: int }
let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[4]

[ fsi.CommandLineArgs[2]; fsi.CommandLineArgs[3] ]
|> List.collect (fun file -> File.ReadAllText file |> Json.deserialize<Turn list> |> Result.defaultWith failwith)
|> List.distinct
|> List.groupBy _.Run
|> List.collect (fun (run, turns) ->
    let stories = StoryJudge.readStories (Path.Combine(runs, run)) |> Result.defaultWith failwith
    turns
    |> List.collect (fun turn ->
        let story = stories |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = turn.Story)
        let world = story.Pages |> List.filter (fun page -> page.Number < turn.Page) |> Evolve.ofPages
        [ for place in world.Locations.Values -> $"{turn.Run}|{turn.Story}|{turn.Page}|{place.Name}", place.Description ]))
|> Map.ofList
|> Json.serialize
|> fun text -> File.WriteAllText(out, text)
