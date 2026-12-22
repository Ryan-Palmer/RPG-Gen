/// #287, offline counts over the saved story runs of 21 and 22 Dec (no model):
///   dotnet fsi spikes/ask-price-287/counts.fsx <runs folder>
/// 1. Every promise made, with who was asked. 2. Pages whose words ask a price or toll: promised, or coin paid at once.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs =
    Directory.GetDirectories fsi.CommandLineArgs[1]
    |> Array.sort
    |> Array.filter (fun run ->
        let name = Path.GetFileName run
        (name.StartsWith "20261221" || name.StartsWith "20261222") && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> List.ofArray

let lines =
    runs
    |> List.collect (fun run ->
        match Jsonl.read<LegalitySet.StoryLine> (Path.Combine(run, "pages.jsonl")) with
        | Ok lines -> lines |> List.filter (fun line -> line.Page.Number > 0) |> List.map (fun line -> (Path.GetFileName run).Substring 9, line)
        | Error _ -> [])

printfn "%d runs, %d pages" runs.Length lines.Length
printfn "1. promises made"

let count key (page: Page) = page.Timings.TryFind key |> Option.defaultValue 0.0

for run, line in lines do
    for event in Evolve.pageEvents line.Page do
        match event with
        | PromiseMade promise ->
            printfn "  %s %s-s%d p%d | read %b asked %.0f yes %.0f | %s %d cp %A for %s | %s" run line.Scenario line.Seed line.Page.Number (line.Page.Timings.ContainsKey "personasked") (count "personasked" line.Page) (count "personyes" line.Page) (Id.character promise.From) promise.Cp promise.Item promise.For line.Page.Input
        | _ -> ()

printfn "2. price and toll questions"

for run, line in lines do
    let words = line.Page.Input
    if words.Contains "what the toll is" || words.Contains "customs house costs" then
        let events = Evolve.pageEvents line.Page
        let paid = events |> List.choose (function GoldChanged(who, cp) -> Some $"{Id.character who} {cp}" | _ -> None)
        printfn "  %s %s-s%d p%d | promise %b | coin %A" run line.Scenario line.Seed line.Page.Number (events |> List.exists _.IsPromiseMade) paid
