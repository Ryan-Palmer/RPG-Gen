#r "../../.run/told498/bin/RPGGen.Core.dll"
#r "../../.run/told498/bin/RPGGen.Engine.dll"
#r "../../.run/told498/bin/RPGGen.Eval.dll"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
/// #498: the saved long stories since the replies of 24 December (#379), each story once, with its arrivals.
let runs = "I:/Repos/RPGGen/evals/runs"
let quoted (text: string) = text |> Seq.filter (fun c -> c = '“' || c = '"') |> Seq.length
let stories =
    [ for folder in Directory.GetDirectories(runs, "2026122*") do
        let run = Path.GetFileName folder
        let file = Path.Combine(folder, "pages.jsonl")
        if String.CompareOrdinal(run, "20261223") > 0 && File.Exists file then
            let saved =
                try File.ReadLines file |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption) |> Seq.toList
                with _ -> []
            for (scenario, seed), story in saved |> List.groupBy (fun s -> s.Scenario, s.Seed) do
                let pages = story |> List.map _.Page |> List.sortBy _.Number
                if pages.Length >= 12 && (pages |> List.distinctBy _.Number).Length = pages.Length then run, scenario, seed, pages ]
    |> List.distinctBy (fun (_, _, _, pages) -> pages |> List.map _.Narration |> List.truncate 6)
for run, all in stories |> List.groupBy (fun (run, _, _, _) -> run) do
    let rows =
        [ for _, scenario, seed, pages in all do
            try
                let worlds = [ for n in 1 .. pages.Length -> Evolve.ofPages (List.truncate n pages) ]
                let moves =
                    List.pairwise worlds |> List.filter (fun (a, b) -> a.PartyLocation <> b.PartyLocation)
                let known = moves |> List.filter (fun (a, b) -> a.Locations.ContainsKey b.PartyLocation) |> List.length
                let last = List.last worlds
                let said = pages |> List.filter (fun p -> quoted p.Narration > 0) |> List.length
                scenario, pages.Length, moves.Length, known, last.Lore.Length, last.Facts.Count, said
            with e -> scenario, pages.Length, -1, 0, 0, 0, 0 ]
    let total f = rows |> List.sumBy f
    printfn "%s | %d stories | pages %d | moves %d, to known %d | lore %d facts %d | speech pages %d | %s" run rows.Length (total (fun (_, n, _, _, _, _, _) -> n)) (total (fun (_, _, m, _, _, _, _) -> m)) (total (fun (_, _, _, k, _, _, _) -> k)) (total (fun (_, _, _, _, l, _, _) -> l)) (total (fun (_, _, _, _, _, f, _) -> f)) (total (fun (_, _, _, _, _, _, s) -> s)) (rows |> List.map (fun (s, _, _, _, _, _, _) -> s) |> List.distinct |> List.truncate 8 |> String.concat ",")
