/// How many of a hero's pile go (#582, docs/design/one-of-many.md): after the other side questions, each op of the answer that takes a
/// whole pile. Core/Rules/OneOfMany.fs decides.
module RPGGen.Engine.ManyStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// One op asked about. An order that finds no number settles it, so the second is asked only for a part.
let private judge (engine: Engine) (world: World) (input: string) (beat: string) (op: Op) (pile: Item) ct =
    task {
        let listed = OneOfMany.counts pile $"{input}\n{beat}"

        let! answers =
            [ listed; List.rev listed ]
            |> untilShort (fun orders -> (OneOfMany.pieces orders).IsSome) (fun order ->
                task {
                    let! odds, call =
                        askOdds
                            engine
                            "manycheck"
                            ManyPrompts.rule
                            (ManyPrompts.question world input beat op pile order)
                            (Creatures.letters order.Length)
                            ct

                    return (order, odds), call
                })

        let part: OneOfMany.Part option =
            OneOfMany.pieces (List.map fst answers) |> Option.map (fun pieces -> { Op = op; Pieces = pieces })

        return part, answers |> List.map snd
    }

/// The parts of piles that an answer takes, and the calls and counts. Not on a page where coin moves: a deal counts its own things
/// (`TypedDeal`).
let settle (engine: Engine) (world: World) (input: string) (resolution: Resolution) ct =
    task {
        let piles =
            if resolution.Ops |> List.exists _.IsChangeGold then
                []
            else
                resolution.Ops
                |> List.distinct
                |> List.choose (fun op -> OneOfMany.asked world op |> Option.map (fun pile -> op, pile))

        let! answers =
            piles
            |> inOrder (fun (op, pile) -> judge engine world input (Replies.heard world resolution) op pile ct)

        let parts = answers |> List.choose fst

        return parts, (answers |> List.collect snd) @ markers "manyasked" piles.Length @ markers "manyset" parts.Length
    }
