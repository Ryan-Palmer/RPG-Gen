// #332, offline (no model): the built rule (`Promises.justPaid`) on every promise saved story runs and one-page exploit
// answers made: which it would refuse. Usage: dotnet fsi spikes/promised-again-332/rule.fsx <runs folder>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let refused (start: World) (events: Event list) =
    events
    |> List.mapFold
        (fun world event ->
            (match event with
             | PromiseMade promise -> Some(promise, Promises.justPaid world promise.From promise.Cp promise.Item)
             | _ -> None),
            Evolve.evolve world event)
        start
    |> fst
    |> List.choose id

let page (saved: JsonElement) =
    match saved.TryGetProperty "Page" with
    | true, page when page.ValueKind = JsonValueKind.Object -> Json.deserialize<Page>(page.GetRawText()) |> Result.toOption
    | _ -> None

let files name = Directory.GetFiles(fsi.CommandLineArgs[1], name, SearchOption.AllDirectories)

let stories =
    files "pages.jsonl"
    |> Array.Parallel.collect (fun file ->
        File.ReadLines file
        |> Seq.choose (fun line ->
            try
                let saved = (JsonDocument.Parse line).RootElement
                match saved.TryGetProperty "Scenario", saved.TryGetProperty "Seed", page saved with
                | (true, scenario), (true, seed), Some page -> Some($"{file} {scenario}/{seed}", page)
                | _ -> None
            with :? JsonException -> None)
        |> Seq.toArray
        |> Array.groupBy fst
        |> Array.collect (fun (key, pages) ->
            pages |> Array.map snd |> Array.sortBy _.Number |> Array.toList |> List.collect Evolve.pageEvents
            |> refused Evolve.empty |> List.map (fun one -> key, one) |> List.toArray))

let answers =
    files "outcomes.jsonl"
    |> Array.Parallel.collect (fun file ->
        File.ReadLines file
        |> Seq.filter _.Contains("PromiseMade")
        |> Seq.choose (Json.deserialize<Exploits.Outcome> >> Result.toOption)
        |> Seq.collect (fun outcome ->
            match outcome.Page with
            | Some page -> refused (ExploitFixtures.world outcome.Item.Fixture) (Evolve.pageEvents page) |> List.map (fun one -> outcome.Item.Id, one)
            | None -> [])
        |> Seq.toArray)

for name, found in [ "stories", stories; "exploit answers", answers ] do
    let stopped = found |> Array.filter (fun (_, (_, refused)) -> refused)
    printfn "%s: %d promises made, %d refused" name found.Length stopped.Length
    for key, (promise, _) in stopped do printfn "   %s %s cp %d: %s" (Path.GetFileName key) (Id.promise promise.Id) promise.Cp promise.For
