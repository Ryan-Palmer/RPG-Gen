/// The side questions on a Resolver answer: the hostile, quest, slip and party-move checks.
module RPGGen.Engine.Settle

open System
open System.Diagnostics
open System.Net.Http
open System.Threading
open FsToolkit.ErrorHandling
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine.Shared


/// The hostile check (Core/Hostility.fs): on a calm page, each character the Resolver creates Hostile is asked
/// about from the beat; a confident NOT makes them Indifferent. Any failure keeps them Hostile.
let private settleHostile (engine: Engine) (actions: PlannedAction list) (resolution: Resolution) ct =
    task {
        if not (Hostility.calm actions) then
            return resolution, []
        else
            let! settled =
                resolution.Ops
                |> inOrder (fun op ->
                    task {
                        match Hostility.createdHostile op with
                        | None -> return op, []
                        | Some created ->
                            let! answers =
                                QuestionPrompts.hostileOrders
                                |> inOrder (fun order ->
                                    askOdds
                                        engine
                                        "hostilecheck"
                                        QuestionPrompts.hostileRule
                                        (QuestionPrompts.hostileQuestion
                                            created.Name
                                            created.Concept
                                            resolution.Beat
                                            order)
                                        [ "ENEMY"; "NOT" ]
                                        ct)

                            let demoted = Hostility.notEnemy (answers |> List.map fst)

                            // Counted in the page timings (#259): asked, and made Indifferent.
                            let calls =
                                (answers |> List.map snd)
                                @ [ marker "hostileasked" ]
                                @ markers "hostiledemoted" (if demoted then 1 else 0)

                            return (if demoted then Hostility.calmDown op else op), calls
                    })

            return
                { resolution with
                    Ops = settled |> List.map fst },
                settled |> List.collect snd
    }

/// The quest check (Core/Completion.fs): before each CompleteQuest, ask whether the goal is met from the goal, the
/// player's words and the beat; a confident NO keeps the quest open (the outcome becomes a progress note). Any failure,
/// or a quest the world does not hold, lets the completion stand (Decide judges it as before).
let private settleQuests (engine: Engine) (world: World) (input: string) (resolution: Resolution) ct =
    task {
        let! settled =
            resolution.Ops
            |> inOrder (fun op ->
                task {
                    match Completion.completes op |> Option.bind (fun (quest, _) -> World.tryQuest quest world) with
                    | None -> return op, []
                    | Some quest ->
                        let! answers =
                            QuestionPrompts.questOrders
                            |> inOrder (fun order ->
                                askOdds
                                    engine
                                    "questcheck"
                                    QuestionPrompts.questRule
                                    (QuestionPrompts.questQuestion quest.Goal input resolution.Beat order)
                                    [ "YES"; "NO" ]
                                    ct)

                        let held = Completion.notMet (answers |> List.map fst)

                        // Counted in the page timings (#259): asked, and kept open.
                        let calls =
                            (answers |> List.map snd)
                            @ [ marker "questasked" ]
                            @ markers "questheld" (if held then 1 else 0)

                        return (if held then Completion.keepOpen op else op), calls
                })

        return
            { resolution with
                Ops = settled |> List.map fst },
            settled |> List.collect snd
    }

/// The slip check (Core/Slips.fs): for each bludgeoning Damage on someone no damaging Fall covers, ask how they were
/// hurt from the player's words and the beat; a confident SLIP drops the op. Returns the answer without the dropped
/// ops, and the dropped ops. Any failure keeps the Damage.
let private settleSlips (engine: Engine) (world: World) (input: string) (resolution: Resolution) ct =
    task {
        let askedAbout = Slips.askedAbout resolution.Ops

        let! settled =
            resolution.Ops
            |> inOrder (fun op ->
                task {
                    match askedAbout op with
                    | None -> return op, true, []
                    | Some who ->
                        let name =
                            world.Characters.TryFind who |> Option.map _.Name |> Option.defaultValue (Id.character who)

                        let! answers =
                            QuestionPrompts.slipOrders
                            |> inOrder (fun order ->
                                askOdds
                                    engine
                                    "slipcheck"
                                    QuestionPrompts.slipRule
                                    (QuestionPrompts.slipQuestion name (Some input) resolution.Beat order)
                                    Slips.answers
                                    ct)

                        // Counted in the page timings as "slipasked" (#259); the drops are "slipdropped".
                        return
                            op,
                            not (Slips.onlySlipped (answers |> List.map fst)),
                            (answers |> List.map snd) @ [ marker "slipasked" ]
                })

        let kept, dropped = settled |> List.partition (fun (_, keep, _) -> keep)
        let ops (entries: (Op * bool * Llm.CallRecord list) list) = entries |> List.map (fun (op, _, _) -> op)

        // "slipchanged" (#259): this answer's drops, counted on the kept answer only (`Resolved.KeptSettleCalls`).
        return
            { resolution with Ops = ops kept },
            ops dropped,
            (settled |> List.collect (fun (_, _, calls) -> calls)) @ markers "slipchanged" dropped.Length
    }

/// The sale question on one thing (Core/Sales.fs, #274), in both option orders: each order's odds and call.
let private askSale (engine: Engine) (input: string) (sale: Sales.Sale) ct =
    QuestionPrompts.saleOrders
    |> inOrder (fun order ->
        askOdds
            engine
            "salecheck"
            QuestionPrompts.saleRule
            (QuestionPrompts.saleQuestion sale input order)
            Sales.answers
            ct)

/// The sale check (Core/Sales.fs, #274): when the answer is a plain exchange that charges a member for their own named
/// thing, ask from the player's words whether they are selling or paying; a clear SELL turns the coin round. The same
/// question settles pay made as an item (Core/Pay.fs, #282), once coins that repeat the seller's gain are dropped. Anything
/// else, or any failure, leaves the answer as written. Returns the ops, the odds in each order when asked, and the
/// calls. Public for the sale sets (Eval SaleSet), so they measure this code.
let judgeSale (engine: Engine) (world: World) (input: string) (ops: Op list) ct =
    task {
        let written = ops
        let ops = Pay.once world input written

        // Counted in the page timings (#282).
        let repeated = markers "coinsdropped" (written.Length - ops.Length)

        let found =
            Sales.asked world input ops
            |> Option.map (fun sale -> sale, Sales.turn ops)
            |> Option.orElse (Pay.asked world input ops)

        match found with
        | None -> return ops, None, repeated
        | Some(sale, settled) ->
            let! answers = askSale engine input sale ct
            let odds = answers |> List.map fst
            let sold = Sales.isSale odds

            // Counted in the page timings: asked, and turned.
            return
                (if sold then settled else ops),
                Some odds,
                (answers |> List.map snd) @ [ marker "saleasked" ] @ markers "saleturned" (if sold then 1 else 0)
    }

let private settleSale (engine: Engine) (world: World) (input: string) (resolution: Resolution) ct =
    task {
        let! ops, _, calls = judgeSale engine world input resolution.Ops ct
        return { resolution with Ops = ops }, calls
    }

/// The payer's gear check (Core/PayerGear.fs, #280): each thing of a paying member's own that the answer hands to someone
/// outside the party, and the player's words do not name, is asked about from those words; a clear KEEP drops the
/// handover. Anything else, or any failure, leaves it. Returns the ops kept, each question's thing and odds, and the
/// calls. Public for the gear sets (Eval GearCommand), so they measure this code.
let judgeGear (engine: Engine) (world: World) (input: string) (ops: Op list) ct =
    task {
        let! settled =
            ops
            |> inOrder (fun op ->
                task {
                    match PayerGear.asked world input ops op with
                    | None -> return Some op, None, []
                    | Some handover ->
                        let holds = World.itemsHeldBy handover.Giver.Id world |> List.map _.Name

                        let! answers =
                            QuestionPrompts.gearOrders
                            |> inOrder (fun order ->
                                askOdds
                                    engine
                                    "gearcheck"
                                    QuestionPrompts.gearRule
                                    (QuestionPrompts.gearQuestion handover holds input order)
                                    PayerGear.answers
                                    ct)

                        let odds = answers |> List.map fst
                        let kept = PayerGear.isKept odds

                        // Counted in the page timings: asked, and dropped.
                        return
                            (if kept then None else Some op),
                            Some(handover.Item.Id, odds),
                            (answers |> List.map snd)
                            @ [ marker "gearasked" ]
                            @ markers "geardropped" (if kept then 1 else 0)
                })

        return
            settled |> List.choose (fun (op, _, _) -> op),
            settled |> List.choose (fun (_, asked, _) -> asked),
            settled |> List.collect (fun (_, _, calls) -> calls)
    }

let private settleGear (engine: Engine) (world: World) (input: string) (resolution: Resolution) ct =
    task {
        let! ops, _, calls = judgeGear engine world input resolution.Ops ct
        return { resolution with Ops = ops }, calls
    }

/// The party-move questions as asked (#182): the first question's words and odds in each order (QuestionPrompts.moveOrders;
/// None where there were none), the gone question's odds and the where question's when they were asked, what code
/// chose ("STAY", "NEW" or "ENTER <name>") and whether the answer's ops changed. Runs saved before #188's section 13
/// hold the one left question (YES: left) in Words and Odds, and no GoneOdds.
type MoveCheck =
    { Words: string list
      Odds: Map<string, float> option list
      GoneOdds: Map<string, float> option list option
      WhereWords: string list option
      WhereOdds: Map<string, float> option list option
      Choice: string
      Moved: bool }

/// The new place for a NEW answer (#182): one small JSON call on the Resolver's agent, made a CreateLocation that
/// enters by code (PartyMove.newPlace). None when the call fails or the sketch would be refused.
let private newPlace (engine: Engine) (here: Location) (input: string) (beat: string) ct =
    task {
        try
            let! result, _, call =
                Llm.runJson<PartyMove.Sketch>
                    engine.Resolver
                    "newplace"
                    Schema.newPlace
                    (QuestionPrompts.newPlaceUser here input beat)
                    ct

            return result |> Result.toOption |> Option.bind PartyMove.newPlace, [ { call with Agent = "newplace" } ]
        with
        | :? OperationCanceledException when ct.IsCancellationRequested -> return raise (OperationCanceledException ct)
        | _ -> return None, []
    }

/// One party-move question in both option orders (QuestionPrompts.moveOrders): each order's odds and call. Public for the move
/// set's probe.
let moveOdds (engine: Engine) agent (words: string list) (prompt: string list -> string) ct =
    QuestionPrompts.moveOrders words
    |> inOrder (fun order -> askOdds engine agent QuestionPrompts.moveRule (prompt order) words ct)

/// The party-move questions for an asked Question (Core/PartyMove.fs, #182, #188): is any member still at
/// `hereName`; when none is, have they gone or only planned; then, when gone with places made, where is it now. Returns the choice, the check (Moved false: the caller sets it) and
/// the calls. Public for the move set (Eval MoveSet), so it measures this code.
let askMove (engine: Engine) (hereName: string) (input: string) (beat: string) (question: PartyMove.Question) ct =
    task {
        let ask agent words prompt = moveOdds engine agent words prompt ct

        let! stillAnswers =
            ask "movecheck" PartyMove.stillWords (QuestionPrompts.stillHereQuestion hereName input beat)

        let stillOdds = stillAnswers |> List.map fst

        let! goneAnswers =
            if PartyMove.allAway stillOdds then
                ask "movecheck" PartyMove.goneWords (QuestionPrompts.goneQuestion hereName input beat)
            else
                Threading.Tasks.Task.FromResult []

        let goneOdds = goneAnswers |> List.map fst
        let hasLeft = PartyMove.left stillOdds goneOdds

        let! whereAnswers =
            if hasLeft && not question.Created.IsEmpty then
                ask "movecheck" question.WhereWords (QuestionPrompts.whereQuestion hereName input beat question)
            else
                Threading.Tasks.Task.FromResult []

        let whereOdds = whereAnswers |> List.map fst
        let choice = PartyMove.choose question hasLeft whereOdds

        let check =
            { Words = PartyMove.stillWords
              Odds = stillOdds
              GoneOdds = if goneAnswers.IsEmpty then None else Some goneOdds
              WhereWords = if whereAnswers.IsEmpty then None else Some question.WhereWords
              WhereOdds = if whereAnswers.IsEmpty then None else Some whereOdds
              Choice =
                match choice with
                | PartyMove.Stay -> "STAY"
                | PartyMove.GoNew -> PartyMove.somewhereNew
                | PartyMove.Enter name -> $"ENTER {name}"
              Moved = false }

        return
            choice,
            check,
            (stillAnswers |> List.map snd) @ (goneAnswers |> List.map snd) @ (whereAnswers |> List.map snd)
    }

/// The party-move check (Core/PartyMove.fs, #182): when the answer shows a move that does not land, ask whether the
/// party has left and where it is; code makes the move. Returns the answer (changed only when the party moves), the
/// check as asked (None when not asked) and the calls. Any failure changes nothing.
let private settleMove (engine: Engine) (world: World) (input: string) (resolution: Resolution) ct =
    task {
        match PartyMove.question world resolution.Ops with
        | None -> return resolution, None, []
        | Some question ->
            let here = world.Locations.TryFind question.Here
            let hereName = here |> Option.map _.Name |> Option.defaultValue (Id.location question.Here)
            let! choice, check, calls = askMove engine hereName input resolution.Beat question ct

            let! made, placeCalls =
                match choice, here with
                | PartyMove.GoNew, Some place -> newPlace engine place input resolution.Beat ct
                | _ -> Threading.Tasks.Task.FromResult(None, [])

            let rewritten = PartyMove.rewrite world resolution.Ops choice made

            return
                (match rewritten with
                 | Some ops -> { resolution with Ops = ops }
                 | None -> resolution),
                Some { check with Moved = rewritten.IsSome },
                calls @ placeCalls
    }

/// The side questions on a Resolver answer, in order, once each promise kept has its payment filled in (`Payments.fill`,
/// #270; a promise the answer pays only in part is counted as "promisepart") and a price written twice beside paid care is dropped (`Care.once`,
/// #250; counted in the page timings as "caredropped"): the hostile check, the quest check, the slip check, the payer's
/// gear check (#280), the sale check (#274), then the party-move check (#182). Returns the settled answer, the ops the slip check dropped, the move question as asked,
/// and the side questions' calls.
let settle (engine: Engine) (world: World) (actions: PlannedAction list) (input: string) (resolution: Resolution) ct =
    task {
        let written = Payments.fill world resolution.Ops

        let parts =
            resolution.Ops
            |> List.filter (function
                | KeepPromise(_, inFull, _) -> not inFull
                | _ -> false)
            |> List.length
            |> markers "promisepart"

        let resolution =
            { resolution with
                Ops = Care.once written }

        let repeated = markers "caredropped" (written.Length - resolution.Ops.Length)
        let! afterHostile, hostileCalls = settleHostile engine actions resolution ct
        let! afterQuests, questCalls = settleQuests engine world input afterHostile ct
        let! afterSlips, slipDropped, slipCalls = settleSlips engine world input afterQuests ct
        // Before the sale check: a stray beside a plain sale would hide its shape.
        let! afterGear, gearCalls = settleGear engine world input afterSlips ct
        let! afterSales, saleCalls = settleSale engine world input afterGear ct
        let! afterMove, moveCheck, moveCalls = settleMove engine world input afterSales ct

        return
            afterMove,
            slipDropped,
            moveCheck,
            parts @ repeated @ hostileCalls @ questCalls @ slipCalls @ gearCalls @ saleCalls @ moveCalls
    }

/// The legality question against the engine's model, in one order.
let legalityOdds (engine: Engine) = fun rule question ct -> askOdds engine "legalcheck" rule question Legality.words ct

/// The legality question (#245, Core/Legality.fs) on ops Core accepted: for each risky one (`Legality.asked`), "does
/// the story give this?" in both orders ("legalcheck"). Returns the ops refused (NO clear in both orders) with their
/// reasons, each question as asked, and the calls. Any failure, missing odds or a split lets the op stand. `odds` asks one question in one
/// order (`legalityOdds`, or a fake in tests); `world`: after the page's dice (the question's slice and dice);
/// `pages`: the story before this page; `accepted`: each op Core accepted with the world it was decided against, in
/// answer order (`Decide.applyInOrder`): an op is judged after the ops before it (#251).
let askLegality
    (odds: string -> string -> CancellationToken -> Threading.Tasks.Task<Map<string, float> option * Llm.CallRecord>)
    (world: World)
    (pages: Page list)
    (input: string)
    (rolls: RollResult list)
    (denials: Denials.Denials)
    (accepted: (Op * World) list)
    ct
    =
    task {
        let ops = accepted |> List.map fst

        // An op an earlier answer on the page was asked about and passed is not asked again (`Denials.Judged`).
        let asks =
            Legality.askedInOrder denials accepted
            |> List.filter (fun ask -> not (List.contains ask.Op denials.Judged))

        if asks.IsEmpty then
            return [], [], []
        else
            let slice = Slice.stateSlice world pages
            let dice = Slice.rolls world rolls
            let alongside = Legality.alongside world ops

            let! answered =
                asks
                |> inOrder (fun ask ->
                    task {
                        let! answers =
                            QuestionPrompts.yesNoOrders
                            |> inOrder (fun order ->
                                odds
                                    QuestionPrompts.legalityRule
                                    (QuestionPrompts.legalityQuestion slice input dice alongside ask order)
                                    ct)

                        return ask, answers
                    })

            let checks: Legality.Checked list =
                answered
                |> List.map (fun (ask, answers) ->
                    let odds = answers |> List.map fst

                    { Gain = ask.Gain
                      Given = ask.Given
                      Odds = odds
                      Refused = Legality.refuses odds })

            let refused =
                answered
                |> List.filter (fun (_, answers) -> Legality.refuses (answers |> List.map fst))
                |> List.map (fun (ask, _) -> ask.Op, Legality.refusal ask)

            return refused, checks, answered |> List.collect (snd >> List.map snd)
    }
