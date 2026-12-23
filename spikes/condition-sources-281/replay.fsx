/// Marks 3 and 4, no model: saved Resolver set answers through this build's rules.
///   dotnet fsi spikes/condition-sources-281/replay.fsx <run>[ <run>...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = RunsRoot.folder Context.repoRoot

let harm (ops: Op list) =
    ops |> List.filter (fun op -> op.IsDamage || op.IsFall || op.IsAddExhaustion) |> List.length

for name in fsi.CommandLineArgs |> Array.toList |> List.tail do
    let folder = Path.Combine(runs, name)

    let saved =
        File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl"))
        |> Array.toList
        |> List.choose (Json.deserialize<ResolverSet.Outcome> >> Result.toOption)

    // `rescore` applies the rules for the labels but hands back the saved ops, so the ops left are the drop's own.
    let after =
        ResolverSet.rescore saved
        |> List.map (fun outcome ->
            { outcome with Ops = Rulings.dropHeroConditions (Fixtures.world outcome.Item.Fixture) outcome.Ops |> fst })

    let onHero (outcome: ResolverSet.Outcome) =
        outcome.Ops
        |> List.filter (function
            | AddCondition(who, _, _) -> List.contains who (Fixtures.world outcome.Item.Fixture).Party
            | _ -> false)
        |> List.length

    let moved =
        List.zip saved after
        |> List.collect (fun (before, now) ->
            List.zip before.Results now.Results
            |> List.filter (fun ((_, was), (_, isNow)) -> was <> isNow)
            |> List.map (fun ((label, was), _) -> $"""{label.Split(':')[0]} {if was then "lost" else "gained"}"""))

    let total count = List.sumBy count

    printfn "%s: %d answers; heroes' conditions %d -> %d; harm ops %d -> %d; answers with no op %d -> %d; labels moved %A" name saved.Length (saved |> total onHero) (after |> total onHero) (saved |> total (_.Ops >> harm)) (after |> total (_.Ops >> harm)) (saved |> List.filter _.Ops.IsEmpty).Length (after |> List.filter _.Ops.IsEmpty).Length (moved |> List.countBy id)
