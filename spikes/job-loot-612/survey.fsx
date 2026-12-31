/// #612, no model: every saved page of the job runs (#334) on which a quest ends. Do the player's words look for coin there (`JobCoin.isSearching`)?
/// Then code no longer takes the coin of the answer for the pay. The answers themselves are not saved. Prints the lines that do.
///   dotnet fsi spikes/job-loot-612/survey.fsx <evals/runs>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let ends =
    Directory.GetDirectories fsi.CommandLineArgs[1]
    |> Array.filter (fun run -> (Path.GetFileName run).Contains "-334-" && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Seq.collect (fun run -> File.ReadLines(Path.Combine(run, "pages.jsonl")))
    |> Seq.choose (fun line ->
        match (JsonDocument.Parse line).RootElement.TryGetProperty "Page" with
        | true, page -> Json.deserialize<Page>(page.GetRawText()) |> Result.toOption
        | _ -> None)
    |> Seq.filter (_.Events >> List.exists _.IsQuestEnded)
    |> List.ofSeq

let isPaid (page: Page) = page.Events |> List.exists (function GoldChanged(_, gold) -> gold > 0 | _ -> false)
let isChanged (page: Page) = $"{page.Beat} {page.Summary}".Contains HandIn.told
let searching = ends |> List.filter (fun page -> JobCoin.isSearching page.Input)
printfn "%d pages end a quest; %d bring the party coin; on %d code changed the sum" ends.Length (ends |> List.filter isPaid |> List.length) (ends |> List.filter isChanged |> List.length)
printfn "%d look for coin" searching.Length
searching |> List.iter (fun page -> printfn "- %s" page.Input)
