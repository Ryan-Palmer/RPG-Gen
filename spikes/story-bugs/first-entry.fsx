// What the first chronicle entry keeps of the opening's event (#386), and who is told of it before that. No model.
//   dotnet fsi spikes/story-bugs/first-entry.fsx <runs folder> <run,run,...>
#load "saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs

let stories =
    [ for run in args[2].Split ',' do
          match StoryJudge.readStories (Path.Combine(args[1], run)) with
          | Ok found -> yield! found
          | Error problem -> failwith problem ]

let told =
    [ for story in stories do
          let arc = (Evolve.ofPages [ List.head story.Pages ]).Arc.Value

          match story.Pages |> List.tryFind _.Chronicle.IsSome with
          | Some page -> Some(page.Number, page.Chronicle.Value.WholeStory), story, arc.Opening.Situation
          | None -> None, story, arc.Opening.Situation ]

printfn $"stories {told.Length}; pages %A{told |> List.countBy (fun (_, story, _) -> story.Pages.Length)}"
printfn $"first entry after page %A{told |> List.countBy (fun (entry, _, _) -> Option.map fst entry)}"

for entry, story, event in told do
    let start = entry |> Option.map snd |> Option.defaultValue "(none)"
    printfn $"\n{story.Scenario}/{story.Seed}\n  EVENT {event}\n  ENTRY {start.Substring(0, min 420 start.Length)}"
