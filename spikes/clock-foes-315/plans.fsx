// #315: the whole plans of draft.fsx runs side by side: does asking who comes change the rest of the plan?
// Usage: dotnet fsi spikes/clock-foes-315/plans.fsx <run>,<run>,...
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

type Row = { Case: string; Repeat: int; Seconds: float; Problem: string; Clock: ProgressClock option; Foes: bool; Said: string; Plan: Plot.Plan option }

let words (text: string) = text.Split([| ' ' |], StringSplitOptions.RemoveEmptyEntries).Length
let mean (values: float list) = if values.IsEmpty then 0.0 else List.average values
let share test list = mean (list |> List.map (fun one -> if test one then 100.0 else 0.0))

for run in fsi.CommandLineArgs[1].Split ',' do
    let rows =
        match Jsonl.read<Row> (Path.Combine(RunsRoot.find Context.repoRoot run, "outcomes.jsonl")) with
        | Ok rows -> rows
        | Error error -> failwith error
    let plans = rows |> List.choose _.Plan
    let secrets = plans |> List.collect _.Secrets
    let clues = secrets |> List.collect _.Clues
    let drafts = plans |> List.collect _.Clocks
    let kept = rows |> List.choose _.Clock
    let scenes = plans |> List.map _.Scene
    let steps = drafts |> List.collect _.Steps
    printfn "%s" run
    printfn "  plans %d failed %d  s %.1f | clock kept %d  foe %.0f%%" rows.Length (rows |> List.filter (fun row -> row.Problem <> "") |> List.length) (Stats.median (rows |> List.map _.Seconds)) kept.Length (share _.Foes rows)
    printfn "  secrets a plan %.2f  clues a secret %.2f  words a truth %.1f, a clue %.1f  clues tied to a place, person or thing %.0f%%"
        (float secrets.Length / float plans.Length) (float clues.Length / float (max 1 secrets.Length)) (mean (secrets |> List.map (_.Truth >> words >> float))) (mean (clues |> List.map (_.Clue >> words >> float))) (share (fun (clue: Plot.Clue) -> not clue.Where.IsAnywhere) clues)
    printfn "  steps a clock %.2f  words a step %.1f  owned %.0f%%  pace %s  the last step names the party %.0f%%"
        (mean (drafts |> List.map (_.Steps >> List.length >> float))) (mean (steps |> List.map (words >> float))) (share (fun (clock: Plot.Clock) -> clock.Owner <> OwnerId "nobody") drafts)
        (drafts |> List.countBy _.Pace |> List.sort |> List.map (fun (pace, count) -> $"{pace} {count}") |> String.concat ", ")
        (share (fun (clock: Plot.Clock) -> let last = List.last clock.Steps in last.Contains "party" || last.Contains "heroes") drafts)
    printfn "  scene words %.1f  endings %.2f  question mark %.0f%%" (mean (scenes |> List.map (_.Question >> words >> float))) (mean (scenes |> List.map (_.Endings >> List.length >> float))) (share (fun (scene: Plot.Scene) -> scene.Question.TrimEnd().EndsWith "?") scenes)
