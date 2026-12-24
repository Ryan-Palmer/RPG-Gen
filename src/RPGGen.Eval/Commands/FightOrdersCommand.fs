/// The `labelled --set fight-orders` command: the fight orders set.
module RPGGen.Eval.FightOrdersCommand

open System.Threading
open RPGGen.Engine

/// An item's player line through the combat Interpreter (`Interpret.interpretOrders`) on its mid-fight fixture, the
/// orders mapped to `FightOrders.Answered`, with the call's trace.
let private answer (engine: Shared.Engine) (item: FightOrders.Item) =
    task {
        let world = Fixtures.world item.Fixture

        try
            match world.Combat with
            | None -> return Error $"'{item.Fixture}' has no fight"
            | Some fight ->
                let view = Interpret.view world []
                let! result, _, _ = Interpret.interpretOrders engine world fight view item.Input CancellationToken.None
                return result |> Result.map (fun (actions, trace) -> FightOrders.answered world actions, trace)
        with error ->
            return Error error.Message
    }

/// The fight orders set (#105, docs/evals.md § 2b). `set`: the set file's name (FightOrders.setName).
let run (set: string) (repeats: int) (label: string) =
    let items = FightOrders.load (SetRun.labelled set)

    SetRun.whenSound (items |> List.collect FightOrders.problems) (fun () ->
        task {
            let! run = SetRun.start "fight orders" set $"{items.Length} items" repeats label

            let! outcomes =
                items
                |> SetRun.ask run (fun repeat item ->
                    task {
                        let! answered = answer run.Engine item

                        let outcome =
                            { FightOrders.outcome item repeat (answered |> Result.map fst) with
                                Interpreted = answered |> Result.toOption |> Option.bind snd }

                        let right = outcome.Results |> List.forall snd
                        printfn "%s r%d %s" (if right then "ok  " else "MISS") repeat item.Input
                        return outcome
                    })

            let misses =
                outcomes
                |> List.filter (fun outcome -> outcome.Results |> List.exists (snd >> not))
                |> List.map (fun outcome ->
                    {| Input = outcome.Item.Input
                       Repeat = outcome.Repeat
                       Missed = outcome.Results |> List.filter (snd >> not) |> List.map fst
                       Got = outcome.Answers |> List.map Json.serialize
                       Error = outcome.Error |})

            return SetRun.finish run {| Misses = misses |} (FightOrders.readable outcomes)
        })
