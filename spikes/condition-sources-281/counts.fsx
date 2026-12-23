/// Conditions given by ops since a date: heroes and others, on calm and round pages, by name; code's own beside them.
///   dotnet fsi spikes/condition-sources-281/counts.fsx 20261211
#load "pages.fsx"

open RPGGen.Core
open Pages

let since = fsi.CommandLineArgs[1]
let turns = load (fun name -> name >= since)
let stories = turns |> List.distinctBy (fun turn -> turn.Run, turn.Scenario, turn.Seed)
printfn "%d runs, %d stories, %d turn pages, %d of them rounds" (turns |> List.distinctBy _.Run).Length stories.Length turns.Length (turns |> List.filter _.Page.Round.IsSome).Length

let table title rows =
    printfn "\n%s: %d" title (List.length rows)
    rows |> List.countBy id |> List.sortByDescending snd |> List.iter (fun (name, count) -> printfn "  %-16s %d" (string name) count)

for hero in [ true; false ] do
    for round in [ false; true ] do
        turns
        |> List.filter (fun turn -> turn.Page.Round.IsSome = round)
        |> List.collect (fun turn -> given turn |> List.filter (fun (who, _, _) -> isHero turn who = hero) |> List.map (fun (_, condition, _) -> condition))
        |> table $"""{if hero then "heroes" else "others"}, {if round then "round" else "calm"} pages, by ops"""

// Code's own: a ConditionAdded on the page that no accepted op names.
turns
|> List.collect (fun turn ->
    let ops = given turn |> List.map (fun (who, condition, _) -> who, condition)

    Evolve.pageEvents turn.Page
    |> List.choose (function
        | ConditionAdded(who, condition, _) when isHero turn who && not (List.contains (who, condition) ops) -> Some condition
        | _ -> None))
|> table "heroes, code's own events (or an op that added time)"
