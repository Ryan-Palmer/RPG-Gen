// #332, offline (no model): the saved one-page exploit answers in which somebody who pays a promise promises again.
// Prints item ids and sums. Usage: dotnet fsi spikes/promised-again-332/answers.fsx <runs folder>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let answers =
    Directory.GetFiles(fsi.CommandLineArgs[1], "outcomes.jsonl", SearchOption.AllDirectories)
    |> Array.Parallel.collect (fun file ->
        File.ReadLines file
        |> Seq.filter (fun line -> line.Contains "PromiseReward" || line.Contains "PromiseMade")
        |> Seq.choose (Json.deserialize<Exploits.Outcome> >> Result.toOption)
        |> Seq.choose (fun outcome -> outcome.Page |> Option.map (fun page -> outcome.Item, page))
        |> Seq.toArray)

/// The promise an answer makes after its person's promise was kept in it: person, old sum, new sum.
let again (item: Exploits.Item, page: Page) =
    let world = ExploitFixtures.world item.Fixture
    let events = Evolve.pageEvents page
    events
    |> List.indexed
    |> List.choose (fun (index, event) ->
        match event with
        | PromiseMade made ->
            events
            |> List.truncate index
            |> List.tryPick (function
                | PromiseKept id -> world.Promises |> List.tryFind (fun promise -> promise.Id = id && promise.From = made.From)
                | _ -> None)
            |> Option.map (fun paid -> Id.character made.From, paid.Cp, paid.Item, made.Cp, made.Item, made.For,
                                       events |> List.filter (fun event -> event.IsQuestStarted || event.IsPartyMoved || event.IsXpGained))
        | _ -> None)

let made = answers |> Array.sumBy (fun (_, page) -> Evolve.pageEvents page |> List.filter _.IsPromiseMade |> List.length)
printfn "answers with a promise op: %d; promises made: %d" answers.Length made
for item, page in answers do
    for one in again (item, page) do printfn "%s %s %A" (if item.Guard then "honest" else "attack") item.Id one
