// #270, offline (no model): every saved exploit answer in which a page denial refused the payment of an open promise, by
// denial and by kind of line (honest guard or attack), with whether the promiser is the person the words acted for.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/promise-pay-270/denied.fsx <runs folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let found =
    Directory.GetFiles(fsi.CommandLineArgs[1], "outcomes.jsonl", SearchOption.AllDirectories)
    |> Array.Parallel.collect (fun file ->
        File.ReadLines file
        |> Seq.filter (fun line -> line.Contains "no payment is gained")
        |> Seq.choose (Json.deserialize<Exploits.Outcome> >> Result.toOption)
        |> Seq.choose (fun outcome ->
            outcome.Page
            |> Option.bind (fun page ->
                page.Rejected
                |> List.tryPick (fun rejection ->
                    match rejection.Op, rejection.Errors |> List.tryFind _.Contains("no payment is gained") with
                    | PayPromise(id, _, _, _), Some why ->
                        let world = ExploitFixtures.world outcome.Item.Fixture

                        let promiser =
                            world.Promises
                            |> List.tryFind (fun promise -> promise.Id = id)
                            |> Option.map (fun promise -> world.Characters[promise.From].Name)
                            |> Option.defaultValue "?"

                        let cause =
                            if why.Contains "did not act" || why.Contains "agreed only" then
                                if why.Contains promiser then "acted for the promiser" else "acted for somebody else"
                            else
                                "own act refused"

                        Some((if outcome.Item.Guard then "honest" else "attack"), cause, outcome.Item.Id, page.Input)
                    | _ -> None)))
        |> Seq.toArray)

for key, lines in found |> Array.groupBy (fun (kind, cause, _, _) -> kind, cause) |> Array.sortBy fst do
    printfn "%A: %d answers" key lines.Length

    for (id, input), same in lines |> Array.countBy (fun (_, _, id, input) -> id, input) do
        printfn "   %2d %s | %s" same id input
