// #321, offline: every saved story page whose words may claim that somebody has joined the party (a wide word search that only
// finds pages to read by hand), or that the rules marked as not joining, with the next pages. Prints counts; writes the texts to the folder named.
#load "../refs.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let claim =
    Regex(@"\b(join(s|ed|ing)?|companions?|one of (us|our)|with us now|our (new )?(friend|ally|member|company|party|band)|(three|four|five) of us|recruit\w*|welcome aboard|comes? along|travels? with us)\b", RegexOptions.IgnoreCase)

let read (run: string) (file: string) =
    File.ReadAllLines file
    |> Array.toList
    |> List.choose (fun line ->
        try
            let saved = (JsonDocument.Parse line).RootElement
            let text (name: string) = match saved.TryGetProperty name with | true, value -> value.ToString() | _ -> ""
            match saved.TryGetProperty "Page" with
            | true, page when page.ValueKind = JsonValueKind.Object ->
                Json.deserialize<Page>(page.GetRawText()) |> Result.toOption |> Option.map (fun page -> (run, text "Scenario", text "Seed"), page)
            | true, _ -> None
            | _ -> Json.deserialize<Page> line |> Result.toOption |> Option.map (fun page -> (run, "played", ""), page)
        with :? JsonException -> None)
    |> List.groupBy fst
    |> List.map (fun (key, pages) -> key, pages |> List.map snd |> List.sortBy _.Number)

let out = fsi.CommandLineArgs[1]

let stories =
    fsi.CommandLineArgs[2..]
    |> Array.collect Directory.GetDirectories
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.Parallel.collect (fun folder -> read (Path.GetFileName folder) (Path.Combine(folder, "pages.jsonl")) |> List.toArray)
    // A file of single pages (no opening, or the same number twice) is not a story.
    |> Array.filter (fun (_, pages) -> (pages |> List.distinctBy _.Number).Length = pages.Length && pages.Length > 1)

let marked (page: Page) =
    // Every newer page has the counters; most are 0.
    [ "joinoutside"; "joinno"; "joinaside"; "joinasked"; "joinyes" ]
    |> List.exists (fun name -> page.Timings.TryFind name |> Option.exists (fun count -> count > 0.0))
    || page.Events |> List.exists (function JoinRefused _ | CompanionJoined _ -> true | _ -> false)

let hits =
    stories
    |> Array.collect (fun (key, pages) ->
        pages |> List.filter (fun page -> page.Number > 0 && (marked page || claim.IsMatch page.Input))
        |> List.map (fun page -> key, page, pages |> List.filter (fun later -> later.Number > page.Number) |> List.truncate 4)
        |> List.toArray)

let distinct = hits |> Array.distinctBy (fun (_, page, _) -> page.Input)
printfn "stories %d, turn pages %d; pages found %d, distinct lines %d; marked by the rules %d" stories.Length
    (stories |> Array.sumBy (fun (_, pages) -> pages |> List.filter (fun page -> page.Number > 0) |> List.length)) hits.Length distinct.Length
    (hits |> Array.filter (fun (_, page, _) -> marked page) |> Array.length)

File.WriteAllLines(Path.Combine(out, "join-lines.txt"), distinct |> Array.map (fun ((run, scenario, seed), page, _) -> $"{run} {scenario}/{seed} p{page.Number} marked={marked page}: {page.Input}"))
File.WriteAllText(
    Path.Combine(out, "join-marked.md"),
    hits |> Array.filter (fun (_, page, _) -> marked page)
    |> Array.map (fun ((run, scenario, seed), page, later) ->
        [ $"## {run} {scenario}/{seed} p{page.Number}"; $"INPUT: {page.Input}"; $"SUMMARY: {page.Summary}"; $"PAGE: {page.Narration}"
          for page in later do $"--- p{page.Number} INPUT: {page.Input}\n    SUMMARY: {page.Summary}" ] |> String.concat "\n")
    |> String.concat "\n\n")
