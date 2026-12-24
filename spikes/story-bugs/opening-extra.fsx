// #433: the events of saved openings beside their page 0, for a reader who says what the event tells and the page does not. No model.
//   dotnet fsi spikes/story-bugs/opening-extra.fsx <runs folder> <run,run,...> <sheet.txt> <key.tsv>
#load "saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs

let entries =
    [ for run in args[2].Split ',' do
          for story in StoryJudge.readStories (Path.Combine(args[1], run)) |> Result.defaultWith failwith do
              let first = List.head story.Pages
              let world = Evolve.ofPages [ first ]
              let event = world.Arc.Value.Opening.Situation

              if not (PlayersView.namesHidden (PlayersView.seen [ first ] "" world) event) then
                  $"{run}\t{story.Scenario}\t{story.Seed}", event, first.Narration ]
    |> List.randomShuffleWith (Random 4331)
    |> List.mapi (fun index entry -> $"e%02d{index + 1}", entry)

File.WriteAllText(args[3], entries |> List.map (fun (id, (_, event, page)) -> $"=== {id}\nEVENT: {event}\nPAGE: {page}\n") |> String.concat "\n")
File.WriteAllLines(args[4], entries |> List.map (fun (id, (from, _, _)) -> $"{id}\t{from}"))
printfn $"{entries.Length} openings"
