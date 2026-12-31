// How many of the recorded object copies could never have refused (Objects.mayRefuse), and how long it takes: no
// model. Each page's actions are taken on the world before that page.
//   dotnet build tests/RPGGen.Server.Tests
//   dotnet fsi spikes/question-cost/skip.fsx <run folder> [<run folder> ...]
#r "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../src/RPGGen.Engine/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Engine/bin/Debug/net11.0/RPGGen.Engine.dll"

open System
open System.Diagnostics
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

/// The page numbers whose turn made the copy call.
let copied (folder: string) =
    let path = Path.Combine(folder, "calls.jsonl")

    if not (File.Exists path) then
        Set.empty
    else
        File.ReadAllLines path
        |> Array.choose (fun line ->
            use document = JsonDocument.Parse line
            let root = document.RootElement

            match root.GetProperty("Stage").GetString() with
            | "objects" -> Some(root.GetProperty("Number").GetInt32())
            | _ -> None)
        |> Set.ofArray

let pagesOf (run: string) =
    [ for line in File.ReadLines(Path.Combine(run, "pages.jsonl")) do
          use document = JsonDocument.Parse line
          let root = document.RootElement
          let page = Json.deserialize<Page> (root.GetProperty("Page").GetRawText())
          let story = $"""{root.GetProperty "Scenario"}-s{root.GetProperty("Seed").GetInt32()}"""

          match page with
          | Ok page -> yield story, page
          | Error reason -> failwithf "%s: %s" story reason ]

let results =
    [ for run in fsi.CommandLineArgs |> Array.tail do
          let stories =
              if File.Exists(Path.Combine(run, "pages.jsonl")) then pagesOf run else []

          for story, found in stories |> List.groupBy fst do
              let pages = List.map snd found
              let numbers = copied (Path.Combine(run, "stories", story))

              for page in pages do
                  if numbers.Contains page.Number then
                      let world = Evolve.ofPages (pages |> List.filter (fun one -> one.Number < page.Number))
                      let clock = Stopwatch.StartNew()

                      // An action recorded as impossible has lost its kind: counted as one that may refuse.
                      let refused = page.Actions |> List.exists _.Kind.IsImpossible

                      let may =
                          page.Actions
                          |> List.exists (fun action ->
                              not action.Kind.IsImpossible
                              && world.Characters.TryFind action.Actor
                                 |> Option.exists (fun actor -> Objects.mayRefuse world actor page.Input action))

                      yield refused, may, clock.Elapsed.TotalMilliseconds ]

let count predicate = results |> List.filter predicate |> List.length
let times = results |> List.map (fun (_, _, time) -> time) |> List.sort

printfn "%d pages with a copy call" results.Length
printfn "%d could not refuse: no call" (count (fun (refused, may, _) -> not may && not refused))
printfn "%d could refuse" (count (fun (_, may, _) -> may))
printfn "%d with an action already refused, whatever for" (count (fun (refused, may, _) -> refused && not may))

if not times.IsEmpty then
    printfn
        "milliseconds p50 %.1f, p95 %.1f, most %.1f"
        times[times.Length / 2]
        times[times.Length * 95 / 100]
        (List.last times)
