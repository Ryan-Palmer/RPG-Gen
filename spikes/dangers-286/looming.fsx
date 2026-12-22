// #286 offline (no model): the soak's looming runs (spikes/soak-32/looming.fsx on the #32 branch: 10 or more turn pages
// in a row whose words say something comes closer, with no fight begun) beside the clocks that filled, and when the
// design's rule would have struck. Usage: dotnet fsi spikes/dangers-286/looming.fsx <fills.tsv from fills.fsx> <fewest>
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let fills =
    File.ReadAllLines fsi.CommandLineArgs[1]
    |> Array.map (fun line -> let cells = line.Split '\t' in cells[0], int cells[1], cells[8], cells[11])
    |> Array.toList

let fewest = int fsi.CommandLineArgs[2]

let coming =
    Regex(@"\b(approach(es|ed|ing)?|loom(s|ed|ing)?|(draw|drew|mov|com|grow|clos)\w*\s+(ever\s+)?(near|closer|in)|(ever|steps?) closer|encroaching|bearing down|advanc(es|ed|ing))\b", RegexOptions.IgnoreCase)

let longest (pages: Page list) =
    ((((0, 0, 0), []), pages)
     ||> List.fold (fun ((length, _, _) as best, run) page ->
         let fight = page.Events |> List.exists _.IsFightBegan
         let run = if fight || not (coming.IsMatch $"{page.Beat} {page.Summary} {page.Narration}") then [] else page.Number :: run
         (if run.Length > length then run.Length, List.last run, run.Head else best), run))
    |> fst

for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
    let file = Path.Combine(folder, "pages.jsonl")
    if File.Exists file && not (folder.Contains "-223-" || folder.Contains "crashed") then
        match Images.readSet file with
        | Error _ -> ()
        | Ok set ->
            for name, seed, pages in set do
                let turns = pages |> List.filter (fun page -> page.Number > 0)
                let length, first, last = longest turns
                if turns.Length >= fewest && length >= 10 && turns |> List.exists _.Plotted.IsSome then
                    let story = $"{Path.GetFileName folder}/{name}-s{seed}"
                    let mine = fills |> List.filter (fun (of', _, _, _) -> of' = story)
                    printfn "%s: %d pages (%d-%d) of %d" story length first last turns.Length
                    for _, page, replay, clock in mine do printfn "    filled p%d: %s -> %s" page clock replay
