// The rehearsal: acts that end, from the saved stories. No model.
//   dotnet fsi spikes/rehearsal/acts.fsx <run folder>...
// One line a story: the events of the arc that the party could now meet and those reached, each act that ended and on which page, and whether the book closed.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let stories =
    [ for run in fsi.CommandLineArgs |> Array.skip 1 do
          match StoryJudge.readStories run with
          | Error error -> failwith $"{Path.GetFileName run}: {error}"
          | Ok stories -> for story in stories -> Path.GetFileName run, story ]

let ended =
    [ for run, story in stories do
          let events = story.Pages |> List.collect (fun page -> StoryArc.eventsOf page |> List.map (fun event -> page.Number, event))
          let count test = events |> List.filter (snd >> test) |> List.length
          let ends = events |> List.choose (fun (page, event) -> match event with ActEnded(act, _) -> Some $"act {act} on page {page}" | _ -> None)
          let told = if ends.IsEmpty then "no act ended" else String.concat ", " ends
          printfn $"{run} {story.Scenario}/{story.Seed}: {story.Pages.Length - 1} pages; open {count _.IsBeatOpened}, reached {count _.IsBeatReached}; {told}"
          ends.Length ]

printfn $"\n{ended |> List.filter ((<) 0) |> List.length} of {ended.Length} stories ended an act; {List.sum ended} acts ended"
