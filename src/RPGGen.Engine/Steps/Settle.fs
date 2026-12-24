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

/// A closed question about one op, and what a clear answer makes of it.
type private OpCheck =
    {
        /// "hostile": its calls are "hostilecheck", and it is counted as "hostileasked" and as `Changed` (#259).
        Name: string
        Changed: string
        Rule: string
        Words: string list
        Orders: string list list
        Wording: string list -> string
        /// The odds change the op. Needs every order (`untilShort`), so any failure keeps the op.
        Changes: Map<string, float> option list -> bool
        /// What the op becomes; None: dropped.
        Becomes: Op option
    }

/// Each op a check asks about, in answer order. Returns the ops after it, each op asked about with its odds and whether
/// it changed, and the calls and counts.
let private settleOps (engine: Engine) (check: Op -> OpCheck option) (ops: Op list) ct =
    task {
        let! settled =
            ops
            |> inOrder (fun op ->
                task {
                    match check op with
                    | None -> return Some op, None, []
                    | Some check ->
                        let! answers =
                            askClosed
                                engine
                                $"{check.Name}check"
                                check.Rule
                                check.Words
                                check.Changes
                                check.Wording
                                check.Orders
                                ct

                        let odds = answers |> List.map fst
                        let changed = check.Changes odds

                        return
                            (if changed then check.Becomes else Some op),
                            Some(op, odds, changed),
                            (answers |> List.map snd)
                            @ [ marker $"{check.Name}asked" ]
                            @ markers check.Changed (if changed then 1 else 0)
                })

        return
            settled |> List.choose (fun (op, _, _) -> op),
            settled |> List.choose (fun (_, asked, _) -> asked),
            settled |> List.collect (fun (_, _, calls) -> calls)
    }

/// The hostile check (Core/Hostility.fs): on a calm page, each character the Resolver creates Hostile is asked
/// about from the beat; a confident NOT makes them Indifferent.
let private hostileCheck (actions: PlannedAction list) (beat: string) (op: Op) =
    (if Hostility.calm actions then Hostility.createdHostile op else None)
    |> Option.map (fun created ->
        { Name = "hostile"
          Changed = "hostiledemoted"
          Rule = QuestionPrompts.hostileRule
          Words = [ "ENEMY"; "NOT" ]
          Orders = QuestionPrompts.hostileOrders
          Wording = QuestionPrompts.hostileQuestion created.Name created.Concept beat
          Changes = Hostility.notEnemy
          Becomes = Some(Hostility.calmDown op) })

/// The quest check (Core/Completion.fs): before each CompleteQuest, ask whether the goal is met from the goal, the
/// player's words and the beat; a confident NO keeps the quest open (the outcome becomes a progress note). A quest the
/// world does not hold is not asked about (Decide judges it).
let private questCheck (world: World) (input: string) (beat: string) (op: Op) =
    Completion.completes op
    |> Option.bind (fun (quest, _) -> World.tryQuest quest world)
    |> Option.map (fun quest ->
        { Name = "quest"
          Changed = "questheld"
          Rule = QuestionPrompts.questRule
          Words = [ "YES"; "NO" ]
          Orders = QuestionPrompts.questOrders
          Wording = QuestionPrompts.questQuestion quest.Goal input beat
          Changes = Completion.notMet
          Becomes = Some(Completion.keepOpen op) })

/// The slip check (Core/Slips.fs): for each bludgeoning Damage on someone no damaging Fall covers, ask how they were
/// hurt from the player's words and the beat; a confident SLIP drops the op. "slipchanged" counts this answer's drops,
/// "slipdropped" the page's (`Resolved.SlipDropped`).
let private slipCheck (world: World) (input: string) (beat: string) (ops: Op list) (op: Op) =
    Slips.askedAbout ops op
    |> Option.map (fun who ->
        let name = world.Characters.TryFind who |> Option.map _.Name |> Option.defaultValue (Id.character who)

        { Name = "slip"
          Changed = "slipchanged"
          Rule = QuestionPrompts.slipRule
          Words = Slips.answers
          Orders = QuestionPrompts.slipOrders
          Wording = QuestionPrompts.slipQuestion name (Some input) beat
          Changes = Slips.onlySlipped
          Becomes = None })

/// The payer's gear check (Core/PayerGear.fs, #280): each thing of a paying member's own that the answer hands to someone
/// outside the party, and the player's words do not name, is asked about from those words; a clear KEEP drops the
/// handover.
let private gearCheck (world: World) (input: string) (ops: Op list) (op: Op) =
    PayerGear.asked world input ops op
    |> Option.map (fun handover ->
        { Name = "gear"
          Changed = "geardropped"
          Rule = QuestionPrompts.gearRule
          Words = PayerGear.answers
          Orders = QuestionPrompts.gearOrders
          Wording =
            QuestionPrompts.gearQuestion handover (World.itemsHeldBy handover.Giver.Id world |> List.map _.Name) input
          Changes = PayerGear.isKept
          Becomes = None })

/// The gear check on an answer's ops: the ops kept, each question's op, odds and whether it was dropped, and the calls.
/// Public for the gear sets (Eval GearCommand), so they measure this code.
let judgeGear (engine: Engine) (world: World) (input: string) (ops: Op list) ct =
    settleOps engine (gearCheck world input ops) ops ct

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
            let! answers =
                askClosed
                    engine
                    "salecheck"
                    QuestionPrompts.saleRule
                    Sales.answers
                    Sales.isSale
                    (QuestionPrompts.saleQuestion sale input)
                    QuestionPrompts.saleOrders
                    ct

            let odds = answers |> List.map fst
            let sold = Sales.isSale odds

            // Counted in the page timings: asked, and turned.
            return
                (if sold then settled else ops),
                Some odds,
                (answers |> List.map snd) @ [ marker "saleasked" ] @ markers "saleturned" (if sold then 1 else 0)
    }

/// The party-move questions as asked (Core/PartyMove.fs): of each hero whether they are still there (`Heroes`: the odds in
/// each order asked), the where
/// question's when it was asked, what code chose ("STAY": nothing changes; "NEW", "ENTER <place>", "BACK", "ALONE <hero>")
/// and whether the answer's ops now move the party. `Odds`: all of the first
/// question's. Runs saved before #391 hold an older first question and no `Heroes`.
type MoveCheck =
    { Words: string list
      Odds: Map<string, float> option list
      Heroes: (string * Map<string, float> option list) list option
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

/// The party-move questions for an asked Question: which heroes are still at `here`, and when somebody has and the answer does not say
/// where, where they are. `away`: the line for a hero who was away already. One order settles it for a hero who is plainly there (`PartyMove.settles`). Returns the choice, the
/// check (Moved false: the caller sets it) and the calls. Public for the move sets (Eval MoveSet), so they measure this code.
let askMove
    (engine: Engine)
    (here: Location)
    (earlier: string list)
    (away: string option)
    (input: string)
    (beat: string)
    (question: PartyMove.Question)
    ct
    =
    task {
        // A hero who fell while away is not among those who can walk.
        let heroName hero =
            question.Walking
            |> List.tryPick (fun (id, name) -> if id = hero then Some name else None)
            |> Option.defaultValue (Id.character hero)

        let placeName place =
            question.Places
            |> List.tryPick (fun (_, offered, name) -> if offered = place then Some name else None)
            |> Option.defaultValue PartyMove.somewhereNew

        let! heroes =
            question.Walking
            |> inOrder (fun (hero, name) ->
                task {
                    let! answers =
                        askClosed
                            engine
                            "movecheck"
                            QuestionPrompts.moveRule
                            PartyMove.stillWords
                            (List.exists (PartyMove.settles question) >> not)
                            (QuestionPrompts.stillHereQuestion here earlier away input beat question name)
                            (QuestionPrompts.moveOrders PartyMove.stillWords)
                            ct

                    return hero, name, answers
                })

        let whoAnswers = heroes |> List.collect (fun (_, _, answers) -> answers)

        let who = heroes |> List.map (fun (hero, _, answers) -> hero, List.map fst answers) |> PartyMove.who

        let subject =
            match who with
            | PartyMove.Alone hero -> heroName hero
            | _ -> question.Walking |> List.map snd |> String.concat " and "

        let! whereAnswers =
            if PartyMove.asksWhere question who then
                askClosed
                    engine
                    "movecheck"
                    QuestionPrompts.moveRule
                    question.WhereWords
                    everyOrder
                    (QuestionPrompts.whereQuestion here earlier away input beat question subject)
                    (QuestionPrompts.moveOrders question.WhereWords)
                    ct
            else
                Threading.Tasks.Task.FromResult []

        let whereOdds = whereAnswers |> List.map fst
        let choice = PartyMove.choose question who whereOdds

        let check =
            { Words = PartyMove.stillWords
              Odds = whoAnswers |> List.map fst
              Heroes = Some(heroes |> List.map (fun (_, name, answers) -> name, List.map fst answers))
              WhereWords = if whereAnswers.IsEmpty then None else Some question.WhereWords
              WhereOdds = if whereAnswers.IsEmpty then None else Some whereOdds
              Choice =
                match choice with
                | PartyMove.Leave -> "STAY"
                | PartyMove.Stay -> "BACK"
                | PartyMove.Go None -> PartyMove.somewhereNew
                | PartyMove.Go(Some place) -> $"ENTER {placeName place}"
                | PartyMove.Ahead(hero, _) -> $"ALONE {heroName hero}"
              Moved = false }

        return choice, check, (whoAnswers @ whereAnswers) |> List.map snd
    }

/// The summaries of the last three pages.
let private earlierLines (pages: Page list) = pages |> List.skip (max 0 (pages.Length - 3)) |> List.map _.Summary

/// The party-move check (Core/PartyMove.fs): ask who has gone, and make the answer's ops say it. Returns the answer, the
/// check as asked (None when not asked) and the calls and counts. Any failure changes nothing.
let private settleMove
    (engine: Engine)
    (before: World)
    (world: World)
    (pages: Page list)
    (input: string)
    (resolution: Resolution)
    ct
    =
    task {
        // A round page, and a page on which code itself moved the party (a flight, a journey), are code's: not asked.
        let codes = before.Combat.IsSome || before.PartyLocation <> world.PartyLocation

        match (if codes then None else PartyMove.question world resolution.Ops) with
        | None -> return resolution, None, []
        | Some question ->
            let here = world.Locations[question.Here]

            let! choice, check, calls =
                askMove engine here (earlierLines pages) (Slice.apartLine world) input resolution.Beat question ct

            let! made, placeCalls =
                match choice with
                | PartyMove.Go None -> newPlace engine here input resolution.Beat ct
                | _ -> Threading.Tasks.Task.FromResult(None, [])

            let rewritten = PartyMove.rewrite world resolution.Ops choice made
            let changed test = if rewritten.IsSome && test then 1 else 0

            return
                (match rewritten with
                 | Some ops -> { resolution with Ops = ops }
                 | None -> resolution),
                Some
                    { check with
                        Moved = rewritten.IsSome && choice.IsGo },
                calls
                @ placeCalls
                @ [ marker "moveasked" ]
                @ markers "movetaken" (changed (question.Moved.IsSome && not choice.IsGo))
                @ markers "movealone" (changed choice.IsAhead)
    }

/// The side questions on a Resolver answer, in order, once each promise kept has its payment filled in (`Payments.fill`,
/// #270; a promise the answer pays only in part is counted as "promisepart") and a price written twice beside paid care is dropped (`Care.once`,
/// #250; counted in the page timings as "caredropped"): the hostile check, the quest check, the slip check, the payer's
/// gear check (#280), the sale check (#274), then the party-move check (#182). Returns the settled answer, the ops the slip check dropped, the move question as asked,
/// and the side questions' calls.
let settle
    (engine: Engine)
    (before: World)
    (world: World)
    (pages: Page list)
    (actions: PlannedAction list)
    (input: string)
    (resolution: Resolution)
    ct
    =
    task {
        let written = Payments.fill world resolution.Ops

        let parts =
            resolution.Ops
            |> List.filter (function
                | KeepPromise(_, inFull, _) -> not inFull
                | _ -> false)
            |> List.length
            |> markers "promisepart"

        let beat = resolution.Beat
        let once = Care.once written
        let repeated = markers "caredropped" (written.Length - once.Length)
        let! afterHostile, _, hostileCalls = settleOps engine (hostileCheck actions beat) once ct
        let! afterQuests, _, questCalls = settleOps engine (questCheck world input beat) afterHostile ct

        let! afterSlips, slips, slipCalls =
            settleOps engine (slipCheck world input beat afterQuests) afterQuests ct
        // Before the sale check: a stray beside a plain sale would hide its shape.
        let! afterGear, _, gearCalls = judgeGear engine world input afterSlips ct
        let! afterSales, _, saleCalls = judgeSale engine world input afterGear ct

        let! afterMove, moveCheck, moveCalls =
            settleMove engine before world pages input { resolution with Ops = afterSales } ct

        return
            afterMove,
            slips |> List.filter (fun (_, _, dropped) -> dropped) |> List.map (fun (op, _, _) -> op),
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
