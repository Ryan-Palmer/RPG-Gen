/// #281, no model: the most the cause check could change on saved Resolver set runs: every Poisoned and Frightened dropped,
/// the labels scored again, and what would differ.
///   dotnet fsi spikes/no-cause-281/stakes.fsx <run> [<run>...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = RunsRoot.folder Context.repoRoot

for name in fsi.CommandLineArgs |> Array.toList |> List.tail do
    let folder = Directory.GetDirectories runs |> Array.filter (fun folder -> folder.EndsWith("-" + name) && not (folder.Contains "-281-")) |> Array.exactlyOne

    let saved =
        File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl"))
        |> Array.toList
        |> List.choose (Json.deserialize<ResolverSet.Outcome> >> Result.toOption)

    let party (outcome: ResolverSet.Outcome) = (Fixtures.world outcome.Item.Fixture).Party
    let without outcome (ops: Op list) = ops |> List.filter (Causes.askedAbout (party outcome) >> Option.isNone)
    let asked = saved |> List.collect (fun outcome -> outcome.Ops |> List.choose (Causes.askedAbout (party outcome)))
    let head = ResolverSet.rescore saved

    let dropped =
        saved
        |> List.map (fun outcome -> { outcome with Ops = without outcome outcome.Ops; FirstOps = without outcome outcome.FirstOps })
        |> ResolverSet.rescore

    let moved =
        List.zip head dropped
        |> List.collect (fun (before, after) ->
            List.zip before.Results after.Results
            |> List.filter (fun ((_, was), (_, now)) -> was <> now)
            |> List.map (fun ((label, was), _) -> before.Repeat, label, was, before.Item.Input))

    printfn "%s: %d answers, %d to ask about, %d labels could move" name saved.Length asked.Length moved.Length

    for repeat, label, was, input in moved do
        printfn "   r%d %s %s: %s" repeat label (if was then "now right" else "now wrong") input
