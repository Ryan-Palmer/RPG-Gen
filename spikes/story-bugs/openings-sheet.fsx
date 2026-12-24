// #386's dev stories: pages 0 to 2 as one mixed sheet for the readers of openings-reader.md, and mark 4 of #433 by code. No model.
//   dotnet fsi spikes/story-bugs/openings-sheet.fsx <runs folder> <head,head,...> <new,new,...> <sheet.txt> <key.tsv>
#load "saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs

let storiesOf arm (names: string) =
    [ for name in names.Split ',' do
          match StoryJudge.readStories (Path.Combine(args[1], name)) with
          | Ok found -> yield! found |> List.map (fun story -> arm, name, story)
          | Error problem -> failwith $"{name}: {problem}" ]

let head = storiesOf "head" args[2]
let made = storiesOf "new" args[3]

/// The event page 0 was asked to tell: only an arc that came with it.
let opening (story: StoryJudge.Story) =
    let first = List.head story.Pages

    if first.Events |> List.exists _.IsArcDrafted then
        (Evolve.ofPages [ first ]).Arc |> Option.map _.Opening.Situation |> Option.filter (fun event -> event <> "")
    else
        None

let shown =
    head @ made
    |> List.choose (fun (arm, run, story) -> opening story |> Option.map (fun event -> arm, run, story, event))
    |> List.randomShuffleWith (Random 3861)
    |> List.mapi (fun index entry -> $"o%02d{index + 1}", entry)

let sheet =
    shown
    |> List.map (fun (id, (_, _, story, event)) ->
        let pages =
            story.Pages
            |> List.truncate 3
            |> List.map (fun page ->
                let words = if page.Number = 0 then "" else $"THE PLAYER WROTE: {page.Input}\n"
                $"--- PAGE {page.Number}\n{words}{page.Narration}\n")
            |> String.concat "\n"

        $"=== {id}\nTHE OPENING'S EVENT: {event}\n\n{pages}")
    |> String.concat "\n"

File.WriteAllText(args[4], sheet)

File.WriteAllLines(
    args[5],
    shown |> List.map (fun (id, (arm, run, story, _)) -> $"{id}\t{arm}\t{run}\t{story.Scenario}\t{story.Seed}")
)

for arm, stories in [ "head", head; "new", made ] do
    let events = stories |> List.filter (fun (_, _, story) -> (opening story).IsSome)
    printfn $"{arm}: {stories.Length} stories, {events.Length} with an event on page 0"

// Mark 4 (#433): the event is in page 0's record, but where this build's rule leaves it out.
let recorded =
    [ for _, _, story in made do
          let first = List.head story.Pages

          match opening story with
          | Some event ->
              let bare = { first with Summary = first.Summary.Replace($" As it began: {event}", "") }
              let due = (ArcPrompts.openingRecord (Evolve.ofPages [ { first with Arced = None } ]) bare).Contains event
              due, first.Summary.Contains event
          | None -> () ]

printfn $"the event in the record (due, there): %A{List.countBy id recorded}"
