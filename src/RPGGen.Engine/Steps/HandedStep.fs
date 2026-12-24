/// The handed question's step (#449, docs/design/new-thing-holder.md): after the other side questions, who has each new
/// thing that the answer left on the ground. Core/Rules/Handed.fs decides.
module RPGGen.Engine.HandedStep

open RPGGen.Core
open RPGGen.Engine.Shared

/// One op the question changed: as the answer had it, and with the thing in a member's hands.
type Change = { Written: Op; Handed: Op }

/// What was asked of one op, and what came of it.
type Asked =
    {
        Op: Op
        /// The answers as listed in each order, with the odds of their letters.
        Orders: (Handed.Holder list * Map<string, float> option) list
        Holder: CharacterId option
    }

/// The most things asked about after one answer; the rest stay where they are.
let mostAsked = 4

/// Each new thing on the ground asked about, in answer order: the ops after it, what was asked, and the calls and
/// counts. Public for the handed sets (Eval HandedCommand), so they measure this code.
let judge
    (engine: Engine)
    (world: World)
    (actions: PlannedAction list)
    (input: string)
    (beat: string)
    (ops: Op list)
    ct
    =
    task {
        let things =
            match Handed.asker world actions with
            | None -> []
            | Some asker ->
                ops
                |> List.indexed
                |> List.choose (fun (index, op) ->
                    Handed.asked world op |> Option.map (fun thing -> index, (asker, op, thing)))
                |> List.truncate mostAsked

        let listed = Handed.holders world

        let! answers =
            things
            |> inOrder (fun (index, (asker, op, thing)) ->
                task {
                    let! answers =
                        [ listed; List.rev listed ]
                        |> inOrder (fun order ->
                            task {
                                let! odds, call =
                                    askOdds
                                        engine
                                        "handedcheck"
                                        HandedPrompts.rule
                                        (HandedPrompts.question world input beat ops thing order)
                                        (Creatures.letters order.Length)
                                        ct

                                return (order, odds), call
                            })

                    let orders = answers |> List.map fst

                    return
                        (index,
                         { Op = op
                           Orders = orders
                           Holder = Handed.holder asker orders }),
                        answers |> List.map snd
                })

        let asked = answers |> List.map fst

        let holders =
            asked |> List.choose (fun (index, asked) -> asked.Holder |> Option.map (fun who -> index, who))

        let byIndex = Map.ofList holders

        let handed =
            ops
            |> List.mapi (fun index op -> byIndex.TryFind index |> Option.fold (fun op who -> Handed.handTo who op) op)

        return
            handed,
            asked |> List.map snd,
            (answers |> List.collect snd)
            @ markers "handedasked" asked.Length
            @ markers "handedset" holders.Length
    }

/// Does somebody outside the party speak to them in this answer (#379)?
let private speaks (world: World) (resolution: Resolution) =
    resolution.Reply
    |> Option.exists (fun reply ->
        let (ReplierId who) = reply.Who
        let who = CharacterId who
        world.Characters.ContainsKey who && not (List.contains who world.Party))

/// `judge` on a Resolver answer, when somebody outside the party has a part in the page (`dealing`, or they
/// speak): the answer, the ops
/// changed, and the calls.
let settle
    (engine: Engine)
    (world: World)
    (dealing: bool)
    (actions: PlannedAction list)
    (input: string)
    (resolution: Resolution)
    ct
    =
    task {
        if not (dealing || speaks world resolution) then
            return resolution, [], []
        else
            let! ops, _, calls = judge engine world actions input (Replies.heard world resolution) resolution.Ops ct

            let changes =
                List.zip resolution.Ops ops
                |> List.filter (fun (written, handed) -> written <> handed)
                |> List.map (fun (written, handed) -> { Written = written; Handed = handed })

            return { resolution with Ops = ops }, changes, calls
    }

/// The answer with each thing the rules refused to hand over back where it was written: a refusal here is code's own and
/// must cost no repair. None: they refused none.
let putBack (changes: Change list) (refused: Op list) (resolution: Resolution) : Resolution option =
    let back = changes |> List.filter (fun change -> List.contains change.Handed refused)

    if back.IsEmpty then
        None
    else
        Some
            { resolution with
                Ops =
                    resolution.Ops
                    |> List.map (fun op ->
                        back
                        |> List.tryFind (fun change -> change.Handed = op)
                        |> Option.map _.Written
                        |> Option.defaultValue op) }
