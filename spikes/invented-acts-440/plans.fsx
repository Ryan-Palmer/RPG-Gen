// #440: asks the Interpreter for the plan of each line at its saved place, with the build given by --lib and -r. Only the first
// call of a turn (`Interpret.interpretRequest`), before any code check or side question. NEEDS THE GPU, eval mode: ask first.
//   spikes/invented-acts-440/run.sh <build folder> plans.fsx <items.json> <out.jsonl> <repeats> <cap minutes>
open System
open System.Collections.Generic
open System.Diagnostics
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Item =
    { Id: int
      Group: string
      Run: string
      Scenario: string
      Seed: int
      Page: int
      Input: string }

let args = fsi.CommandLineArgs |> Array.skip 1
let items = JsonSerializer.Deserialize<Item list>(File.ReadAllText args[0])
let out, repeats, cap = args[1], int args[2], TimeSpan.FromMinutes(float args[3])
let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()

let stories =
    items
    |> List.map _.Run
    |> List.distinct
    |> List.map (fun run ->
        match Images.readSet $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl" with
        | Ok stories -> run, stories
        | Error error -> failwithf "%A" error)
    |> Map.ofList

let pagesOf (item: Item) =
    stories[item.Run]
    |> List.pick (fun (scenario, seed, pages) ->
        if scenario = item.Scenario && seed = item.Seed then
            Some(pages |> List.filter (fun page -> page.Number <= item.Page))
        else
            None)

if File.Exists out then failwith $"{out} is there already: a set is run once"

let clock = Stopwatch.StartNew()

(task {
    for repeat in 1..repeats do
        do! ModelGuard.ensure (ModelGuard.live mode) "before a repeat"

        for item in items do
            if clock.Elapsed < cap then
                let pages = pagesOf item
                let world = Evolve.ofPages pages
                let view = Interpret.view world pages
                let schema, prompt = Interpret.interpretRequest world view item.Input
                let timer = Stopwatch.StartNew()
                let! result, _, _ = Llm.runJson<Interpretation> engine.Interpreter "Interpretation" schema prompt CancellationToken.None

                let row =
                    {| Id = item.Id
                       Group = item.Group
                       Repeat = repeat
                       Input = item.Input
                       Seconds = timer.Elapsed.TotalSeconds
                       Failed = (match result with Error error -> Some(string error) | Ok _ -> None)
                       Plan = (match result with Ok answer -> answer.Actions | Error _ -> []) |}

                File.AppendAllText(out, Json.serialize row + "\n")
})
    .GetAwaiter()
    .GetResult()

let done' = if File.Exists out then File.ReadAllLines(out).Length else 0
printfn "%d of %d plans in %.1f minutes, mode %A" done' (items.Length * repeats) clock.Elapsed.TotalMinutes mode
