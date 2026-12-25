// #486, no model: two splits of the word check.
//   bash spikes/heal-486/run.sh .run/heal-build split.fsx <pages.jsonl of test B>
// Who wrote the 60 clues of words/plans.md, the act's plan or the plotter; and which forced losses each fresh opening can give.
#load "cases.fsx"

open System.IO
open RPGGen.Core
open Cases

let fresh = openingsOf true [| fsi.CommandLineArgs[1] |]
// The same opening at each place of the turn: the kind that comes back is the one asked for only when this opening can give it.
let can =
    fresh
    |> Array.map (fun opening -> casesOf (Array.replicate kinds.Length opening) |> Array.map (fun (kind, _, _, loss) -> kind, loss) |> Array.distinctBy fst)

for kind in kinds do
    let losses = can |> Array.choose (Array.tryFind (fst >> (=) kind))
    printfn "%s: %d of %d openings; first holder offered: %A" kind losses.Length fresh.Length (losses |> Array.countBy (fun (_, loss) -> (Healing.siteId loss.Carriers.Head.Site).Split(':')[0]))

let saved =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.map (fun run -> Path.Combine(run, "pages.jsonl"))
    |> Array.filter File.Exists

let author =
    Array.append fresh (openingsOf false saved)
    |> Array.collect (fun page ->
        let world = Evolve.ofPages [ page ]
        let leads = world.Arc |> Option.map (fun arc -> arc.Beats |> List.map _.Lead) |> Option.defaultValue [] |> Set.ofList
        [| for secret in world.Notebook.Secrets do
               for clue in secret.Clues -> clue.Text, leads.Contains secret.Truth |])
    |> Array.distinctBy fst
    |> Map.ofArray

let clues =
    File.ReadAllLines "spikes/heal-486/words/plans.md" |> Array.filter _.StartsWith("- The clue: ") |> Array.map _.Substring(12)

clues |> Array.iteri (fun index text -> printfn "%d\t%s" (index + 1) (match author.TryFind text with Some true -> "plan" | Some false -> "plotter" | None -> "?"))
