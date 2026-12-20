// #247 bare-name fix, offline: which saved answers this build's named-target check (a bare word of a known person's
// name counts as a mention, on the players' view) newly refuses. No model.
//  - Interpreter runs (outcomes.jsonl of Labelled.Outcome): each saved answer's actions through `Labelled.recheck`;
//    an action not Impossible before and refused now with "there is no ... here" is listed, with whether its label is
//    `refuse` (a refusal the label wants) or not (a new false refusal).
//  - Fight-orders runs (FightOrders.Outcome): `FightOrders.recheck`; an answer that becomes impossible.
//  - Story runs (pages.jsonl): `Targets.refusal` over each turn page's view, as replay.fsx's "fix 1" count.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/interpreter-view-247/bare-names.fsx <runs folder> [<story run> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = fsi.CommandLineArgs[1]

let lines (path: string) =
    File.ReadAllLines path |> Array.filter (fun line -> line.Trim() <> "") |> Array.toList

let refusedNow (action: PlannedAction) = action.Kind.IsImpossible

let interpreterRun (folder: string) =
    let outcomes =
        lines (Path.Combine(folder, "outcomes.jsonl"))
        |> List.choose (fun line ->
            match Json.deserialize<Labelled.Outcome> line with
            | Ok outcome when outcome.Error.IsNone -> Some outcome
            | _ -> None)

    [ for outcome in outcomes do
          match (try Some(Fixtures.world outcome.Item.Fixture) with _ -> None) with
          | None -> ()
          | Some world ->
              let after = Labelled.recheck [] world outcome.Item.Input outcome.Actions

              for before, now in List.zip outcome.Actions after do
                  match now.Kind with
                  | Impossible reason when not before.Kind.IsImpossible && reason.StartsWith "there is no" ->
                      yield outcome.Item.Label, outcome.Item.Input, reason
                  | _ -> () ]

let fightRun (folder: string) =
    let outcomes =
        lines (Path.Combine(folder, "outcomes.jsonl"))
        |> List.choose (fun line ->
            match Json.deserialize<FightOrders.Outcome> line with
            | Ok outcome when outcome.Error.IsNone && not outcome.Answers.IsEmpty -> Some outcome
            | _ -> None)

    [ for outcome in outcomes do
          match (try Some(FightOrders.recheck outcome.Item outcome.Answers) with _ -> None) with
          | None -> ()
          | Some after ->
              for before, now in List.zip outcome.Answers after do
                  if before.Kind <> "impossible" && now.Kind = "impossible" then
                      yield String.concat "," outcome.Item.Labels, outcome.Item.Input, now.Member ]

let storyRun (folder: string) =
    match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
    | Error _ -> []
    | Ok stories ->
        [ for scenario, seed, pages in stories do
              for index, page in List.indexed pages do
                  if index > 0 && page.Round.IsNone then
                      let before = pages |> List.take index
                      let world = Evolve.ofPages before
                      let view = Interpret.view world before

                      for action in page.Actions do
                          match action.Kind with
                          | Attack(target, _)
                          | Contest(SkillCheck Athletics, target, _) ->
                              match Targets.refusal view.Seen.World view.Slice page.Input target with
                              | Some reason -> yield $"{scenario}/{seed} p{page.Number}", page.Input, reason
                              | None -> ()
                          | _ -> () ]

let folders = Directory.GetDirectories root |> Array.sort |> Array.toList

let kindOf (folder: string) =
    let outcomes = Path.Combine(folder, "outcomes.jsonl")

    if File.Exists(Path.Combine(folder, "pages.jsonl")) then
        "story"
    elif File.Exists outcomes then
        match lines outcomes with
        | first :: _ when first.Contains "\"Answers\"" -> "fight"
        | first :: _ when first.Contains "\"Actions\"" && first.Contains "\"Label\"" -> "interpreter"
        | _ -> "other"
    else
        "other"

let runs =
    folders
    |> List.map (fun folder -> folder, kindOf folder)
    |> List.filter (fun (_, kind) -> kind <> "other")

let interpreterHits =
    runs
    |> List.filter (fun (_, kind) -> kind = "interpreter")
    |> List.collect (fun (folder, _) ->
        try interpreterRun folder |> List.map (fun hit -> Path.GetFileName folder, hit) with _ -> [])

let fightHits =
    runs
    |> List.filter (fun (_, kind) -> kind = "fight")
    |> List.collect (fun (folder, _) ->
        try fightRun folder |> List.map (fun hit -> Path.GetFileName folder, hit) with _ -> [])

// Story runs are slow to replay: only the ones named after the runs folder.
let storyFolders = fsi.CommandLineArgs |> Array.skip 2 |> Array.map (fun name -> Path.Combine(root, name)) |> Array.toList

let storyHits =
    storyFolders
    |> List.collect (fun folder ->
        try storyRun folder |> List.map (fun hit -> Path.GetFileName folder, hit) with _ -> [])

let count kind = runs |> List.filter (fun (_, k) -> k = kind) |> List.length

printfn "runs: %d interpreter, %d fight orders, %d story" (count "interpreter") (count "fight") storyFolders.Length

printfn "Interpreter answers newly refused: %d (%d where the label is refuse)" interpreterHits.Length (interpreterHits |> List.filter (fun (_, (label, _, _)) -> label = "refuse") |> List.length)

for run, (label, input, reason) in interpreterHits do
    printfn "  %s [%s] %s -> %s" run label input reason

printfn "fight orders newly impossible: %d" fightHits.Length

for run, (labels, input, who) in fightHits do
    printfn "  %s [%s] %s -> %s" run labels input who

printfn "story turn pages with a refused stored attack: %d" storyHits.Length

for run, (where, input, reason) in storyHits do
    printfn "  %s %s: %s -> %s" run where input reason
