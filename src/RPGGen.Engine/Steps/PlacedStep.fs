/// The placed question's step (#455, #450, docs/design/picked-up-put-down.md): after the other side questions, where each
/// thing is that the player picks up or puts down and the answer has no op for. Core/Rules/Placed.fs decides.
module RPGGen.Engine.PlacedStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// What the question put in an answer, and the answer as it was.
type Change = { Added: Op list; Before: Resolution }

/// What was asked of one thing, and what came of it.
type Asked =
    {
        Thing: Item
        /// The answers as listed in each order asked, with the odds of their letters.
        Orders: (Placed.Spot list * Map<string, float> option) list
        Moved: Placed.Spot option
        Ops: Op list
    }

/// One thing asked about: an order that moves nothing settles it, so the second is asked only for a move. Public for the
/// placed sets (Eval PlacedCommand), so they measure this code.
let judge (engine: Engine) (world: World) (input: string) (beat: string) (thing: Item) ct =
    task {
        let listed = Placed.spots world

        let! answers =
            [ listed; List.rev listed ]
            |> untilShort (fun orders -> (Placed.moved thing orders).IsSome) (fun order ->
                task {
                    let! odds, call =
                        askOdds
                            engine
                            "placedcheck"
                            PlacedPrompts.rule
                            (PlacedPrompts.question world input beat thing order)
                            (Creatures.letters order.Length)
                            ct

                    return (order, odds), call
                })

        let orders = answers |> List.map fst
        let spot = Placed.moved thing orders

        return
            { Thing = thing
              Orders = orders
              Moved = spot
              Ops = spot |> Option.map (Placed.ops world thing) |> Option.defaultValue [] },
            answers |> List.map snd
    }

/// `judge` on each thing a Resolver answer leaves open: the answer with the moves before its own ops (it may take the
/// party on) and without its copies of what now lies there, the change if there is one, and the calls and counts.
let settle (engine: Engine) (world: World) (actions: PlannedAction list) (input: string) (resolution: Resolution) ct =
    task {
        let! answers =
            Placed.asked world actions input resolution.Ops
            |> inOrder (fun thing -> judge engine world input (Replies.heard world resolution) thing ct)

        let asked = answers |> List.map fst
        let added = asked |> List.collect _.Ops

        let ops =
            (resolution.Ops, asked)
            ||> List.fold (fun ops one ->
                match one.Moved with
                | Some spot -> Placed.withoutCopy world one.Thing spot ops
                | None -> ops)

        return
            { resolution with Ops = added @ ops },
            (if added.IsEmpty then None else Some { Added = added; Before = resolution }),
            (answers |> List.collect snd)
            @ markers "placedasked" asked.Length
            @ markers "placedset" (asked |> List.filter _.Moved.IsSome |> List.length)
    }
