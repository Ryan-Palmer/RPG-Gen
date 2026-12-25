// The rehearsal: where the heroes stand, and what the log says of ways on. No model.
//   dotnet fsi spikes/rehearsal/stuck.fsx <run folder>...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine.Prompts
open RPGGen.Eval

for run in fsi.CommandLineArgs |> Array.skip 1 do
    printfn $"#### {Path.GetFileName run}"

    match StoryJudge.readStories run with
    | Error error -> printfn $"unreadable: {error}"
    | Ok stories ->
        for story in stories do
            let worlds = story.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
            let places = worlds |> List.map (fun world -> Id.location world.PartyLocation)
            let longest = places |> List.fold (fun (last, run, best) place -> let run = (if last = place then run + 1 else 1) in place, run, max best run) ("", 0, 0) |> fun (_, _, best) -> best
            let world = List.last worlds
            let foes = world.Characters |> Map.toList |> List.map snd |> List.filter (fun someone -> someone.Kind = NonPlayer && someone.Life = Alive) |> List.map (fun someone -> $"{someone.Name} %A{someone.Attitude}")
            let exits = world.Locations[world.PartyLocation].Exits
            let fights = story.Pages |> List.filter (fun page -> page.Events |> List.exists _.IsFightBegan) |> List.length
            printfn $"{story.Scenario}/{story.Seed}: places {(List.distinct places).Length}, longest stay {longest} of {places.Length}, fights {fights}, at end: %A{exits}\n   people: %A{foes}"
