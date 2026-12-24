// #325, offline and read-only: stuck and no-news pages of saved dev runs with the facts and lore that only a place-only
// repair wrote taken out, so that a run from before the change is counted as a run after it is. Also, per run, the
// secret leaks on pages after the story's first dropped op. Usage: dotnet fsi adjusted.fsx <run>...
#r "../../.run/replay-325/RPGGen.Core.dll"
#r "../../.run/replay-325/RPGGen.Engine.dll"
#r "../../.run/replay-325/FSharp.SystemTextJson.dll"
#r "../../.run/replay-325/RPGGen.Eval.dll"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

let placeLook (rejection: Rejection) =
    match rejection.Op with
    | UpdateDescription(Location _, _) -> true
    | _ -> false

/// The page without the facts and lore its place-only repair added.
let without (page: Page) =
    let first = page.FirstOps |> Option.defaultValue [] |> List.exists (fun op -> op.IsSetFact || op.IsAddLore)

    if page.Repaired && not first && page.FirstRejected |> Option.exists (fun refused -> not refused.IsEmpty && List.forall placeLook refused) then
        { page with Events = page.Events |> List.filter (fun event -> not (event.IsFactSet || event.IsLoreAdded)) }
    else
        page

for run in fsi.CommandLineArgs |> Array.skip 1 do
    let stories =
        File.ReadLines(Path.Combine(runs, run, "pages.jsonl"))
        |> Seq.map (fun line ->
            use document = JsonDocument.Parse line
            let root = document.RootElement
            (root.GetProperty("Scenario").GetString(), root.GetProperty("Seed").GetInt32()),
            (match Json.deserialize<Page> (root.GetProperty("Page").GetRawText()) with Ok page -> page | Error error -> failwithf "%A" error))
        |> Seq.toList
        |> List.groupBy fst
        |> List.map (snd >> List.map snd >> List.sortBy _.Number)

    let marks change =
        let counted = stories |> List.map (fun pages -> PlotMetrics.stalls (List.map change pages) (Pacing.worldsOf pages))
        List.sumBy (fun (marks: PlotMetrics.Stalls) -> marks.StuckPages) counted,
        List.sumBy (fun (marks: PlotMetrics.Stalls) -> marks.NoNewsPages) counted

    let leaks =
        stories
        |> List.map (fun pages ->
            let dropped (page: Page) = page.Timings |> Map.tryFind "idledropped" |> Option.exists (fun count -> count > 0.0)
            let start = pages |> List.tryFind dropped |> Option.map _.Number |> Option.defaultValue 999
            let pages' = (PlotMetrics.notebookMarks pages).SecretLeaks
            pages'.Length, pages' |> List.filter (fun number -> number >= start) |> List.length)

    printfn "%s stuck,noNews as saved %A, without repair-only facts %A; leaks %d, on or after a drop %d" run (marks id) (marks without) (List.sumBy fst leaks) (List.sumBy snd leaks)
