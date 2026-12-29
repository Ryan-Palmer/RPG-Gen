/// #288, the second rehearsal: each arrival at the turning point's place while it was in reach, in the stories that did
/// not end act 1: the words that arrived, what the page was marked with, and whom the event waited for. From the saved
/// pages, by today's code. No model. dotnet fsi spikes/act-end-288/pressed.fsx
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

for label, arrivals in
    [ "play-28b-event-bell-1", [ 35 ]
      "play-28b-event-compass-2", [ 18 ]
      "play-28b-unseen-bell-5", [ 7 ]
      "play-28b-unseen-bell-7", [ 13; 16 ] ] do
    let folder = Directory.GetDirectories(runs, "*-" + label) |> Array.sort |> Array.last
    let pages = (StoryJudge.readStories folder |> Result.defaultValue []).Head.Pages |> List.ofSeq

    for number in arrivals do
        let before = List.truncate number pages
        let there = Evolve.ofPages (List.truncate (number + 1) pages)

        let marks =
            pages[number].Timings
            |> Map.toList
            |> List.filter (fun (key, value) -> key.StartsWith "event" && value > 0.0)
            |> List.map fst

        printfn $"\n{label} p{number}: {pages[number].Input} {marks}"

        for beat in StoryArc.atParty there do
            let awaited =
                StoryArc.awaited there before beat
                |> List.map (fun entry ->
                    let at =
                        match StoryArc.entityOf entry with
                        | Some(Character id) ->
                            World.tryCharacter id there
                            |> Option.map (fun character -> World.placeName there character.Location)
                        | _ -> None

                    let shown = defaultArg at "not made"
                    $"{entry.Name} (log: {shown})")

            printfn $"  waits here: turn {beat.Turn}, for %A{awaited}: {beat.What}"
