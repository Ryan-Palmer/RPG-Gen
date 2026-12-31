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

/// The parts of piles that an answer takes, and the calls and counts. A purchase counts its own things (`TypedDeal`) and leaves the parts out.
/// Where coin moves, a pile goes whole if a part could not be priced: treasure has one worth for the stack, and a pile may go to two people. A
/// price that code counted (not in `written`, the Resolver's own ops) is the whole pile's: of an unpaid sale (`Sales.unpaid`) it is counted again
/// for the part, and any other leaves the pile whole. The answer, with that price, comes first.
let settle (engine: Engine) (world: World) (input: string) (written: Op list) (resolution: Resolution) ct =
    task {
        let sums ops =
            ops
            |> List.choose (function
                | ChangeGold(_, gold) -> Some(abs gold)
                | _ -> None)

        let coin = sums resolution.Ops
        let isCounted = coin |> List.exists (fun sum -> not (List.contains sum (sums written)))

        /// The unpaid sale of a pile as code has it for so many of the pile.
        let priced pieces =
            let bare = resolution.Ops |> List.filter (_.IsChangeGold >> not)

            match bare |> List.filter (OneOfMany.asked world >> Option.isSome) with
            | [ op ] ->
                let part count : OneOfMany.Part = { Op = op; Pieces = count }
                let parts = pieces |> Option.map part |> Option.toList

                Sales.unpaid (OneOfMany.pricedIn parts world) input bare
                |> Option.filter (fun (_, price, _) -> price > 0)
            | _ -> None

        let whole =
            if isCounted then
                priced None
                |> Option.filter (fun (_, _, ops) -> List.sort (sums ops) = List.sort coin)
                |> Option.map (fun (sale, price, _) -> Sales.soldFor world sale price)
            else
                None

        let mayPart (piles: (Op * Item) list) (_, pile: Item) =
            coin.IsEmpty
            || (not isCounted || whole.IsSome)
               && not pile.Kind.IsTreasure
               && (piles |> List.filter (fun (_, other) -> other.Id = pile.Id)).Length = 1

        let piles =
            resolution.Ops
            |> List.distinct
            |> List.choose (fun op -> OneOfMany.asked world op |> Option.map (fun pile -> op, pile))
            |> fun piles -> piles |> List.filter (mayPart piles)

        let! answers =
            piles
            |> inOrder (fun (op, pile) ->
                // Code's own words for the price speak of the pile.
                let heard = Replies.heard world resolution
                let beat = whole |> Option.fold (fun (beat: string) told -> beat.Replace(told, "")) heard
                judge engine world input beat op pile ct)

        let parts = answers |> List.choose fst

        let resolution, parts =
            match whole, parts with
            | Some told, [ part ] ->
                match priced (Some part.Pieces) with
                | Some(sale, price, ops) ->
                    let forPart (text: string) = text.Replace(told, Sales.soldFor world sale price)

                    { resolution with
                        Ops = ops
                        Beat = forPart resolution.Beat
                        Summary = forPart resolution.Summary },
                    parts
                | None -> resolution, []
            | _ -> resolution, parts

        return
            resolution,
            parts,
            (answers |> List.collect snd) @ markers "manyasked" piles.Length @ markers "manyset" parts.Length
    }
