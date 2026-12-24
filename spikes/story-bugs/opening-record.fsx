// What stands in the state and the record of the opening's event (#386). No model.
//   dotnet fsi spikes/story-bugs/opening-record.fsx <runs folder> <run,run,...>
#load "saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs

let stories =
    args[2].Split ','
    |> List.ofArray
    |> List.collect (fun run -> StoryJudge.readStories (Path.Combine(args[1], run)) |> Result.defaultWith failwith)

let bare = stories |> List.filter (fun story -> (List.head story.Pages).Summary.StartsWith "The story began at")
printfn $"page 0's summary names only the place and the party: {bare.Length} of {stories.Length}"

for story in stories do
    let first = List.head story.Pages
    let opened = Evolve.ofPages [ first ]
    let event = opened.Arc.Value.Opening.Situation
    let people = World.present opened |> List.filter (fun one -> not (List.contains one.Id opened.Party)) |> List.map _.Name
    let things = opened.Items.Values |> Seq.filter (fun item -> item.Holder = InLocation opened.PartyLocation) |> Seq.map _.Name |> List.ofSeq
    // Every request from page 3 on that is built from the saved pages.
    let later =
        [ for number in 3 .. story.Pages.Length - 1 do
              let earlier = List.take number story.Pages
              let world = Evolve.ofPages earlier
              if (Slice.resolversState world earlier).Contains event || (NotebookPrompts.plotUser world earlier { Secret = true; Clock = true; Scene = true } None).Contains event then number ]
    printfn $"{story.Scenario}/{story.Seed} | {event} | people {people} | things {things} | the event itself in a request from page 3 on: {later.Length}"
