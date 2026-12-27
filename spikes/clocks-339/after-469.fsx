// #339, after #469 (an act's event waits at its place): what is still pushed at the party, and what for. No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/clocks-339/after-469.fsx <first run stamp>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261227"

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run ->
        String.CompareOrdinal(Path.GetFileName run, from) >= 0
        && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.sort
    |> Array.collect (fun run ->
        try
            match Images.readSet (Path.Combine(run, "pages.jsonl")) with
            | Ok stories ->
                stories
                |> List.map (fun (scenario, seed, pages) -> $"{Path.GetFileName run} {scenario}/{seed}", pages)
                |> Array.ofList
            | Error _ -> [||]
        with _ ->
            [||])
    |> Array.filter (fun (_, pages) -> (Evolve.ofPages pages).Arc.IsSome)
    |> Array.distinctBy (fun (_, pages) -> pages |> List.map _.Narration)

let rows =
    [ for name, pages in stories do
          for page, world in List.zip pages (Pacing.worldsOf pages) do
              for event in Evolve.pageEvents page do
                  match event with
                  | BeatPushed(key, _) ->
                      let beat = StoryArc.tryBeat key world.Arc.Value

                      let kind =
                          match beat with
                          | None -> "a side quest's beat"
                          | Some beat when (StoryArc.placeOf world.Arc.Value beat).IsSome -> "waits at a place"
                          | Some beat when (StoryArc.placeNeed world.Arc.Value.Cast beat).IsSome ->
                              "its place is not in the world"
                          | Some _ -> "needs no place"

                      name, page.Number, kind
                  | _ -> () ]

let beats =
    [ for _, pages in stories do
          let world = Evolve.ofPages pages

          for act in world.Arc.Value.Acts do
              if act.Detailed then
                  for beat in StoryArc.beatsOf act.Number world.Arc.Value do
                      if (StoryArc.placeOf world.Arc.Value beat).IsSome then "waits at a place"
                      elif (StoryArc.placeNeed world.Arc.Value.Cast beat).IsSome then "its place is not in the world"
                      else "needs no place" ]

printfn $"{stories.Length} stories with an arc, {stories |> Array.sumBy (snd >> List.length)} pages"
printfn "beats of the acts written out, at the story's end:"
beats |> List.countBy id |> List.iter (printfn "  %A")
printfn "pushed:"
rows |> List.countBy (fun (_, _, kind) -> kind) |> List.iter (printfn "  %A")
rows |> List.iter (printfn "  %A")

let moved =
    stories
    |> Array.filter (fun (_, pages) ->
        (Evolve.ofPages pages).Notebook.Clocks |> List.exists (fun clock -> clock.Filled > 0))

printfn $"stories where a clock has moved: {moved.Length}"
