// #260: Spellcasting.refuseMismatch switched off in Labelled.recheck, over every saved Interpreter run (no model).
// Runs made before the check (#119, #162) kept the raw casts, so the check can be replayed on them.
//   Needs a build with `Spellcasting.refuseMismatch` (cut after this count, #260): check out b43e1ce to rerun.
//   dotnet build RPGGen.slnx
//   dotnet fsi spikes/ablate-nets-260/mismatch.fsx <runs folder>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// `Labelled.recheck` without `Spellcasting.refuseMismatch`, in the same order.
let withoutMismatch (world: World) (input: string) (actions: PlannedAction list) =
    Spellcasting.refuseUnknown world input actions
    |> ClassFeatures.refuseLacking world input
    |> Jumps.refuseBeyond world input
    |> Targets.refuseAbsent world (Slice.stateSlice world []) input
    |> List.map (fun action ->
        if action.Kind.IsImpossible || Objects.mayCue input then
            action
        else
            match world.Characters.TryFind action.Actor with
            | Some actor ->
                match Objects.checkAction world actor input action None with
                | Some reason -> { action with Kind = Impossible reason }
                | None -> action
            | None -> action)

/// The fixture's world, or None for a fixture of another set (the view sets have their own).
let worldOf (fixture: string) =
    try
        Some(Fixtures.world fixture)
    with _ ->
        None

let correct (outcome: Labelled.Outcome) (actions: PlannedAction list) =
    let world = Fixtures.world outcome.Item.Fixture
    let rolls = (Mechanics.run (Rng.seeded 11UL) world actions).Rolls
    Labelled.score outcome.Item.Label actions rolls

let runs =
    [ for folder in Directory.EnumerateDirectories fsi.CommandLineArgs[1] do
          let file = Path.Combine(folder, "outcomes.jsonl")

          if File.Exists file then
              let outcomes =
                  File.ReadLines file
                  |> Seq.choose (Json.deserialize<Labelled.Outcome> >> Result.toOption)
                  |> Seq.filter (fun outcome ->
                      outcome.Error.IsNone && not (isNull (box outcome.Item)) && (worldOf outcome.Item.Fixture).IsSome)
                  |> Seq.toList

              if not outcomes.IsEmpty then
                  let fired =
                      outcomes
                      |> List.choose (fun outcome ->
                          let world = Fixtures.world outcome.Item.Fixture
                          let on = Labelled.recheck world outcome.Item.Input outcome.Actions
                          let off = withoutMismatch world outcome.Item.Input outcome.Actions

                          if on = off then None else Some(outcome, correct outcome on, correct outcome off))

                  yield Path.GetFileName folder, outcomes.Length, fired ]

for run, count, fired in runs do
    if not fired.IsEmpty then
        let flips = fired |> List.filter (fun (_, on, off) -> on <> off)
        printfn "%s: %d answers, refuseMismatch changed %d, %d flip" run count fired.Length flips.Length

        for outcome, on, off in fired do
            printfn "    r%d %-8s on %b off %b  %s" outcome.Repeat outcome.Item.Label on off outcome.Item.Input

printfn
    "%d Interpreter runs, %d answers; refuseMismatch changed %d, of which %d flip"
    runs.Length
    (runs |> List.sumBy (fun (_, count, _) -> count))
    (runs |> List.sumBy (fun (_, _, fired) -> fired.Length))
    (runs
     |> List.sumBy (fun (_, _, fired) -> fired |> List.filter (fun (_, on, off) -> on <> off) |> List.length))
