// Mark D6 of #393: how long the storyteller's first words take on the turn pages of play-mode runs. No model.
//   dotnet fsi spikes/same-images-381/first-words.fsx <head run folder> <new run folder>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#load "common.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval
open Common

let median (values: float list) =
    let sorted = List.sort values
    (sorted[(sorted.Length - 1) / 2] + sorted[sorted.Length / 2]) / 2.0

/// A round page's request is v2's own, so only the turn pages count.
let pages run =
    StoryJudge.readStories run
    |> orFail
    |> List.collect _.Pages
    |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone && page.Timings.ContainsKey "narrate_first")

let runs = fsi.CommandLineArgs |> List.ofArray |> List.tail |> List.map (fun run -> run, pages run)

let medians (stage: string) =
    runs |> List.map (snd >> List.choose (fun page -> page.Timings.TryFind stage) >> median)

for run, pages in runs do
    printfn $"{Path.GetFileName run}: {pages.Length} turn pages"

for stage in [ "narrate_first"; "narrate"; "resolve"; "total" ] do
    match medians stage with
    | [ head; fresh ] -> printfn $"{stage}: {head:F2} s, {fresh:F2} s, {fresh - head:F2} s later"
    | many -> printfn $"{stage}: %A{many}"

match medians "narrate_first" with
| [ head; fresh ] -> printfn $"""D6 (at most 0.20 s later): {if fresh - head <= 0.2 then "passes" else "FAILS"}"""
| _ -> ()
