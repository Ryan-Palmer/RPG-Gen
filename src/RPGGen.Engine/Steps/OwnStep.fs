/// Whose a thing is that the answer makes, when a hero here holds one of the same name (#582, docs/design/whose-is-it.md): "Bram passes the torch to
/// Mira" was often written as a torch made for Mira, and then there were two. Core/Rules/FoundTwice.fs (`ownAnew`) finds the case.
module RPGGen.Engine.OwnStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// It is the hero's own when each order gives that at least this much; in doubt the made thing stands beside it.
let sure = 0.9

let private isOwn (answers: Map<string, float> option list) =
    answers
    |> List.forall (Option.bind (Map.tryFind "OWN") >> Option.exists (fun share -> share >= sure))

/// One thing asked about. Public for the sets, so that they measure this code. The second order is asked only when the first says that it is the hero's.
let judge
    (engine: Engine)
    (input: string)
    (beat: string)
    (holder: string)
    (item: Item)
    (made: NewItem)
    (toward: string option)
    ct
    =
    task {
        let! answers =
            askClosed
                engine
                "owncheck"
                OwnPrompts.rule
                [ "OWN"; "OTHER" ]
                isOwn
                (OwnPrompts.question input beat holder item made toward)
                OwnPrompts.orders
                ct

        let odds = answers |> List.map fst
        return (odds.Length = OwnPrompts.orders.Length && isOwn odds), odds, answers |> List.map snd
    }

/// The heroes' own things that the answer makes anew, and the calls and counts.
let settle (engine: Engine) (world: World) (input: string) (resolution: Resolution) ct =
    task {
        let! answers =
            FoundTwice.ownAnew world resolution.Ops
            |> inOrder (fun (index, item, _) ->
                task {
                    match resolution.Ops[index], World.keeperOf world item with
                    | CreateItem made, Some holder ->
                        let (Destination target) = made.Destination

                        let toward = Denials.holderOf world Set.empty target |> Option.map (Slice.name world)

                        let! own, _, calls =
                            judge
                                engine
                                input
                                (Replies.heard world resolution)
                                (Slice.name world holder)
                                item
                                made
                                toward
                                ct

                        return (if own then Some item.Id else None), calls
                    | _ -> return None, []
                })

        let own = answers |> List.choose fst

        return
            Set.ofList own,
            (answers |> List.collect snd) @ markers "ownasked" answers.Length @ markers "ownset" own.Length
    }
