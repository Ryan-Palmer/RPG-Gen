// The noise behind mark G11 of docs/design/same-pages.md. No model.
// Do the stock images build up over a long story (#381)? Pages 1 to 8 against 9 and later, story by story, for the noise of the mark.
//   dotnet fsi spikes/same-images-381/build-up.fsx <runs> spikes/story-reading/key.json
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#load "common.fsx"

open System
open RPGGen.Core
open Common

let stories =
    load fsi.CommandLineArgs[1] fsi.CommandLineArgs[2]
    |> List.filter isTurn
    |> List.groupBy _.Source.Code
    |> List.filter (fun (_, turns) -> turns |> List.exists (fun turn -> turn.Number >= 20))

let share pattern (turns: Turn list) =
    100.0 * float (turns |> List.filter (fun turn -> has pattern turn.Page.Narration) |> List.length) / float turns.Length

for name, pattern in [ "rhythm", "rhythm"; "thud, scrape", @"\b(thud|thump|scrap|thrum|clink|click)"; "either", @"rhythm|\b(thud|thump|scrap|thrum|clink|click)" ] do
    let rows =
        stories
        |> List.map (fun (code, turns) ->
            let early, late = turns |> List.partition (fun turn -> turn.Number <= 8)
            $"{code}/{turns.Head.Source.Scenario}/{turns.Length}", share pattern early, share pattern late)

    let late = rows |> List.map (fun (_, _, late) -> late)
    let rise = rows |> List.map (fun (_, early, late) -> late - early)
    let spread (values: float list) =
        let mean = List.average values
        sqrt ((values |> List.sumBy (fun value -> (value - mean) ** 2.0)) / float (values.Length - 1))

    // Two arms of six stories each, drawn from the same build: how far apart do their late shares fall by luck?
    let random = Random 381
    let gaps =
        [ for _ in 1..10000 ->
              let mean () = List.init 6 (fun _ -> late[random.Next late.Length]) |> List.average
              mean () - mean () ]
        |> List.sort

    let early = rows |> List.map (fun (_, early, _) -> early)
    printfn $"{name}: {rows.Length} stories; early mean {List.average early:F0}; late mean {List.average late:F0} sd {spread late:F0}; rise mean {List.average rise:F0} sd {spread rise:F0}; six against six, 95%% of falls under {gaps[9500]:F0}"
    printfn "  %s" (rows |> List.map (fun (code, early, late) -> $"{code} {early:F0}>{late:F0}") |> String.concat ", ")
