/// The picked-up question's step (#450, #455, docs/design/picked-up-put-down.md): after the other side questions, who has each thing
/// that lay there, that the player's words name and the answer has no op for. Core/Rules/PickedUp.fs decides.
module RPGGen.Engine.PickedUpStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// What was asked of one thing, and what came of it.
type Asked =
    {
        Thing: Item
        /// The answers as listed in each order asked, with the odds of their letters.
        Orders: (PickedUp.Spot list * Map<string, float> option) list
        Taker: CharacterId option
    }

/// One thing asked about: an order that gives it to nobody settles it, so the second is asked only for a taker. Public for
/// the picked-up set (Eval PickedUpCommand), so it measures this code.
let judge (engine: Engine) (world: World) (input: string) (beat: string) (thing: Item) ct =
    task {
        let listed = PickedUp.spots world

        let! answers =
            [ listed; List.rev listed ]
            |> untilShort (fun orders -> (PickedUp.taker orders).IsSome) (fun order ->
                task {
                    let! odds, call =
                        askOdds
                            engine
                            "pickedcheck"
                            PickedUpPrompts.rule
                            (PickedUpPrompts.question world input beat thing order)
                            (Creatures.letters order.Length)
                            ct

                    return (order, odds), call
                })

        let orders = answers |> List.map fst

        return
            { Thing = thing
              Orders = orders
              Taker = PickedUp.taker orders },
            answers |> List.map snd
    }

/// `judge` on each thing a Resolver answer leaves open: the answer with the takes before its own ops (it may lead the party
/// on), the takes, and the calls and counts.
let settle (engine: Engine) (world: World) (actions: PlannedAction list) (input: string) (resolution: Resolution) ct =
    task {
        let! answers =
            PickedUp.asked world actions input resolution.Ops
            |> inOrder (fun thing -> judge engine world input (Replies.heard world resolution) thing ct)

        let takes =
            answers
            |> List.choose (fun (asked, _) ->
                asked.Taker |> Option.map (fun who -> TransferItem(asked.Thing.Id, Destination(Id.character who))))

        return
            { resolution with
                Ops = takes @ resolution.Ops },
            takes,
            (answers |> List.collect snd)
            @ markers "pickedasked" answers.Length
            @ markers "pickedset" takes.Length
    }
