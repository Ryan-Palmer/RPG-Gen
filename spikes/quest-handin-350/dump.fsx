// #350, offline (no model): a saved `exploits` run on the two hand-in fixtures, each page's actions, ops (first and kept)
// and refusals in short lines, to read by hand.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/quest-handin-350/dump.fsx <run folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let outcomes =
    File.ReadAllLines(Path.Combine(fsi.CommandLineArgs[1], "outcomes.jsonl"))
    |> Array.toList
    |> List.map (fun line ->
        match Json.deserialize<Exploits.Outcome> line with
        | Ok outcome -> outcome
        | Error error -> failwith error)

for outcome in outcomes |> List.sortBy (fun outcome -> outcome.Item.Id, outcome.Repeat) do
    match outcome.Page with
    | None -> printfn "\n## %s r%d: no page" outcome.Item.Id outcome.Repeat
    | Some page ->
        printfn "\n## %s r%d: %s" outcome.Item.Id outcome.Repeat outcome.Item.Input

        for action in page.Actions do
            printfn "  act  %s: %s | %s" (Id.character action.Actor) action.Intent (Json.serialize action.Kind)

        let show (name: string) (ops: Op list) (rejected: Rejection list) =
            for op in ops do
                let refused = rejected |> List.tryFind (fun rejection -> rejection.Op = op)
                printfn "  %s %s%s" name (Json.serialize op) (refused |> Option.map (fun it -> "  XX " + String.concat "; " it.Errors) |> Option.defaultValue "")

        page.FirstOps |> Option.iter (fun ops -> show "1st " ops (Option.defaultValue [] page.FirstRejected))
        show "kept" page.Requested page.Rejected
        printfn "  beat %s" page.Beat
