/// #455, #450: the app's own step (PlacedStep.judge) on each thing that prep.fsx wrote. LM Studio, through the queue only.
///   dotnet fsi ask.fsx <things.jsonl> <label>
#load "../refs.fsx"

open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Row = { Key: string; World: World; Thing: string; Input: string; Beat: string; Narration: string }

let rows =
    File.ReadAllLines fsi.CommandLineArgs[1]
    |> Array.toList
    |> List.map (fun line -> match Json.deserialize<Row> line with Ok row -> row | Error error -> failwith error)

let work =
    task {
        let! run = SetRun.start "placed-saved" (Path.GetFileName fsi.CommandLineArgs[1]) $"{rows.Length} things" 1 fsi.CommandLineArgs[2]

        let! outcomes =
            rows
            |> SetRun.ask run (fun _ row ->
                task {
                    let clock = Diagnostics.Stopwatch.StartNew()
                    let thing = row.World.Items[ItemId row.Thing]
                    let! judged, _ = PlacedStep.judge run.Engine row.World row.Input row.Beat thing CancellationToken.None

                    return
                        {| Key = row.Key
                           Thing = row.Thing
                           Name = thing.Name
                           Before = thing.Holder
                           Moved = judged.Moved
                           Orders = judged.Orders
                           Input = row.Input
                           Beat = row.Beat
                           Narration = row.Narration
                           Seconds = clock.Elapsed.TotalSeconds |}
                })

        let moved = outcomes |> List.filter _.Moved.IsSome

        return
            SetRun.finish
                run
                {| Things = outcomes.Length; Moved = moved.Length |}
                {| Things = outcomes.Length
                   Moved = moved.Length
                   SecondsP50 = Stats.median (outcomes |> List.map _.Seconds)
                   Lost = moved |> List.filter (fun row -> row.Key.StartsWith "resolver-lost") |> List.map (fun row -> $"{row.Key}: {row.Thing} -> {row.Moved}") |}
    }

work.GetAwaiter().GetResult() |> ignore
