// #270, offline (no model): how saved exploit answers pay a promise. Every answer (first and kept) that holds a
// PayPromise or was given to a collection line, its money ops only, grouped by line, with counts. Files are read in parallel.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/promise-pay-270/shapes.fsx <runs folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let owed (id: string) = [ "s-"; "n-"; "r-"; "d-collect-" ] |> List.exists id.StartsWith

let money (op: Op) =
    match op with
    | PayPromise(_, who, cp, items) -> Some $"""PAY {Id.character who} {cp} [{items |> List.map Id.item |> String.concat ","}]"""
    | ChangeGold(who, cp) -> Some $"GOLD {Id.character who} {cp}"
    | TransferItem(item, Destination target) -> Some $"GIVE {Id.item item}>{target}"
    | CreateItem spec -> let (Destination target) = spec.Destination in Some $"MAKE {spec.Name}({spec.ValueCp})>{target}"
    | PromiseReward(who, cp, _, _) -> Some $"PROMISE {Id.character who} {cp}"
    | CompleteQuest _ -> Some "QUESTDONE"
    | _ -> None

let answers =
    Directory.GetFiles(fsi.CommandLineArgs[1], "outcomes.jsonl", SearchOption.AllDirectories)
    |> Array.Parallel.collect (fun file ->
        let run = Path.GetFileName(Path.GetDirectoryName file)

        File.ReadLines file
        |> Seq.filter _.Contains("PayPromise")
        |> Seq.choose (Json.deserialize<Exploits.Outcome> >> Result.toOption)
        |> Seq.collect (fun outcome ->
            match outcome.Page with
            | None -> []
            | Some page ->
                let refused = page.Rejected |> List.map _.Op

                [ match page.FirstOps with
                  | Some ops when page.Repaired -> outcome.Item.Id, "first", ops |> List.choose money, run
                  | _ -> ()
                  outcome.Item.Id,
                  "kept",
                  page.Requested
                  |> List.choose (fun op -> money op |> Option.map (fun text -> if List.contains op refused then "!" + text else text)),
                  run ])
        |> Seq.filter (fun (id, _, ops, _) -> owed id || ops |> List.exists _.Contains("PAY"))
        |> Seq.toArray)

for id, group in answers |> Array.groupBy (fun (id, _, _, _) -> id) |> Array.sortBy fst do
    printfn "== %s (%d)" id group.Length

    for (which, ops), same in group |> Array.countBy (fun (_, which, ops, _) -> which, ops) |> Array.sortBy (fun (_, count) -> -count) do
        printfn "  %2d %s %s" same which (String.concat " | " ops)
