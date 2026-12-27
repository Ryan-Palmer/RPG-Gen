// #492's second try, marks 3 and 4: what the last page of each scenario did. No model. Prints ids and results, no story text.
// Usage: dotnet fsi spikes/guard-speaks-492/pages.fsx <run folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let run = fsi.CommandLineArgs[1]

match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
| Error error -> failwith error
| Ok stories ->
    for scenario, _, pages in stories |> List.sortBy (fun (scenario, _, _) -> scenario) do
        let page = List.last pages
        let before = pages |> List.filter (fun earlier -> earlier.Number < page.Number)
        let stage = (Evolve.ofPages before).Notebook.Danger |> Option.map _.Stage
        let isDue = Dangers.strikes before (Evolve.ofPages before) [] []
        let party = (Evolve.ofPages before).Party
        let own = page.Actions |> List.filter (fun action -> List.contains action.Actor party)

        let kind (action: PlannedAction) =
            match action.Kind with
            | NoRoll reason when reason = Dangers.ObeyedReason -> "ANSWER"
            | NoRoll reason when reason = AttackChoice.NoBlowReason -> "NoBlow"
            | Check(_, SkillCheck skill, _, _, _) -> $"{skill}"
            | kind -> (string kind).Split([| ' '; '\n' |])[0]

        let fight = page.Events |> List.exists _.IsFightBegan || page.Round.IsSome
        printfn $"""{scenario} p{page.Number} due {isDue} fight {fight} acts {own |> List.map kind |> String.concat ","} before %A{stage} after %A{page.Plotted |> Option.bind _.Danger |> Option.map _.Stage}"""
