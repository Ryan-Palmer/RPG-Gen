// #386: the event a book opens with, and what later pages are told of it.
// Usage: dotnet fsi spikes/story-bugs/openings.fsx <runs folder>
#load "saved.fsx"

open RPGGen.Core
open RPGGen.Engine

let runs = fsi.CommandLineArgs[1]

let opened =
    [ for run, story in Saved.stories runs do
          match story.Pages with
          | first :: _ when first.Number = 0 ->
              let world = Evolve.fold Evolve.empty (Evolve.pageEvents first)

              match world.Arc with
              | Some arc when arc.Opening.Situation <> "" -> run, story, first, world, arc
              | _ -> ()
          | _ -> () ]
    // Stories replayed from one saved opening count once.
    |> List.distinctBy (fun (_, _, first, _, arc) -> arc.Opening.Situation, first.Narration)

printfn $"openings with an event: {opened.Length}"

let told =
    opened |> List.filter (fun (_, _, first, _, arc) -> first.Summary.Contains arc.Opening.Situation)

printfn $"page 0's summary holds it: {told.Length}"

let shown =
    opened
    |> List.filter (fun (_, _, first, world, arc) ->
        (Pipeline.openingSummary world first.Summary first.Narration).Contains arc.Opening.Situation)

printfn $"with this build it would: {shown.Length}"

let words = opened |> List.averageBy (fun (_, _, _, _, arc) -> float (arc.Opening.Situation.Split(' ').Length))
printfn $"words in the event, mean: {words:F0}"

/// The people of the opening named on pages 1 to 3.
let people =
    [ for _, story, first, world, arc in opened do
          let there = World.present world |> List.filter (fun person -> not (List.contains person.Id world.Party))
          let later = story.Pages |> List.filter (fun page -> page.Number >= 1 && page.Number <= 3)

          if later.Length = 3 && not there.IsEmpty then
              let text = later |> List.map (fun page -> page.Beat + "\n" + page.Narration) |> String.concat "\n"
              there |> List.exists (fun person -> (Spellcasting.namedAt person text).IsSome) ]

printfn $"stories with people in the opening: {people.Length}; one of them named again on pages 1 to 3: {people |> List.filter id |> List.length}"
let alone = opened |> List.filter (fun (_, _, _, world, _) -> World.present world |> List.forall (fun person -> List.contains person.Id world.Party))
printfn $"openings whose event has nobody in the state: {alone.Length}"
for run, _, _, _, arc in alone |> List.rev |> List.truncate 12 do printfn $"  {run}: {arc.Opening.Situation}"
