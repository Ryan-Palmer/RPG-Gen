// #250, mark 7 on `dev`: on how many saved turn pages was paid care offered (a hurt member here and somebody to tend
// them), before the page's own events? No model.
//   dotnet fsi spikes/care-finds-249/offered.fsx <run folder name>...      (needs the solution built)
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

/// A line of a run's pages.jsonl.
type Line =
    { Scenario: string
      Seed: int
      Page: Page }

for run in fsi.CommandLineArgs |> Array.tail do
    let pages =
        File.ReadAllLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl"
        |> Array.map (Json.deserialize<Line> >> Result.defaultWith (fun error -> failwithf "%s: %A" run error))
        |> Array.groupBy (fun line -> line.Scenario, line.Seed)
        |> Array.collect (fun (story, lines) ->
            let pages = lines |> Array.map _.Page |> List.ofArray

            lines
            |> Array.filter (fun line -> line.Page.Number > 0)
            |> Array.map (fun line -> story, line.Page, Illustrate.worldAt pages (line.Page.Number - 1)))

    let offered = pages |> Array.filter (fun (_, _, world) -> not (Care.healers world).IsEmpty)
    let hurt = pages |> Array.filter (fun (_, _, world) -> not (Care.patients world).IsEmpty)
    printfn "%s: turn pages %d, somebody hurt %d, care offered %d" run pages.Length hurt.Length offered.Length

    for (scenario, seed), page, _ in offered do
        printfn "  %s %d p%d: %s" scenario seed page.Number (page.Input.Substring(0, min 130 page.Input.Length))
