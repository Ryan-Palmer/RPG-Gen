#load "lines-of.fsx"
open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Load
open ``Lines-of``
let out = ".run/told498/step1"
Directory.CreateDirectory out |> ignore
// ---- Tuning: the followed cases of the count (the customs house left out), one a page, and 40 ordinary pages.
let unclear = set [ "S09" ]
let arrivals =
    File.ReadAllLines ".run/told498/found.tsv" |> Array.toList |> List.map (_.Split('\t'))
    |> List.filter (fun row -> row[6] <> "-" && not (unclear.Contains row[0]))
    |> List.map (fun row -> row[0], int row[6]) |> List.distinct
let toldCases =
    arrivals |> List.map (fun (key, number) ->
        let story = stories |> List.find (fun s -> s.Key = key)
        caseAt "" "told" key story.Pages number (story.Pages |> List.find (fun p -> p.Number = number)).Input)
    |> List.filter (fun case -> not case.Lines.IsEmpty)
let ordinaryFrom (pool: (string * Page list) list) count taken =
    pool
    |> List.collect (fun (key, pages) -> pages |> List.filter (fun p -> p.Number >= 3 && p.Input <> "" && p.Round.IsNone && not (Set.contains (key, p.Number) taken)) |> List.map (fun p -> key, pages, p))
    |> List.sortBy (fun (key, _, p) -> sha $"{key} {p.Number}")
    |> List.distinctBy (fun (key, _, _) -> key)
    |> Seq.map (fun (key, pages, p) -> caseAt "" "ordinary" key pages p.Number p.Input)
    |> Seq.filter (fun case -> case.Lines.Length >= 2)
    |> Seq.truncate count |> Seq.toList
let number prefix cases = cases |> List.sortBy (fun c -> sha $"{prefix}{c.Story}{c.Page}{c.Kind}") |> List.mapi (fun i c -> { c with Id = $"{prefix}{i + 1:D2}" })
let tuning = toldCases @ ordinaryFrom (stories |> List.map (fun s -> s.Key, s.Pages)) 40 (Set.ofList arrivals) |> number "A"
File.WriteAllText($"{out}/tuning.json", Json.serialize tuning)
// ---- Unseen: stories of other runs since people speak, none of whose pages the count has read.
let read = stories |> List.collect _.Pages |> List.map _.Narration |> Set.ofList
let pool =
    [ for folder in Directory.GetDirectories("I:/Repos/RPGGen/evals/runs", "2026122*") do
        let run = Path.GetFileName folder
        let file = Path.Combine(folder, "pages.jsonl")
        if String.CompareOrdinal(run, "20261224-1314") > 0 && File.Exists file && not (List.contains run chosen) then
            let saved = try File.ReadLines file |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption) |> Seq.toList with _ -> []
            for (scenario, seed), group in saved |> List.groupBy (fun s -> s.Scenario, s.Seed) do
                let pages = group |> List.map _.Page |> List.sortBy _.Number
                if pages.Length >= 7 && pages |> List.map _.Number = [ 0 .. pages.Length - 1 ] && not (pages |> List.exists (fun p -> read.Contains p.Narration)) then
                    $"{run}|{scenario}|{seed}", pages ]
    |> List.distinctBy (fun (_, pages) -> pages[1].Narration)
let playable = pool |> List.filter (fun (_, pages) -> try Evolve.ofPages pages |> ignore; true with _ -> false)
let half = playable |> List.sortBy (fun (key, _) -> sha key)
/// A spot: a page by hash, from the fifth on, with two lines or more and no fight; one with somebody's own line if there is one.
let spotOf (key, pages: Page list) =
    let cases =
        [ for p in pages do if p.Number >= 4 && p.Round.IsNone then p.Number ]
        |> List.sortBy (fun n -> sha $"{key} {n}")
        |> List.map (fun n -> caseAt "" "spot" key pages n "")
        |> List.filter (fun case -> case.Lines.Length >= 2)
    let said = cases |> List.filter (fun case -> case.Lines |> List.exists _.Contains(" said: "))
    said @ cases |> List.tryHead |> Option.map (fun case -> not said.IsEmpty, case)
/// Stories where people speak come first: they are few.
let spots =
    half |> List.choose spotOf |> List.sortBy (fun (said, _) -> not said) |> List.truncate 60 |> List.map snd |> number "B"
let forOrdinary = half |> List.filter (fun (key, _) -> not (spots |> List.exists (fun c -> c.Story = key)))
File.WriteAllText($"{out}/spots.json", Json.serialize spots)
let ordinary = ordinaryFrom (forOrdinary) 40 Set.empty |> number "C"
File.WriteAllText($"{out}/ordinary.json", Json.serialize ordinary)
let count (cases: Case list) = cases |> List.averageBy (fun c -> float c.Lines.Length)
printfn "tuning %d (told %d), lines %.1f; pool %d; spots %d, lines %.1f; ordinary %d, lines %.1f" tuning.Length toldCases.Length (count tuning) playable.Length spots.Length (count spots) ordinary.Length (count ordinary)
let narration (key: string) n = (playable |> List.find (fun (k, _) -> k = key) |> snd |> List.find (fun p -> p.Number = n)).Narration
File.WriteAllText($"{out}/author.md",
    spots |> List.map (fun c ->
        let lines = c.Lines |> List.mapi (fun i l -> $"{i + 1}. {l}") |> String.concat "\n"
        $"## {c.Id}\nThe heroes are at: {c.Here}\n\nThe page before:\n\n{narration c.Story (c.Page - 1)}\n\nWhat they know:\n{lines}\n") |> String.concat "\n")
