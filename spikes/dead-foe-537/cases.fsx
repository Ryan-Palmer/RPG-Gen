// #537: the six cases: what the state slice said of the dead foe on each page, and what the page did. No model.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let cases =
    [ "20261217-125518-210-new-2", "bell-bandits", 2, "Knife Bandit", [ 2..8 ]
      "20261217-220609-arc-smoke2", "greyhollow-long", 1, "Skeleton", [ 11; 12; 18; 19; 20; 21; 22 ]
      "20261218-111932-arc-soak-head", "compass-chaotic", 1, "Slithering Mass", [ 47..51 ]
      "20261225-000235-393-play-long-new", "bell-long", 1, "Sallow Crew", [ 14..24 ]
      "20261225-034614-339b-head-s2", "compass-long", 2, "Silt-Stalkers", [ 1..11 ]
      "20261225-191404-435-last-greyhollow-1", "greyhollow-long", 1, "Iron Sentry", [ 12; 13; 20; 21; 22; 23; 24 ] ]

for run, scenario, seed, name, numbers in cases do
    match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
    | Error error -> printfn $"{run}: {error}"
    | Ok stories ->
        let _, _, pages = stories |> List.find (fun (found, number, _) -> found = scenario && number = seed)
        printfn $"\n######## {name} ({run} {scenario} {seed})"

        for number in numbers do
            match pages |> List.tryFind (fun page -> page.Number = number) with
            | None -> ()
            | Some page ->
                let past = pages |> List.filter (fun earlier -> earlier.Number < number)

                let lines =
                    if past.IsEmpty then [] else
                        let slice = RPGGen.Engine.Slice.stateSlice (Evolve.ofPages past) past
                        slice.Split '\n' |> Array.toList |> List.map _.Trim() |> List.filter (fun line -> line.Contains(name.Split(' ')[0]) && line.Contains "[" )

                let events = page.Events |> List.filter (fun event -> event.IsLifeChanged || event.IsCharacterCreated || event.IsFightBegan || event.IsFightEnded) |> List.map (fun event -> (RPGGen.Engine.Json.serialize event) |> fun text -> text.Substring(0, min 150 text.Length))
                printfn $"--- p{number} round {page.Round} IN {page.Input}"
                for line in lines do printfn $"   SLICE {line.Substring(0, min 330 line.Length)}"
                printfn $"   ACTS {page.Actions |> List.map (fun action -> (string action.Kind).Replace('\n', ' ') |> fun text -> text.Substring(0, min 90 text.Length))}"
                printfn $"   BEAT {page.Beat.Substring(0, min 380 page.Beat.Length)}"
                for event in events do printfn $"   EV {event}"
                for rejected in page.Rejected do printfn $"   REJ {rejected}"
