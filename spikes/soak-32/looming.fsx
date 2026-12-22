/// #32: threats that come closer page after page and never arrive. A run is consecutive turn pages whose Beat, Summary or
/// Narration says something approaches or looms (words only, so read the hits), with no fight begun in it.
///   dotnet fsi spikes/soak-32/looming.fsx [name part ...]
#r "../../.run/eval-soak-32/RPGGen.Core.dll"
#r "../../.run/eval-soak-32/RPGGen.Engine.dll"
#r "../../.run/eval-soak-32/RPGGen.Eval.dll"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let parts = fsi.CommandLineArgs |> Array.skip 1
let coming = Regex(@"\b(approach(es|ed|ing)?|loom(s|ed|ing)?|(draw|drew|mov|com|grow|clos)\w*\s+(ever\s+)?(near|closer|in)|(ever|steps?) closer|encroaching|bearing down|advanc(es|ed|ing))\b", RegexOptions.IgnoreCase)

/// The longest run of matching turn pages with no fight begun: its length, first page and last page.
let longest pages =
    ((0, 0, 0), [], pages)
    |> fun (best, run, pages) ->
        ((best, run), pages)
        ||> List.fold (fun ((length, _, _) as best, run) (page: Page) ->
            let fight = page.Events |> List.exists _.IsFightBegan
            let run = if fight || not (coming.IsMatch $"{page.Beat} {page.Summary} {page.Narration}") then [] else page.Number :: run
            (if run.Length > length then run.Length, List.last run, run.Head else best), run)
    |> fst

let stories =
    Directory.GetDirectories @"I:\Repos\RPGGen\evals\runs"
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")) && (parts.Length = 0 || parts |> Array.exists (Path.GetFileName(folder).Contains)))
    |> Array.Parallel.collect (fun folder ->
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Array.groupBy (fun line -> line.Scenario, line.Seed)
        |> Array.map (fun ((scenario, seed), lines) ->
            let pages = lines |> Array.map _.Page |> Array.sortBy _.Number |> Array.toList
            let turns = pages |> List.filter (fun page -> page.Number > 0)
            let matching = turns |> List.filter (fun page -> coming.IsMatch $"{page.Beat} {page.Summary} {page.Narration}") |> List.length
            let fights = turns |> List.filter (_.Events >> List.exists _.IsFightBegan) |> List.length
            Path.GetFileName folder, $"{scenario}-s{seed}", turns.Length, matching, fights, longest turns))
    |> Array.toList

let long = stories |> List.filter (fun (_, _, _, _, _, (length, _, _)) -> length >= 10)
let turns = stories |> List.sumBy (fun (_, _, turns, _, _, _) -> turns)
let over20 = stories |> List.filter (fun (_, _, turns, _, _, _) -> turns >= 24)
printfn "%d stories, %d turn pages, matching words on %d; runs of 10 or more pages: %d stories (of %d with 24 pages or more: %d)" stories.Length turns (stories |> List.sumBy (fun (_, _, _, matching, _, _) -> matching)) long.Length over20.Length (over20 |> List.filter (fun (_, _, _, _, _, (length, _, _)) -> length >= 10) |> List.length)
for run, story, turns, matching, fights, (length, first, last) in long |> List.sortByDescending (fun (_, _, _, _, _, (length, _, _)) -> length) |> List.truncate 25 do
    printfn "  %s/%s: %d pages (%d-%d) of %d, matching %d, fights begun %d" run story length first last turns matching fights
