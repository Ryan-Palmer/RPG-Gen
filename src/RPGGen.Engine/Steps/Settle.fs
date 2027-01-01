/// The side questions on a Resolver answer: the hostile, quest, slip and party-move checks.
module RPGGen.Engine.Settle

open System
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
        /// The odds change the op. A failure keeps the op.
        Changes: Map<string, float> option list -> bool
        /// Every order is asked whatever the first says: for `Changes` that one order alone can make true (#601). Else it needs every
        /// order, and the first that is short settles it (`untilShort`).
        AsksEach: bool
        /// What the op becomes; None: dropped.
        Becomes: Op option
    }

/// A question put, with what the page timings count of it: its odds in each order, whether they change the answer, and its
/// calls, then `asked` once, and `changed` as often as `count` says when they do.
let private putWhile
    holds
    engine
    agent
    rule
    words
    verdict
    wording
    orders
    (asked: string)
    (changed: string)
    (count: int)
    ct
    =
    task {
        let! answers = askClosed engine agent rule words holds wording orders ct
        let odds = answers |> List.map fst
        let isSo = verdict odds

        return odds, isSo, (answers |> List.map snd) @ [ marker asked ] @ markers changed (if isSo then count else 0)
    }

/// The same for a verdict that needs every order: it stops at the first that is short.
let put engine agent rule words verdict = putWhile verdict engine agent rule words verdict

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
                        let! odds, changed, calls =
                            putWhile
                                (if check.AsksEach then everyOrder else check.Changes)
                                engine
                                $"{check.Name}check"
                                check.Rule
                                check.Words
                                check.Changes
                                check.Wording
                                check.Orders
                                $"{check.Name}asked"
                                check.Changed
                                1
                                ct

                        return (if changed then check.Becomes else Some op), Some(op, odds, changed), calls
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
          AsksEach = false
          Becomes = Some(Hostility.calmDown op) })

/// The quest check (Core/Completion.fs): before each CompleteQuest, ask whether the goal is met from the goal, the
/// player's words and the beat; a confident NO keeps the quest open (the outcome becomes a progress note). A quest the
/// world does not hold is not asked about (Decide judges it), nor one that code knows is done (`QuestPaid`, #587, `QuestTerms.isPaidOff`), nor is a job with a place of its own (`JobDone`).
let private questCheck
    (world: World)
    (moved: QuestTerms.Held option)
    (actions: PlannedAction list)
    (input: string)
    (beat: string)
    (ops: Op list)
    (op: Op)
    =
    Completion.completes op
    |> Option.filter (fun (quest, _) -> not (World.isJob world quest))
    |> Option.bind (fun (quest, _) -> World.tryQuest quest world)
    |> Option.filter (fun quest ->
        not (QuestPaid.isDone world ops quest || QuestTerms.isPaidOff world moved actions ops quest))
    |> Option.map (fun quest ->
        { Name = "quest"
          Changed = "questheld"
          Rule = QuestionPrompts.questRule
          Words = [ "YES"; "NO" ]
          Orders = QuestionPrompts.questOrders
          Wording = QuestionPrompts.questQuestion quest.Goal input beat
          Changes = Completion.notMet
          AsksEach = false
          Becomes = Some(Completion.keepOpen op) })

/// The slip check (Core/Slips.fs): for each bludgeoning Damage on someone no damaging Fall covers, ask how they were
/// hurt from the player's words and the beat; a confident SLIP drops the op. "slipchanged" counts this answer's drops,
/// "slipdropped" the page's (`Resolved.SlipDropped`).
let private slipCheck (world: World) (input: string) (beat: string) (ops: Op list) (op: Op) =
    Slips.askedAbout ops op
    |> Option.map (fun who ->
        { Name = "slip"
          Changed = "slipchanged"
          Rule = QuestionPrompts.slipRule
          Words = Slips.answers
          Orders = QuestionPrompts.slipOrders
          Wording = QuestionPrompts.slipQuestion (World.characterName world who) (Some input) beat
          Changes = Slips.onlySlipped
          AsksEach = false
          Becomes = None })

/// The part check (Core/Rules/PartOf.fs, #560): each place that the answer makes and the party does not go into; one that is a
/// part of the place where they are, or a thing or a person, is not made.
let private partCheck (world: World) (beat: string) (ops: Op list) (op: Op) =
    PartOf.asked world ops op
    |> Option.map (fun (at, spec) ->
        { Name = "part"
          Changed = "partdropped"
          Rule = QuestionPrompts.partRule
          Words = PartOf.answers
          Orders = PartOf.orders
          Wording = QuestionPrompts.partQuestion at spec beat
          Changes = PartOf.isNoPlace
          AsksEach = false
          Becomes = None })

/// The payer's gear check (Core/PayerGear.fs, #280): each thing of a paying member's own that the answer hands to someone
/// outside the party, and the player's words do not name, is asked about from those words; a clear KEEP drops the
/// handover.
let private gearCheck (world: World) (input: string) (ops: Op list) (op: Op) =
    let stray = ShopSlip.stray world input ops op

    // In a swap the shop's thing would come for nothing.
    let staysOnDoubt = stray.IsSome && not (ShopSlip.isSwap world ops)

    stray
    |> Option.orElse (PayerGear.asked world input ops op)
    |> Option.map (fun handover ->
        { Name = "gear"
          Changed = "geardropped"
          Rule = QuestionPrompts.gearRule
          Words = PayerGear.answers
          Orders = QuestionPrompts.gearOrders
          Wording =
            QuestionPrompts.gearQuestion
                handover
                (List.contains handover.Taker.Id world.Party)
                (World.itemsHeldBy handover.Giver.Id world |> List.map _.Name)
                (if stray.IsSome then ShopSlip.shelved world input else [])
                input
          Changes = if staysOnDoubt then PayerGear.isNotHanded else PayerGear.isKept
          AsksEach = staysOnDoubt
          Becomes = None })

/// The same for a thing that goes in a sale (#601): the words do not name it, and a member is paid.
let private soldCheck (world: World) (pages: Page list) (input: string) (ops: Op list) (op: Op) =
    let namesOf who = World.itemsHeldBy who world |> List.map _.Name

    PayerGear.sold world pages input ops op
    |> Option.map (fun sold ->
        { Name = "sold"
          Changed = "solddropped"
          Rule = QuestionPrompts.gearRule
          Words = PayerGear.answers
          Orders = QuestionPrompts.gearOrders
          Wording =
            QuestionPrompts.soldQuestion
                sold
                (List.contains sold.Handover.Taker.Id world.Party)
                (namesOf sold.Handover.Giver.Id)
                [ for who in world.Party do
                      if who <> sold.Handover.Giver.Id && world.Characters[who].Joined.IsSome then
                          match namesOf who with
                          | [] -> ()
                          | load -> world.Characters[who].Name, load ]
                input
          Changes = PayerGear.staysInSale sold
          AsksEach = true
          Becomes = None })

/// Every thing of a hero's that leaves them and the words do not name: the gear check's or a sale's.
let judgeUnnamed (engine: Engine) (world: World) (pages: Page list) (input: string) (ops: Op list) ct =
    let isPaid =
        ops
        |> List.exists (function
            | ChangeGold(who, gold) -> gold > 0 && List.contains who world.Party
            | _ -> false)

    settleOps
        engine
        (fun op ->
            // The gear question knows the shelf, the sold question where the thing is from.
            if
                (PayerGear.asked world input ops op).IsSome
                || not isPaid && (ShopSlip.stray world input ops op).IsSome
            then
                gearCheck world input ops op
            else
                soldCheck world pages input ops op |> Option.orElse (gearCheck world input ops op))
        ops
        ct

/// The gear check on an answer's ops: the ops kept, each question's op, odds and whether it was dropped, and the calls.
/// Public for the gear sets (Eval GearCommand), so they measure this code.
let judgeGear (engine: Engine) (world: World) (input: string) (ops: Op list) ct =
    settleOps engine (gearCheck world input ops) ops ct

/// Paid for and not received (#586, Core/ShopSlip.fs): a clear YES that the words buy a thing, and they get it. Each thing by itself: one
/// may be bought and another only asked about.
let judgeOwed (engine: Engine) (world: World) (pages: Page list) (input: string) (slips: Op list) (ops: Op list) ct =
    task {
        let! judged =
            ShopSlip.owed world pages input slips ops
            |> inOrder (fun owed ->
                task {
                    let! _, isBought, calls =
                        put
                            engine
                            "owedcheck"
                            QuestionPrompts.owedRule
                            [ "YES"; "NO" ]
                            (Odds.allAtLeast Sales.threshold [ "YES"; "NO" ] "YES")
                            (QuestionPrompts.owedQuestion owed input)
                            QuestionPrompts.yesNoOrders
                            "shopowedasked"
                            "shopowed"
                            1
                            ct

                    return (if isBought then Some owed.Op else None), calls
                })

        return ops @ List.choose fst judged, List.collect snd judged
    }

/// Coin that a hero gives and the answer has nobody get (#586): a clear YES that the person takes it, by what the page tells, and it is
/// theirs.
let private judgeCoinTaken (engine: Engine) (world: World) (input: string) (told: string) (ops: Op list) ct =
    task {
        // Coin that they do not have is refused, and nobody gets it.
        let lone =
            ops
            |> List.tryPick (CoinKept.asked world ops)
            |> Option.filter (fun (payer, gold) -> gold <= payer.Purse)

        match lone, ShopSlip.taker world input told with
        | Some(payer, gold), Some taker ->
            let! _, isTaken, calls =
                put
                    engine
                    "coincheck"
                    QuestionPrompts.coinTakenRule
                    [ "YES"; "NO" ]
                    (Odds.allAtLeast Sales.threshold [ "YES"; "NO" ] "YES")
                    (QuestionPrompts.coinTakenQuestion payer taker gold told)
                    QuestionPrompts.yesNoOrders
                    "cointakenasked"
                    "cointaken"
                    1
                    ct

            return (if isTaken then ops @ [ ChangeGold(taker.Id, gold) ] else ops), calls
        | _ -> return ops, []
    }

/// Coin written for one side only (Core/CoinKept.fs `oneSided`): the coin question, asked of the hero whose page it is. A clear GONE has them
/// pay it. Public for the set (spikes/sales-wide), so it measures this code.
let judgeOneSided
    (engine: Engine)
    (world: World)
    (pages: Page list)
    (actions: PlannedAction list)
    (input: string)
    (ops: Op list)
    ct
    =
    task {
        match CoinKept.oneSided world pages actions input ops with
        | None -> return ops, None, []
        | Some([ payer, gold ], paid) when
            ops
            |> List.exists (function
                | ChangeGold(who, _) ->
                    World.tryCharacter who world
                    |> Option.exists (fun taker -> CoinKept.isPlainlyPaid payer taker gold input)
                | _ -> false)
            ->
            return paid, None, markers "onesidepaid" 1
        | Some(shares, paid) ->
            // Of two who pay together each is asked about, with their own part: both pay, or the answer stands.
            let! answers =
                shares
                |> untilShort (List.forall snd) (fun (payer, part) ->
                    task {
                        let! odds, isGone, calls =
                            put
                                engine
                                "coincheck"
                                QuestionPrompts.coinRule
                                CoinKept.answers
                                CoinKept.isGone
                                (QuestionPrompts.coinQuestion payer part input)
                                CoinKept.orders
                                "onesideasked"
                                "onesidepaid"
                                1
                                ct

                        return (odds, isGone), calls
                    })

            let isGone = answers |> List.forall (fst >> snd)

            return (if isGone then paid else ops), Some(answers |> List.collect (fst >> fst)), List.collect snd answers
    }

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

        let found =
            found
            |> Option.map (fun (sale, settled) -> [ sale ], settled)
            |> Option.orElse (Sales.askedWider world input ops)

        match found with
        | None -> return Sales.toHeroes world ops, None, repeated
        | Some(sales, settled) ->
            // Of several things each is asked about: all of them are sold, or the answer stands.
            let! answers =
                sales
                |> untilShort (List.forall snd) (fun sale ->
                    task {
                        let! odds, isSold, calls =
                            put
                                engine
                                "salecheck"
                                QuestionPrompts.saleRule
                                Sales.answers
                                Sales.isSale
                                (QuestionPrompts.saleQuestion sale input)
                                QuestionPrompts.saleOrders
                                "saleasked"
                                "saleturned"
                                1
                                ct

                        return (odds, isSold), calls
                    })

            let isSold = answers |> List.forall (fst >> snd)

            return
                Sales.toHeroes world (if isSold then settled else ops),
                Some(answers |> List.collect (fst >> fst)),
                answers |> List.collect snd
    }

/// The kept-coin check (Core/CoinKept.fs, #586): a charge that nothing on the page was bought with. Where the payer lost a roll of talk, by
/// what the page tells (`told`) too: an offer that is turned down stays in the purse.
let private coinCheck
    (world: World)
    (actions: PlannedAction list)
    (rolls: RollResult list)
    (input: string)
    (told: string)
    (ops: Op list)
    (op: Op)
    =
    CoinKept.asked world ops op
    |> Option.map (fun (payer, gold) ->
        let rule, wording =
            if CoinKept.isTalkLost actions rolls payer.Id then
                QuestionPrompts.coinOfferedRule, QuestionPrompts.coinOfferedQuestion payer gold input told
            else
                QuestionPrompts.coinRule, QuestionPrompts.coinQuestion payer gold input

        { Name = "coin"
          Changed = "coinkept"
          Rule = rule
          Words = CoinKept.answers
          Orders = CoinKept.orders
          Wording = wording
          Changes = CoinKept.isKept
          AsksEach = false
          Becomes = None })

/// The answer with these words after its beat and its summary, for this page and the later ones.
let telling (words: string) (resolution: Resolution) =
    { resolution with
        Beat = $"{resolution.Beat} {words}"
        Summary = $"{resolution.Summary} {words}" }

/// The trade-in check (Core/TypedDeal.fs, #586): a hero's own thing goes to the one who sells goods on this page. A
/// clear TRADE has code count it towards them. The thing, and the calls.
let judgeTrade (engine: Engine) (world: World) (input: string) (ops: Op list) ct =
    task {
        match TypedDeal.tradeToAsk world input ops with
        | None -> return None, []
        | Some sale ->
            let! _, isTrade, calls =
                put
                    engine
                    "salecheck"
                    QuestionPrompts.tradeRule
                    TypedDeal.tradeAnswers
                    TypedDeal.isTrade
                    (QuestionPrompts.tradeQuestion sale input)
                    QuestionPrompts.tradeOrders
                    "tradeasked"
                    "tradecounted"
                    1
                    ct

            return (if isTrade then Some sale.Item.Id else None), calls
    }

/// The unpaid sale (Core/Sales.fs `unpaid`, #586): a thing handed to a trader for nothing is asked about with the sale question, and a
/// clear SELL has code pay the counter's price. The reply goes: it was written of no sale, or of a refusal.
let private judgeUnpaid (engine: Engine) (world: World) (input: string) (resolution: Resolution) ct =
    task {
        match Sales.unpaid world input resolution.Ops with
        | None -> return resolution, []
        | Some(sale, price, ops) ->
            let! _, isSold, calls =
                put
                    engine
                    "salecheck"
                    QuestionPrompts.saleRule
                    Sales.answers
                    Sales.isSale
                    (QuestionPrompts.saleQuestion sale input)
                    QuestionPrompts.saleOrders
                    "unpaidasked"
                    "unpaidpaid"
                    1
                    ct

            if isSold then
                let told =
                    if price = 0 then
                        $"{sale.Buyer.Name} does not buy it: {sale.Seller.Name} still has the {sale.Item.Name}, and no gold is paid."
                    else
                        Sales.soldFor world sale price

                return
                    { telling told resolution with
                        Ops = ops
                        Reply = None },
                    calls
            else
                return resolution, calls
    }

/// The deal check (Core/DealTalk.fs, #328): on the page after a deal at the counter (`deals`: each with its trader, in the
/// ledger's words), when the answer moves coin or goods between the party and that trader, ask from the player's words
/// whether they start another trade or speak of the finished one; a clear ENDED drops what moves. Returns the ops, the
/// odds in each order when asked, and the calls. Public for the deal-talk set (Eval), so it measures this code.
let judgeDeal (engine: Engine) (world: World) deals (input: string) (ops: Op list) ct =
    task {
        match DealTalk.asked world deals ops with
        | [] -> return ops, None, []
        | repeated ->
            let named = deals |> List.map (fun (trader, deal) -> World.characterName world trader, deal)

            let! odds, ended, calls =
                put
                    engine
                    "dealcheck"
                    QuestionPrompts.dealRule
                    DealTalk.answers
                    DealTalk.isEnded
                    (QuestionPrompts.dealQuestion named input)
                    QuestionPrompts.dealOrders
                    "dealasked"
                    "dealdropped"
                    repeated.Length
                    ct

            return
                (if ended then ops |> List.filter (fun op -> not (List.contains op repeated)) else ops),
                Some odds,
                calls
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
    askClosed engine agent QuestionPrompts.moveRule words everyOrder prompt (QuestionPrompts.moveOrders words) ct

/// The party-move questions for an asked Question (Core/PartyMove.fs, #182, #188): is any member still at
/// `hereName`; when none is, have they gone or only planned; then, when gone with places made, where is it now. Returns the choice, the check (Moved false: the caller sets it) and
/// the calls. Public for the move set (Eval MoveSet), so it measures this code.
let askMove
    (engine: Engine)
    (hereName: string)
    (going: string list)
    (input: string)
    (beat: string)
    (question: PartyMove.Question)
    ct
    =
    task {
        let ask agent words prompt = moveOdds engine agent words prompt ct

        let! stillAnswers =
            ask "movecheck" PartyMove.stillWords (QuestionPrompts.stillHereQuestion hereName going input beat)

        let stillOdds = stillAnswers |> List.map fst

        let! goneAnswers =
            if PartyMove.allAway stillOdds then
                ask "movecheck" PartyMove.goneWords (QuestionPrompts.goneQuestion hereName going input beat)
            else
                Threading.Tasks.Task.FromResult []

        let goneOdds = goneAnswers |> List.map fst
        let hasLeft = PartyMove.left stillOdds goneOdds

        let! whereAnswers =
            if hasLeft && not question.Created.IsEmpty then
                ask "movecheck" question.WhereWords (QuestionPrompts.whereQuestion hereName going input beat question)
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
/// `press`: what the map's button comes to (#435). Then nothing is asked: code makes the move, or keeps them there, and says it in the words
/// that the page and later pages are told from.
/// `isAway`: the round has moved them already (#585), so nothing is asked.
let private settleMove (engine: Engine) (world: World) press isAway (input: string) (resolution: Resolution) ct =
    task {
        // They walked there as the page began: the answer's own order for that is no second going, so nothing is asked of it.
        let resolution =
            match press, resolution.Ops |> List.tryFindIndex _.IsMoveParty with
            | Some(PartyMove.Came(_, toward, _)), Some index when resolution.Ops[index] = MoveParty toward ->
                { resolution with
                    Ops = List.removeAt index resolution.Ops }
            | _ -> resolution

        let question = if isAway then None else PartyMove.question world resolution.Ops

        match press, question with
        | Some PartyMove.Remains, _ ->
            let ops = PartyMove.stay world resolution.Ops

            return { resolution with Ops = ops }, None, (if ops = resolution.Ops then [] else markers "stayedhere" 1)
        | Some(PartyMove.Kept(toward, why)), _ ->
            let kept = $"They do not get to {World.placeName world toward}: {why}."

            return
                { telling kept resolution with
                    Ops = PartyMove.stay world resolution.Ops },
                None,
                []
        | Some(PartyMove.Stopped(_, stop, goal, _, _)), _ ->
            let kept =
                $"They get no further than {World.placeName world stop} on the way to {World.placeName world goal}."

            return
                { telling kept resolution with
                    Ops = PartyMove.stay world resolution.Ops },
                None,
                []
        | Some(PartyMove.Goes toward), _ ->
            match PartyMove.goTo world toward resolution.Ops with
            | None -> return resolution, None, []
            | Some ops ->
                let arrived = $"The party comes to {World.placeName world toward}."

                return
                    { telling arrived resolution with
                        Ops = ops },
                    None,
                    markers "pressmoved" 1
        | _, None -> return resolution, None, []
        | _, Some question ->
            let here = world.Locations.TryFind question.Here
            let hereName = here |> Option.map _.Name |> Option.defaultValue (Id.location question.Here)

            let going =
                match Escorted.staying world with
                | [] -> []
                | staying -> World.heroes world |> List.except staying |> List.map _.Name

            let! choice, check, calls = askMove engine hereName going input resolution.Beat question ct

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
/// #250; counted in the page timings as "caredropped"): the hostile check, the quest check, the finish and reward checks (#347, #350), the slip check, the payer's
/// gear check (#280), the sale check (#274), then the party-move check (#182) and the part check (#560). The deal check (#328) goes first: what it drops
/// needs no other question. `pages`: the story before this one. Returns the settled answer, the ops the slip check dropped, the move question as asked,
/// and the side questions' calls. `moved`: a quest's thing that code, and not the answer, handed over (`TermsStep.settle`).
let settle
    (engine: Engine)
    (world: World)
    (pages: Page list)
    (press: PartyMove.Press option)
    (isAway: bool)
    (moved: QuestTerms.Held option)
    (actions: PlannedAction list)
    (rolls: RollResult list)
    (input: string)
    (resolution: Resolution)
    ct
    =
    task {
        let! undealt, _, dealCalls = judgeDeal engine world (Trade.settledSince pages) input resolution.Ops ct
        let filled = Payments.fill world undealt
        let written = CoinOnce.payCharged world filled

        let resolution =
            if written.Length < filled.Length then
                telling "The heroes keep the whole of their pay." resolution
            else
                resolution

        let parts =
            resolution.Ops
            |> List.filter (function
                | KeepPromise(_, inFull, _) -> not inFull
                | _ -> false)
            |> List.length
            |> markers "promisepart"

        // The words of the person spoken to (#379) may hold what these checks look for.
        let beat = Replies.heard world resolution
        let once = Care.once written

        let repeated =
            markers "caredropped" (written.Length - once.Length)
            @ markers "moneydropped" (filled.Length - written.Length)

        let! afterHostile, _, hostileCalls = settleOps engine (hostileCheck actions beat) once ct

        let deeds = Completion.withoutDeed world actions afterHostile
        let undone = markers "questidle" (afterHostile.Length - deeds.Length)

        let! afterQuests, _, questCalls =
            settleOps engine (questCheck world moved actions input beat deeds) deeds ct

        // One reward written whole for every member (#350): shared by code.
        let oneSum = HandIn.oneSum world input beat afterQuests
        let afterReward = oneSum |> Option.fold (fun ops one -> HandIn.share one ops) afterQuests

        let! afterSlips, slips, slipCalls =
            settleOps engine (slipCheck world input beat afterReward) afterReward ct
        // Before the sale check: a stray beside a plain sale would hide its shape.
        let! _, gear, gearCalls = judgeUnnamed engine world pages input afterSlips ct

        let strays = gear |> List.filter (fun (_, _, isKept) -> isKept) |> List.map (fun (op, _, _) -> op)

        let kept, isUnsold = ShopSlip.without world input strays afterSlips
        let idle = ShopSlip.idle world input kept
        let kept = kept |> List.filter (fun op -> not (List.contains op idle))

        let afterGear =
            let says = resolution.Reply |> Option.map _.Says |> Option.defaultValue ""

            ShopSlip.dropShown world input kept
            |> ShopSlip.theirOwn world beat
            |> CoinKept.withoutUntold world input $"{beat} {resolution.Summary} {says}"

        // The beat may have them taken or sold.
        let resolution = if strays.IsEmpty then resolution else telling (PayerGear.told world strays) resolution

        // The reply was written of the sale.
        let resolution =
            if isUnsold then
                { telling "Nothing is sold, and no gold changes hands." resolution with
                    Reply = None }
            else
                resolution

        let! afterCoin, _, coinCalls =
            settleOps engine (coinCheck world actions rolls input beat afterGear) afterGear ct

        let! afterCoin, owedCalls = judgeOwed engine world pages input (strays @ idle) afterCoin ct
        let! afterCoin, takenCalls = judgeCoinTaken engine world input beat afterCoin ct
        // After the coin question: what a hero keeps goes to nobody.
        let afterCoin = CoinOnce.toCompanion world actions afterCoin
        let! afterCoin, _, sideCalls = judgeOneSided engine world pages actions input afterCoin ct
        let! afterSales, _, saleCalls = judgeSale engine world input afterCoin ct

        let unpaid = { resolution with Ops = afterSales }

        let! afterPay, payCalls =
            if Sales.paidLately world pages then
                Threading.Tasks.Task.FromResult(unpaid, [])
            else
                judgeUnpaid engine world input unpaid ct


        let! afterMove, moveCheck, moveCalls = settleMove engine world press isAway input afterPay ct

        // After the move check: a place that it sends them into is not asked about.
        let! afterParts, _, partCalls =
            settleOps engine (partCheck world resolution.Beat afterMove.Ops) afterMove.Ops ct

        let afterMove = { afterMove with Ops = afterParts }

        // The beat and the summary were written of the whole sum for each (#350).
        let settled =
            match oneSum with
            | Some _ -> telling HandIn.told afterMove
            | None -> afterMove

        return
            settled,
            slips |> List.filter (fun (_, _, dropped) -> dropped) |> List.map (fun (op, _, _) -> op),
            moveCheck,
            dealCalls
            @ parts
            @ repeated
            @ hostileCalls
            @ undone
            @ questCalls
            @ markers "rewardshared" (if oneSum.IsSome then 1 else 0)
            @ slipCalls
            @ gearCalls
            @ markers "shopunsold" (if isUnsold then 1 else 0)
            @ coinCalls
            @ owedCalls
            @ takenCalls
            @ sideCalls
            @ saleCalls
            @ payCalls
            @ moveCalls
            @ partCalls
    }
