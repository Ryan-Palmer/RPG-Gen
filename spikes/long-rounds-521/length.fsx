// #521: words on the four-hero round pages of two arms, by fight. No model.
// dotnet fsi length.fsx <before run>[,<run>...] <now run>[,<run>...]
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let runs = "I:/Repos/RPGGen/evals/runs"
let words (text: string) = text.Split([| ' '; '\n'; '\r'; '\t' |], StringSplitOptions.RemoveEmptyEntries).Length
type Row = { Fight: string; Seed: int; Page: Page }
let read (arm: string) =
    [ for run in arm.Split ',' do
        for line in File.ReadLines $"{runs}/{run}/pages.jsonl" do
            let saved = Json.deserialize<Scorecard.SavedPage> line |> Result.defaultWith failwith
            if saved.Page.Round.IsSome && saved.Scenario.StartsWith "a-four" then
                { Fight = saved.Scenario; Seed = saved.Seed; Page = saved.Page } ]
let all = fsi.CommandLineArgs[1..2] |> Array.map read
let plays rows = rows |> List.map (fun row -> row.Fight, row.Seed) |> Set.ofList
let shared = Set.intersect (plays all[0]) (plays all[1])
let before, now = let keep = List.filter (fun row -> shared.Contains(row.Fight, row.Seed)) in keep all[0], keep all[1]
let count row = float (words row.Page.Narration)
let show name rows =
    let lengths = rows |> List.map count |> List.sort
    let good = lengths |> List.filter (fun n -> n >= 90.0 && n <= 160.0) |> List.length
    printfn $"{name}: {rows.Length} round pages of {(plays rows).Count} fights; words median {lengths[lengths.Length / 2]}, average {List.average lengths:F1}, longest {List.last lengths}; good {good} ({100.0 * float good / float rows.Length:F0}%%); beat median {(rows |> List.map (fun row -> words row.Page.Beat) |> List.sort)[rows.Length / 2]}"
show "before" before
show "now" now
let means rows = rows |> List.groupBy (fun row -> row.Fight, row.Seed) |> List.map (fun ((fight, _), pages) -> fight, pages |> List.averageBy count)
/// The difference inside each scenario, averaged over the scenarios.
let difference (a: (string * float) list) (b: (string * float) list) =
    let of' rows fight = rows |> List.filter (fst >> (=) fight) |> List.averageBy snd
    a |> List.map fst |> List.distinct |> List.averageBy (fun fight -> of' b fight - of' a fight)
let a, b = means before, means now
for fight in a |> List.map fst |> List.distinct do
    let line rows = rows |> List.filter (fst >> (=) fight) |> List.map (fun (_, n: float) -> $"{n:F0}") |> String.concat " "
    printfn $"  {fight}: before {line a} | now {line b}"
let seen = difference a b
let rng = Random 521
let shuffled =
    [ for _ in 1..20000 do
        let halves =
            a |> List.map fst |> List.distinct |> List.map (fun fight ->
                let own = List.filter (fst >> (=) fight)
                let mixed = own a @ own b |> List.sortBy (fun _ -> rng.Next())
                List.splitAt (own a).Length mixed)
        difference (halves |> List.collect fst) (halves |> List.collect snd) ]
let chance = float (shuffled |> List.filter (fun d -> d >= seen) |> List.length) / 20000.0
printfn $"now minus before: {seen:F1} words; chance gives as much in {chance:F3}"
