// #548: the page of the ticket as it was planned and played, and how the join questions meet a fight and a foe who has yielded. No model.
//   dotnet fsi spikes/give-up-548/hostile.fsx <joins.tsv>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let rows = File.ReadAllLines fsi.CommandLineArgs[1] |> Array.map _.Split('\t') |> List.ofArray
let root = "I:/Repos/RPGGen/evals/runs"

let turns =
    rows
    |> List.map (fun row -> row[4])
    |> List.distinct
    |> List.collect (fun run ->
        match RPGGen.Eval.StoryJudge.readStories $"{root}/{run}" with
        | Ok stories ->
            stories
            |> List.collect (fun story ->
                Saved.turns (run, story)
                |> List.map (fun turn -> (run, $"{story.Scenario}-s{story.Seed}", $"p{turn.Page.Number}"), turn))
        | Error _ -> [])
    |> Map.ofList

let asked = rows |> List.choose (fun row -> turns.TryFind(row[4], row[5], row[6]) |> Option.map (fun turn -> row, turn))
printfn $"{asked.Length} of {rows.Length} with their page"
printfn $"in a fight before the page: {asked |> List.filter (fun (_, turn) -> turn.Before.Combat.IsSome) |> List.length}"

let onceHostile (turn: Saved.Turn) (name: string) =
    let person = turn.Before.Characters.Values |> Seq.tryFind (fun person -> person.Name = name)

    person
    |> Option.exists (fun person ->
        person.Attitude <> Hostile
        && turn.Earlier
           |> List.collect Evolve.pageEvents
           |> List.exists (function
               | AttitudeChanged(who, Hostile) -> who = person.Id
               | CharacterCreated made -> made.Id = person.Id && made.Attitude = Hostile
               | _ -> false))

let yielded = asked |> List.filter (fun (row, turn) -> onceHostile turn row[7])
printfn $"of people once hostile, no longer: {yielded.Length}"
for row, _ in yielded |> List.filter (fun (row, _) -> row[0] <> "NO") do printfn $"   {row[0]} {row[9]}"

for row, turn in asked |> List.filter (fun (row, _) -> row[0] = "YES") do
    let plan = turn.Page.Interpreted |> Option.map (fun trace -> trace.Answer |> List.map (fun action -> $"{action.Kind}: {action.Intent}"))
    let rusk = turn.After.Characters.Values |> Seq.find (fun person -> person.Name = row[7])
    if row[1] = "Hostile" then
        printfn $"{row[4]} {row[6]} {row[9]}\n planned: %A{plan}\n played: %A{turn.Page.Actions}\n rolls: %A{turn.Page.Rolls}\n after: {rusk.Attitude}\n{turn.Page.Narration}"
