// #183 offline: what the name match and the cast question would score combined, from saved runs (no model).
// dotnet fsi spikes/cast-combine-183/combine.fsx <ask run> <base run>   (run folders under evals/runs)
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
let runFile run = Path.Combine(root, "evals", "runs", run, "outcomes.jsonl")

let readOutcomes run =
    File.ReadAllLines(runFile run)
    |> Array.toList
    |> List.map (fun line -> Json.deserialize<PictureCast.Outcome> line |> Result.defaultWith failwith)

let askRun, baseRun = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let asked = readOutcomes askRun
let named = readOutcomes baseRun |> List.map (fun outcome -> outcome.Key, outcome) |> Map.ofList

let items = PictureCast.load (Path.Combine(root, "evals", "labelled", "cast.json"))
let stories = PictureCast.stories root items |> Result.defaultWith failwith

let cases =
    items
    |> List.map (PictureCast.case stories >> Result.defaultWith failwith)
    |> List.map (fun case -> PictureCast.key case.Item, case)
    |> Map.ofList

/// The people outside the party a saved cast holds.
let chosenIn (case: PictureCast.Case) (cast: string list) =
    case.Outside |> List.map _.Id |> List.filter (fun id -> List.contains (Id.character id) cast)

let score (case: PictureCast.Case) chosen =
    PictureCast.outcome
        case
        1
        { Cast = Illustrate.cast case.World case.Shot (Some chosen)
          Asked = false
          Answered = true
          Seconds = 0.0 }

type Rule = { Name: string; Pick: CharacterId list -> CharacterId list -> PictureCast.Case -> CharacterId list }

let agreed (byName: CharacterId list) (byQuestion: CharacterId list) = byName |> List.filter (fun id -> List.contains id byQuestion)
let either (byName: CharacterId list) (byQuestion: CharacterId list) = byName @ byQuestion |> List.distinct

/// A perfect tiebreaker: where the two disagree on a person, the label (Either: leave them out).
let oracle (byName: CharacterId list) (byQuestion: CharacterId list) (case: PictureCast.Case) =
    let disputed = either byName byQuestion |> List.filter (fun id -> not (List.contains id (agreed byName byQuestion)))
    agreed byName byQuestion @ (disputed |> List.filter (fun id -> List.contains id (PictureCast.shown case.Item)))

let rules =
    [ { Name = "name match (as run)"; Pick = fun byName _ _ -> byName }
      { Name = "question (as run)"; Pick = fun _ byQuestion _ -> byQuestion }
      { Name = "1 intersection"; Pick = fun byName byQuestion _ -> agreed byName byQuestion }
      { Name = "2 union"; Pick = fun byName byQuestion _ -> either byName byQuestion }
      { Name = "3 agree, else question"; Pick = fun _ byQuestion _ -> byQuestion }
      { Name = "4 agree, else name"; Pick = fun byName _ _ -> byName }
      { Name = "perfect tiebreaker (bound)"; Pick = oracle } ]

for repeat in asked |> List.map _.Repeat |> List.distinct do
    printfn "== question repeat %d" repeat

    let pages =
        asked
        |> List.filter (fun outcome -> outcome.Repeat = repeat)
        |> List.map (fun outcome ->
            let case = cases[outcome.Key]
            case, chosenIn case named[outcome.Key].Cast, chosenIn case outcome.Cast)

    printfn "| rule | natural right | missed | wrong | errors | traps right | trap errors |"
    printfn "|---|---|---|---|---|---|---|"

    for rule in rules do
        let outcomes = pages |> List.map (fun (case, byName, byQuestion) -> score case (rule.Pick byName byQuestion case))
        let natural = outcomes |> List.filter (_.Trap >> not) |> PictureCast.tally
        let traps = outcomes |> List.filter _.Trap |> PictureCast.tally
        printfn "| %s | %d/%d | %d | %d | %d | %d/%d | %d |" rule.Name natural.Right natural.Items natural.Missed natural.Wrong natural.Errors traps.Right traps.Items traps.Errors

    let disputes =
        [ for case, byName, byQuestion in pages do
              for id in either byName byQuestion do
                  if not (List.contains id (agreed byName byQuestion)) then
                      let label =
                          if List.contains id (PictureCast.shown case.Item) then "Shown"
                          elif List.contains id (PictureCast.absent case.Item) then "Absent"
                          else "Either"
                      let side = if List.contains id byName then "name yes, question no" else "question yes, name no"
                      yield PictureCast.key case.Item, Id.character id, side, label, case.Shot ]

    let disputedPages = disputes |> List.map (fun (key, _, _, _, _) -> key) |> List.distinct
    let isTrap (key: string) = key.EndsWith " trap"
    printfn "disagreements: %d people on %d pages (natural %d pages, traps %d pages); outside-party people asked in all: %d on %d pages"
        disputes.Length disputedPages.Length (disputedPages |> List.filter (isTrap >> not) |> List.length) (disputedPages |> List.filter isTrap |> List.length)
        (pages |> List.sumBy (fun (case, _, _) -> case.Outside.Length)) (pages |> List.filter (fun (case, _, _) -> not case.Outside.IsEmpty) |> List.length)
    for key, id, side, label, shot in disputes do
        printfn "  %s | %s | %s | label %s | %s" key id side label shot

    let full = pages |> List.filter (fun (case, byName, byQuestion) -> (Illustrate.cast case.World case.Shot (Some (either byName byQuestion))).Length = Illustrate.maxCast)
    printfn "pages where the union fills all %d places (a chosen person could be cut): %d: %s" Illustrate.maxCast full.Length (full |> List.map (fun (case, _, _) -> PictureCast.key case.Item + " outside " + string case.Outside.Length) |> String.concat "; ")
