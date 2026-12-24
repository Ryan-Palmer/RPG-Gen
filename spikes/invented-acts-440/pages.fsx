// #440, reported and no mark: whole pages, for idle.json (one hero named in a dangerous place: does the other stay in the page?)
// and purchase.json (the party buys one thing once: do both heroes pay?).
// NEEDS THE GPU, eval mode.   run.sh <build folder> pages.fsx <items.json> <out.jsonl>
open System
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Item = { Id: int; Group: string; Run: string; Scenario: string; Seed: int; Page: int; Input: string }

let args = fsi.CommandLineArgs |> Array.skip 1
let items = JsonSerializer.Deserialize<Item list>(File.ReadAllText args[0])
let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()

let scenarios =
    [ for folder in Directory.GetDirectories "evals/scenarios" do yield! Runner.loadScenarios folder ]
    |> List.map (fun scenario -> scenario.Name, scenario)
    |> Map.ofList

(task {
    for item in items do
        do! ModelGuard.ensure (ModelGuard.live mode) "before a page"

        let pages =
            match Images.readSet $"I:/Repos/RPGGen/evals/runs/{item.Run}/pages.jsonl" with
            | Error error -> failwithf "%A" error
            | Ok stories ->
                stories
                |> List.pick (fun (scenario, seed, pages) -> if scenario = item.Scenario && seed = item.Seed then Some pages else None)
                |> List.filter (fun page -> page.Number <= item.Page)

        let header = Runner.header None scenarios[item.Scenario] item.Seed
        let! outcome = Pipeline.turn engine header pages item.Input ignore CancellationToken.None

        match outcome with
        | Ok page -> File.AppendAllText(args[1], Json.serialize {| Id = item.Id; Input = item.Input; Page = page |} + "\n")
        | Error error -> printfn "line %d failed: %A" item.Id error
})
    .GetAwaiter()
    .GetResult()
