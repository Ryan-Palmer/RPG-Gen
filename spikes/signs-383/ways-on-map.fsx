// Is the place of a told way on the players' map after the page, with or without a button to go there (#383, S6)? Written after the run. No model.
//   dotnet fsi spikes/signs-383/ways-on-map.fsx <runs folder> <ids file> <first run>...
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core

let args = fsi.CommandLineArgs
let ids = File.ReadAllLines args[2] |> Array.map _.Trim() |> Set.ofArray

for run in args[3..] do
    let results =
        [ for story in RPGGen.Eval.StoryJudge.readStories (Path.Combine(args[1], run)) |> Result.defaultWith failwith do
              if ids.Contains story.Scenario then
                  let turn = Saved.turns (run, story) |> List.last
                  let places = (Chart.ofPages (turn.Earlier @ [ turn.Page ]) turn.After).Places
                  let words = turn.Page.Events |> List.tryPick (function WayFound(_, words, _) -> Some words | _ -> None)
                  let goal =
                      words
                      |> Option.bind (fun words ->
                          turn.After.Locations.Values
                          |> Seq.filter (fun place -> words.Contains(place.Name, StringComparison.OrdinalIgnoreCase))
                          |> Seq.sortByDescending _.Name.Length
                          |> Seq.tryHead)

                  match words, goal |> Option.bind (fun goal -> places |> List.tryFind (fun place -> place.Id = goal.Id)) with
                  | None, _ -> "no way told"
                  | Some _, Some place when place.MaySetOut -> "on the map, with a button"
                  | Some _, Some _ -> "on the map, no button from here"
                  | Some _, None -> "not on the map" ]

    printfn "%s: %s" run (results |> List.countBy id |> List.sort |> List.map (fun (what, count) -> $"{what} {count}") |> String.concat "; ")
