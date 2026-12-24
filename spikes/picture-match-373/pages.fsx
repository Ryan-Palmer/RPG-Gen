// Every page of the frozen picture set as the picture prompt sees it: time, weather, place, shot, cast (#373, #374, #375).
// `dotnet fsi spikes/picture-match-373/pages.fsx [pages.jsonl]`. No model.
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let file =
    match fsi.CommandLineArgs |> List.ofArray with
    | _ :: file :: _ -> file
    | _ -> "evals/images/dev.jsonl"

for scenario, _, pages in Images.readSet file |> Result.defaultWith failwith do
    printfn "\n== %s" scenario

    let world = Illustrate.worldAt pages (List.last pages).Number

    for place in world.Locations.Values do
        printfn "PLACE %s | %s | %s" place.Name place.Visual place.Description

    for page in pages do
        let world = Illustrate.worldAt pages page.Number
        let shot = Illustrate.shotOf page world
        let minutes = World.minutes world.Clock % 1440

        let place =
            World.tryLocation world.PartyLocation world |> Option.map _.Name |> Option.defaultValue "?"

        let cast = Illustrate.cast world shot.Shot page.Cast |> List.map _.Name |> String.concat ", "
        printfn "%d [%02d:%02d %s] @%s {%s} %s / %s" page.Number (minutes / 60) (minutes % 60) world.Weather place cast shot.Shot shot.Mood
