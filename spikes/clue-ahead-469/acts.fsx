// One story run (#469, docs/design/way-to-event.md): what happened to act 1. No model. Usage: dotnet fsi <this> <run folder>...
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
for run in fsi.CommandLineArgs[1..] do
    match Images.readSet (Path.Combine(run, "pages.jsonl")) with
    | Error e -> failwithf "%A" e
    | Ok found ->
        for scenario, seed, pages in found do
            let pages = List.ofSeq pages
            let world = Evolve.ofPages pages
            let arc = world.Arc.Value
            printfn $"{scenario}/{seed} {pages.Length - 1} turns"
            for act in arc.Acts do
                printfn $"  act {act.Number}: began {act.Began} ended {act.Ended}"
            for page in pages do
                let events = Evolve.pageEvents page
                for e in events do
                    match e with
                    | BeatOpened _ | LoreAdded _ | BeatDue _ | BeatGiven _ | BeatReached _ | BeatGone _ | WayFound _ | BeatPushed _ -> printfn $"  p{page.Number} %A{e}"
                    | _ -> ()
            for secret in world.Notebook.Secrets do
                printfn "  secret earned %A told %A: %s" secret.EarnedOn secret.ToldOn secret.Truth
                for clue in secret.Clues do
                    printfn "      clue found %A: %s" clue.FoundOn clue.Text
            for page in pages do
                for word in [ "Fish Market"; "Shuttered Chapel"; "Chapel"; "Ferry Landing" ] do
                    if page.Narration.Contains(word, System.StringComparison.OrdinalIgnoreCase) then printfn $"  p{page.Number} names {word}"
            for beat in arc.Beats |> List.filter (fun b -> b.Act = 1) do
                let place = StoryArc.placeNeed arc.Cast beat |> Option.map _.Name
                printfn $"  {StoryArc.beatKey beat.Key} turn={beat.Turn} at {place}: {beat.What}"
                for route in beat.Routes do
                    let via = route.Via |> Option.bind (fun k -> StoryArc.tryCast k arc) |> Option.map _.Name
                    printfn $"      via {via}: {route.Text}"
