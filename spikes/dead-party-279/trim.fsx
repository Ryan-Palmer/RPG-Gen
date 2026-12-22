/// #279: what the marks of a saved run would be if its stories stopped where they ended. Every mark of the scorecard's
/// totals that changes, as scored on all the pages and on the pages up to the end. No model.
///   dotnet build src/RPGGen.Eval; dotnet fsi spikes/dead-party-279/trim.fsx [name part ...]
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Server.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let parts = fsi.CommandLineArgs |> Array.skip 1

/// The scalar marks in a scorecard's totals by path; a ratio is one mark ("hits/of = rate").
let rec marks (path: string) (element: JsonElement) =
    match element.ValueKind with
    | JsonValueKind.Object ->
        match element.TryGetProperty "Hits", element.TryGetProperty "Of" with
        | (true, hits), (true, outOf) ->
            let share = if outOf.GetInt32() = 0 then 0.0 else 100.0 * float (hits.GetInt32()) / float (outOf.GetInt32())
            [ (path, $"{hits.GetInt32()}/{outOf.GetInt32()} = {share:F1}%%") ]
        | _ -> [ for property in element.EnumerateObject() do yield! marks (path + "." + property.Name) property.Value ]
    | JsonValueKind.Number -> [ (path, element.GetDouble().ToString "0.####") ]
    | _ -> []

let totals (stories: (string * int * Page list) list) =
    let runs =
        stories |> List.map (fun (scenario, seed, pages) -> ({ Scenario = scenario; Seed = seed; Metrics = Metrics.ofStory pages 0 0 }: Scorecard.StoryRun))

    use document = JsonDocument.Parse(JsonSerializer.Serialize(Scorecard.overall runs, Runner.reportOptions))
    marks "" (document.RootElement.Clone())

let trimmed (pages: Page list) =
    match Metrics.endOf pages with
    | Some ending -> pages |> List.filter (fun page -> page.Number <= ending.Page)
    | None -> pages

Directory.GetDirectories @"I:\Repos\RPGGen\evals\runs"
|> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")) && (parts.Length = 0 || parts |> Array.exists (Path.GetFileName(folder).Contains)))
|> Array.iter (fun folder ->
    let stories =
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.toList
        |> List.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> List.groupBy (fun line -> line.Scenario, line.Seed)
        |> List.map (fun ((scenario, seed), lines) -> scenario, seed, lines |> List.map _.Page)

    let past = stories |> List.filter (fun (_, _, pages) -> (trimmed pages).Length < pages.Length)

    if not past.IsEmpty then
        printfn "\n%s (%d stories)" (Path.GetFileName folder) stories.Length

        for scenario, seed, pages in past do
            printfn "  %s s%d: %A, %d pages after it" scenario seed (Metrics.endOf pages) (pages.Length - (trimmed pages).Length)

        let before = totals stories
        let after = stories |> List.map (fun (scenario, seed, pages) -> scenario, seed, trimmed pages) |> totals |> Map.ofList

        for path, value in before do
            match after.TryFind path with
            | Some other when other = value -> ()
            | other -> printfn "  %-45s %-24s %s" path value (other |> Option.defaultValue "-"))
