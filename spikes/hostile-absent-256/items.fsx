// #256: a labelled run's items, each with how many repeats were right, what the Interpreter first wrote and how often
// the named-target check (refuseAbsent, either run) fired. No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/hostile-absent-256/items.fsx <run folder> [...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let kindName (kind: ActionKind) =
    match kind with
    | Check(_, check, _, _, _) -> $"check {check}"
    | Contest(check, _, _) -> $"contest {check}"
    | Attack _ -> "attack"
    | NoRoll _ -> "noroll"
    | Impossible _ -> "impossible"
    | other -> (sprintf "%A" other).Split(' ')[0]

for folder in fsi.CommandLineArgs |> Array.skip 1 do
    let outcomes =
        File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl"))
        |> Array.filter (fun line -> line.Trim() <> "")
        |> Array.choose (fun line ->
            match Json.deserialize<Labelled.Outcome> line with
            | Ok outcome -> Some outcome
            | Error _ -> None)
        |> List.ofArray

    printfn "== %s" (Path.GetFileName folder)

    for item, group in outcomes |> List.groupBy _.Item do
        let right = group |> List.filter _.Correct |> List.length

        let fired =
            group
            |> List.sumBy (fun outcome ->
                outcome.Interpreted
                |> Option.map (fun trace ->
                    trace.Guards
                    |> List.filter (fun verdict -> verdict.Guard.StartsWith "refuseAbsent")
                    |> List.sumBy _.Fired)
                |> Option.defaultValue 0)

        let written =
            group
            |> List.collect (fun outcome ->
                outcome.Interpreted
                |> Option.map (fun trace -> trace.Answer |> List.map (_.Kind >> kindName))
                |> Option.defaultValue [ "error" ])
            |> List.countBy id
            |> List.map (fun (kind, count) -> $"{kind} x{count}")
            |> String.concat ", "

        printfn "%d/%d fired %d [%s] %s | %s" right group.Length fired item.Label item.Input written
