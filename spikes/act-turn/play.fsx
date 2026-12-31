// What the played turns of an act show, by code: the marks of docs/design/act-turn-read.md, "Played". No model.
// dotnet fsi spikes/act-turn/play.fsx <runs folder> <word in the run's name>
#load "../story-bugs/saved.fsx"

open System
open RPGGen.Core
open Saved

let args = fsi.CommandLineArgs |> Array.tail

let landOf (world: World) place = World.regionOf place world |> Option.map _.Name

let isIn (text: string) (name: string) =
    text.Contains(name, StringComparison.OrdinalIgnoreCase)

for run, story in stories args[0] do
    if run.Contains args[1] then
        let turns = turns (run, story)
        // The pages this run played: the last eight.
        let played = turns |> List.skip (max 0 (turns.Length - 8))
        let start = played.Head.Before
        let home = landOf start start.PartyLocation
        printfn $"\n== {run} {story.Scenario}, {played.Length} pages"

        // Everybody of the land they start in, who is not in the party.
        let ofHome =
            start.Characters.Values
            |> Seq.filter (fun who -> who.Kind = NonPlayer && not (List.contains who.Id start.Party))
            |> Seq.toList

        for turn in played do
            let world = turn.After
            let here = landOf world world.PartyLocation
            let isThere = here <> home
            let events = Evolve.pageEvents turn.Page

            let roadTold =
                turn.Earlier @ [ turn.Page ]
                |> List.collect Evolve.pageEvents
                |> List.exists (function
                    | WayFound(_, words, _) -> words.Contains "the long road" && World.isAbroad turn.Before
                    | _ -> false)

            let act = world.Arc |> Option.bind StoryArc.current

            let marks =
                [ $"act {act |> Option.map _.Number}"
                  $"land {here}"
                  if World.isAbroad world then "abroad"
                  for event in events do
                      match event with
                      | WayFound(_, words, _) when words.Contains "the long road" -> "ROAD TOLD"
                      | WayFound(key, _, _) -> $"way told {StoryArc.beatKey key}"
                      | RoadTaken _ -> "marched"
                      | BeatReached(key, _) -> $"event {StoryArc.beatKey key}"
                      | BeatGone(key, _) -> $"LOST {StoryArc.beatKey key}"
                      | _ -> ()

                  if isThere then
                      for who in ofHome do
                          if
                              world.Characters.TryFind who.Id
                              |> Option.exists (fun now -> now.Location = world.PartyLocation)
                              && not (List.contains who.Id world.Party)
                          then
                              $"M2 HERE {who.Name}"
                          elif isIn turn.Page.Narration who.Name then
                              $"m2 named {who.Name}"

                      match world.Notebook.Scene with
                      | Some scene when landOf turns[max 0 (scene.Began - 1)].After turns[max 0 (scene.Began - 1)].After.PartyLocation = home ->
                          "M2 OLD SCENE"
                      | _ -> ()

                      if StoryArc.callback (turn.Earlier @ [ turn.Page ]) |> Option.exists (fun (name, _) -> ofHome |> List.exists (fun who -> who.Name = name)) then
                          "M2 CALL BACK"
                  elif not roadTold && World.isAbroad turn.Before then
                      match act |> Option.bind _.Land with
                      | Some land when isIn turn.Page.Narration land -> "M3 LAND NAMED EARLY"
                      | _ -> () ]

            printfn $"""  p{turn.Page.Number} {String.Join("; ", marks)}"""

        let last = (List.last played).After

        match last.Arc |> Option.bind (fun arc -> StoryArc.current arc |> Option.map (fun act -> arc, act)) with
        | None -> printfn "  END: no act in play"
        | Some(arc, act) ->
            let beats = StoryArc.beatsOf act.Number arc
            let next = StoryArc.wayToTell (fun _ -> true) last |> Option.map (fun (beat, _) -> StoryArc.beatKey beat.Key)

            let keyed (pick: Beat -> bool) =
                beats |> List.filter pick |> List.map (_.Key >> StoryArc.beatKey) |> String.concat ","

            printfn
                $"  END act {act.Number} abroad {World.isAbroad last}: reached [{keyed _.Reached.IsSome}] waits [{keyed StoryArc.waiting}] lost [{keyed _.Lost.IsSome}]; ways spent [{keyed (fun beat -> last.WaysFound.Contains beat.Key)}]; next way {next}; plotter's own open secrets {(Notebook.openSecrets (World.parked last) last.Notebook).Length}"
