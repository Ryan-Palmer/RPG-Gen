// #180 offline bound: saved labelled Interpreter answers (outcomes.jsonl of head runs) replayed through
// AttackChoice.settle with every target answer the question could give, scored with this build's rules (Mechanics.run,
// seed 11, as `labelled`) and Labelled.score. The weapon answer is the Interpreter's own, so only the target moves.
// Reports (1) answers whose score changes when the question answers NOBODY on every attack (the mark: none), and
// (2) per answer, the offered ids that would change its score: the items to read in the live compare.
// Build first (`dotnet build RPGGen.slnx`), then: dotnet fsi bound.fsx <run folder> [...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let scored (world: World) (label: string) (actions: PlannedAction list) =
    Labelled.score label actions (Mechanics.run (Rng.seeded 11UL) world actions).Rolls

/// Every attack the question is asked about, answered with `target`; the weapon answer is the Interpreter's. Then the
/// named-target check again, as `Pipeline.interpret` does after the question (on the slice the labelled run sends).
let answered (world: World) (input: string) (target: string) (actions: PlannedAction list) =
    actions
    |> List.map (fun action ->
        match action.Kind with
        | Attack(_, weapon) when AttackChoice.asks world action ->
            AttackChoice.settle world action target (weapon |> Option.map Id.item |> Option.defaultValue "")
        | _ -> action)
    |> Targets.refuseAbsent world (Prompts.stateSlice world []) input

for run in fsi.CommandLineArgs |> Array.skip 1 do
    let outcomes =
        File.ReadAllLines(Path.Combine(run, "outcomes.jsonl"))
        |> Array.filter ((<>) "")
        |> Array.map (fun line ->
            match Json.deserialize<Labelled.Outcome> line with
            | Ok outcome -> outcome
            | Error error -> failwithf "%s: %s" run error)
        |> Array.toList
        |> List.filter (fun outcome -> outcome.Error.IsNone)

    let asked =
        outcomes
        |> List.filter (fun outcome ->
            let world = Fixtures.world outcome.Item.Fixture
            outcome.Actions |> List.exists (AttackChoice.asks world))

    let nobodyFlips =
        asked
        |> List.filter (fun outcome ->
            let world = Fixtures.world outcome.Item.Fixture
            let before = scored world outcome.Item.Label outcome.Actions
            scored world outcome.Item.Label (answered world outcome.Item.Input AttackChoice.Nobody outcome.Actions) <> before)

    printfn
        "== %s: %d answers, %d with a party attack; NOBODY on every attack changes %d scores"
        (Path.GetFileName(run.TrimEnd('/', '\\')))
        outcomes.Length
        asked.Length
        nobodyFlips.Length

    for outcome in nobodyFlips do
        printfn "  NOBODY flips r%d %s | %s" outcome.Repeat outcome.Item.Label outcome.Item.Input

    for outcome in asked do
        let world = Fixtures.world outcome.Item.Fixture
        let before = scored world outcome.Item.Label outcome.Actions

        let actor =
            outcome.Actions |> List.find (AttackChoice.asks world) |> _.Actor |> fun id -> world.Characters[id]

        let flips =
            AttackChoice.offeredTargets world actor
            |> List.map (_.Id >> Id.character)
            |> List.filter (fun target -> scored world outcome.Item.Label (answered world outcome.Item.Input target outcome.Actions) <> before)

        let attacks =
            outcome.Actions
            |> List.choose (fun action ->
                match action.Kind with
                | Attack(target, _) -> Some(Id.character target)
                | _ -> None)
            |> String.concat ","

        printfn
            "  %s r%d %-26s Interpreter -> %-14s %s | %s"
            (if before then "ok  " else "MISS")
            outcome.Repeat
            outcome.Item.Label
            attacks
            (if flips.IsEmpty then "no answer flips it" else $"""flips on: {String.concat ", " flips}""")
            outcome.Item.Input
