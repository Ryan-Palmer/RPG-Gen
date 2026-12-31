// What the saved stories with a land for each act do at the turn of an act (docs/design/act-turn-read.md). No model.
// dotnet fsi spikes/act-turn/turns.fsx <runs folder> [<word in the run's name>,...]
#load "../story-bugs/saved.fsx"

open System
open RPGGen.Core
open Saved

let args = fsi.CommandLineArgs |> Array.tail
let words = if args.Length > 1 then args[1].Split ',' |> List.ofArray else []

let landOf (world: World) place = World.regionOf place world |> Option.map _.Name

let actOf (world: World) = world.Arc |> Option.bind StoryArc.current |> Option.map _.Number

for run, story in stories args[0] do
    if words.IsEmpty || words |> List.exists run.Contains then
        let turns = turns (run, story)

        match List.tryLast turns with
        | Some last when last.After.Regions.Length > 1 ->
            printfn $"\n== {run} {last.Story}, {turns.Length} pages, {last.After.Regions.Length} lands"

            for turn in turns do
                let world = turn.After
                let events = Evolve.pageEvents turn.Page
                let here = landOf world world.PartyLocation

                let marks =
                    [ if actOf turn.Before <> actOf world then
                          $"act {actOf world}"
                      for event in events do
                          match event with
                          | WayFound(_, words, _) when words.Contains "long road" -> "road told"
                          | RoadTaken _ -> "marched"
                          | BeatReached(key, _) -> $"event {StoryArc.beatKey key}"
                          | BeatGone(key, _) -> $"lost {StoryArc.beatKey key}"
                          | NightTold(key, _) ->
                              let night = world.Nights.Values |> Seq.collect id |> Seq.find (fun night -> night.Key = key)
                              $"night {night.Kind}, abroad {World.isAbroad turn.Before}"
                          | BookClosed _ -> "closed"
                          | _ -> ()
                      match StoryArc.callback (turn.Earlier @ [ turn.Page ]) with
                      | Some(name, _) ->
                          let where =
                              world.Characters.Values
                              |> Seq.tryFind (fun person -> person.Name = name)
                              |> Option.map _.Location
                              |> Option.orElse (
                                  world.Locations.Values |> Seq.tryFind (fun place -> place.Name = name) |> Option.map _.Id
                              )
                              |> Option.bind (landOf world)

                          if where <> here then "call back over the road"
                      | None -> () ]

                if not marks.IsEmpty then
                    let land = here |> Option.map (fun land -> world.Regions |> List.findIndex (fun region -> region.Name = land))
                    printfn $"""  p{turn.Page.Number} land {land} abroad {World.isAbroad world}: {String.Join("; ", marks)}"""
        | _ -> ()
