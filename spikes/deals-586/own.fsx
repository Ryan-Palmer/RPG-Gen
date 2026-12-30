// #586: whole turns on the own lines of own.json, judged as the mechanics sheet is.
//   bash I:/Repos/RPGGen/.run/gpu.sh mech586 dotnet fsi spikes/deals-586/own.fsx <outcomes.jsonl> <repeats>
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out, repeats = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2]
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

let lines =
    match MechanicsSheet.load (Path.Combine(__SOURCE_DIRECTORY__, "own.json")) with
    | Ok lines -> lines
    | Error problems -> failwith (String.concat "; " problems)

let mode = (ModelGuard.detect "before the run").Result

let outcomes =
    (MechanicsSheet.run (ModelGuard.live mode) engine lines [ 1..repeats ] ignore (Jsonl.append out)).Result

for id, tries in outcomes |> List.sortBy _.Id |> List.groupBy _.Id do
    printfn
        "%s %d of %d | %s"
        id
        (tries |> List.filter (fun one -> one.Right = Some true) |> List.length)
        tries.Length
        tries.Head.Inputs.Head

    for one in tries |> List.filter (fun one -> one.Right <> Some true) do
        printfn "    r%d %s" one.Repeat (String.concat "; " (one.Broken @ one.Unnamed @ Option.toList one.Error))
