// The pages to read at a phase gate (docs/PROGRESS.md, heldout gate 9 Dec): offline, no model calls.
// Lists every page of a saved story run that has a refusal, a roll-check demotion, a quest op or a rest, with the
// player's input, the actions, the quest ops, the beat and the summary, so each one can be read and judged.
// Run: dotnet fsi spikes/phase1/gate_pages.fsx <run folder> [refusals|demotions|quests|rests]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval.Runner

let folder = fsi.CommandLineArgs |> Array.item 1
let only = fsi.CommandLineArgs |> Array.tryItem 2

let pages =
    File.ReadLines(Path.Combine(folder, "pages.jsonl"))
    |> Seq.filter (fun line -> line.Trim() <> "")
    |> Seq.map (fun line ->
        match Json.deserialize<SavedPage> line with
        | Ok saved -> saved
        | Error error -> failwith error)
    |> Seq.filter (fun saved -> saved.Page.Number > 0)
    |> Seq.toList

let refusals (page: Page) =
    page.Rolls
    |> List.choose (function
        | Refused(actor, reason) -> Some $"{Id.character actor}: {reason}"
        | _ -> None)

let demotions (page: Page) =
    page.Actions
    |> List.choose (fun action ->
        match action.Kind with
        | NoRoll reason when reason.StartsWith "ordinary, no roll needed (p " -> Some $"{action.Intent} -- {reason}"
        | _ -> None)

let quests (page: Page) =
    page.Requested
    |> List.choose (function
        | StartQuest(title, goal) -> Some $"START {title}: {goal}"
        | UpdateQuest(quest, note) -> Some $"UPDATE {quest}: {note}"
        | CompleteQuest(quest, outcome) -> Some $"COMPLETE {quest}: {outcome}"
        | FailQuest(quest, outcome) -> Some $"FAIL {quest}: {outcome}"
        | _ -> None)

let rests (page: Page) =
    page.Actions
    |> List.choose (fun action ->
        match action.Kind with
        | TakeRest kind -> Some $"{action.Intent} -- {kind}"
        | _ -> None)

let kinds =
    [ "refusals", refusals; "demotions", demotions; "quests", quests; "rests", rests ]
    |> List.filter (fun (name, _) -> only |> Option.forall ((=) name))

let report =
    pages
    |> List.collect (fun saved ->
        let found =
            kinds
            |> List.choose (fun (name, find) ->
                match find saved.Page with
                | [] -> None
                | lines -> Some(name, lines))
        if found.IsEmpty then
            []
        else
            [ yield $"== {saved.Scenario} s{saved.Seed} p{saved.Page.Number}: {saved.Page.Input}"
              for name, lines in found do
                  for line in lines do
                      yield $"   [{name}] {line}"
              yield $"   beat: {saved.Page.Beat}"
              yield $"   summary: {saved.Page.Summary}" ])

report |> List.iter (printfn "%s")

for name, find in kinds do
    let count = pages |> List.sumBy (_.Page >> find >> List.length)
    let pageCount = pages |> List.filter (_.Page >> find >> List.isEmpty >> not) |> List.length
    printfn $"{name}: {count} on {pageCount} of {pages.Length} pages"
