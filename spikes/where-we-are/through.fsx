/// Typed goings that this build settles and that the log went elsewhere on (docs/design/walk-through.md). No model.
///   dotnet fsi spikes/where-we-are/through.fsx <runs> <first stamp> <out.tsv>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core

let runs, first, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let flat (text: string) = text.Replace("\r", "").Replace("\n", " ").Replace("\t", " ")

let turns =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> run.StartsWith "2026" |> not || String.CompareOrdinal(run, first) >= 0)
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Before.Combat.IsNone && turn.Page.Round.IsNone && not (turn.Page.Input.StartsWith "/"))
    |> List.ofSeq
    |> List.distinctBy (fun turn -> turn.Page.Input, turn.Before.PartyLocation, turn.Story)

let rows =
    [ for turn in turns do
          let pages, world, input = turn.Earlier, turn.Before, turn.Page.Input
          let seen = PlayersView.seenOnMap pages world
          let visited = pages |> Seq.collect _.Events |> Evolve.visited
          let known = Road.known pages world

          let may toward =
              match Travel.maySetOut seen visited toward with
              | Ok() -> true
              | Error Travel.NotNextToHere -> not (known.Unknown.Contains toward)
              | Error _ -> false

          let found =
              match PartyMove.walkFor pages world input |> Option.filter may with
              | Some goal ->
                  let events, press = PartyMove.walk pages world input goal
                  let ends = (Evolve.fold world events).PartyLocation
                  let kind = if press.IsStopped then "stopped" elif (Travel.maySetOut seen visited goal).IsOk then "first" else "far"
                  Some(kind, goal, ends)
              | None -> PartyMove.endsAt pages world input |> Option.filter may |> Option.map (fun goal -> "last", goal, goal)

          match found with
          | Some(kind, goal, ends) ->
              let log = turn.After.PartyLocation
              let agrees = if log = ends then "same" elif log = world.PartyLocation then "log stayed" else "log elsewhere"
              let name = World.placeName turn.After
              String.concat "\t" [ kind; agrees; name world.PartyLocation; name goal; name ends; name log; flat input; flat turn.Page.Beat; flat turn.Page.Narration; turn.Run + " " + turn.Story + " " + string turn.Page.Number ]
          | None -> () ]

File.WriteAllLines(out, rows)
let counts = rows |> List.countBy (fun row -> let cells = row.Split '\t' in cells[0], cells[1])
printfn $"{turns.Length} pages, %A{counts}"
