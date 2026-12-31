// What the story writer drafts, offline: of each different arc in the saved story runs, how often the opening's situation, a
// person's role and a beat are written in fear. A word search, for finding the source only; readers judge the pages.
//   dotnet fsi spikes/people-tell/drafts.fsx <runs folder> <first run stamp>       (after building src/RPGGen.Eval)
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, since = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let fear =
    Regex(@"\b(frantic|panick?|terrif|frighten|trembl|weep|sob|desperat|scream|shiver|wounded|injured|dying|unconscious|collaps|stumbl|flee|scared|drowning)", RegexOptions.IgnoreCase)

let drafts =
    Directory.GetDirectories runs
    |> Array.filter (fun folder ->
        let name = string (Path.GetFileName folder)
        name >= since && name < "2027" && not (name.Contains "known" || name.Contains "sheet")
        && File.Exists(Path.Combine(folder, "scorecard.json")) && File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.Parallel.collect (fun folder ->
        File.ReadLines(Path.Combine(folder, "pages.jsonl"))
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.collect (fun saved ->
            Evolve.pageEvents saved.Page
            |> List.choose (function
                | ArcDrafted arc -> Some(Regex.Replace(saved.Scenario, @"-?\d.*", ""), arc)
                | _ -> None))
        |> Seq.toArray)
    |> Array.distinctBy (fun (_, arc) -> arc.Beats |> List.map _.What, arc.Cast |> List.map _.Role)

let tell name (texts: (string * string) array) =
    let hit = texts |> Array.filter (snd >> fear.IsMatch)
    printfn $"{name}: {hit.Length} of {texts.Length}"

    for family, group in texts |> Array.groupBy fst |> Array.sortByDescending (snd >> _.Length) |> Array.truncate 14 do
        printfn $"    {family}: {group |> Array.filter (snd >> fear.IsMatch) |> _.Length} of {group.Length}"

    hit
    |> Array.collect (fun (_, text) -> fear.Matches text |> Seq.map (_.Value >> _.ToLowerInvariant()) |> Seq.distinct |> Seq.toArray)
    |> Array.countBy id |> Array.sortByDescending snd |> Array.truncate 8 |> printfn "    %A"

printfn $"{drafts.Length} arcs"
tell "people's roles" [| for family, arc in drafts do for entry in arc.Cast do if entry.Kind = CastKind.CastPerson then family, entry.Role |]
tell "beats" [| for family, arc in drafts do for beat in arc.Beats do family, beat.What |]
tell "openings" [| for family, arc in drafts do family, arc.Opening.Situation |]
for family, arc in drafts |> Array.distinctBy (fun (_, arc) -> arc.Opening.Situation) |> Array.truncate 30 do printfn $"  {family}: {arc.Opening.Situation}"
