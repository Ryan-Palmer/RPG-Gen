/// The Resolver step: one answer, one repair pass, the rules applied, and the page's timings.
module RPGGen.Engine.Resolve

open System
open System.Diagnostics
open System.Net.Http
open System.Threading
open FsToolkit.ErrorHandling
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine.Shared
open RPGGen.Engine.Settle

/// One Resolver answer. On a round page (`told`, #210) the answer is one line per turn told, and code joins them into
/// the beat (`RoundTurns.beat`); its turns with no line and lines dropped come back beside it, (0, 0) off a round page.
/// `repliers` (#379): who may answer the party.
let private resolve
    (engine: Engine)
    (world: World)
    (repliers: Character list)
    (told: RoundTurns.Round option)
    (prompt: string)
    ct
    =
    task {
        match told with
        | None ->
            let ids =
                { Schema.Ids.ofWorld world with
                    Repliers = repliers |> List.map (_.Id >> Id.character) }

            let schema = Schema.forType<Resolution> ids
            let! result, raw, call = Llm.runJson<Resolution> engine.Resolver "Resolution" schema prompt ct
            return result |> Result.map (fun resolution -> resolution, (0, 0)), raw, call
        | Some round ->
            let schema = Schema.roundResolution world round
            let! result, raw, call = Llm.runJson<RoundResolution> engine.Resolver "Resolution" schema prompt ct

            let joined (answer: RoundResolution) =
                let beat, missing, extra = RoundTurns.beat round answer.Turns

                { Beat = beat
                  Reply = None
                  Time = Moments 6
                  Ops = answer.Ops
                  Illustration = answer.Illustration
                  Summary = answer.Summary },
                (missing, extra)

            return result |> Result.map joined, raw, call
    }

/// One Resolver answer after the rest rule, applied to the world.
type Attempt =
    {
        Resolution: Resolution
        World: World
        Events: Event list
        Rejected: Rejection list // by the rules (Decide)
        /// Ops code dropped or changed itself, each under its counter's name (`Nets`): "falldropped", "shapedropped",
        /// "companionheld" (for the companion question, #224), "ruledropped", "pricefixed" and
        /// "idledropped" and "moneydropped" (refused, and the answer is right without them: `Decide.Applied.Idle`, #325;
        /// the same money twice, #413), "copydropped" (a thing handed over and made too, #411), "untolddropped" (`Untold`).
        Dropped: (string * Op) list
        /// Code changed a sum the reply (#379) may speak of: a quest's reward brought down (#312), or a price put right
        /// or a sale brought down (#329) while the reply names one; or a shop did not take a thing sold (#328).
        SumChanged: bool
        /// The ops that take a hero's thing nobody spoke of (#284, `LetGo.dropUntold`; #457, `BetweenHeroes.dropUntold`), left out before the rules see them. No repair is
        /// asked for them; on the page they stand with the rejected ops, so the DM screen says which and why.
        Untold: Rejection list
    }

/// Ops under their counter's name (`Nets`).
let private under (name: string) (ops: Op list) = ops |> List.map (fun op -> name, op)

/// Apply one answer: drop any bludgeoning Damage to
/// someone who falls on the page (Mechanics.fallDamage), and fix the shape of its moves (Mechanics.shapeMoves: a party
/// member's MoveCharacter becomes MoveParty, a move to where the party is goes, #131); all are code's own decisions,
/// not rule rejections, so the dropped ops are neither rejected nor requested. The page's time passes first (`Clock.pageTime`, #1: nothing on a
/// rest page or in a fight), so conditions already running can end and one the page adds starts at its end. Then
/// apply the rest.
///
/// Results the dice already fixed are code's too (#133, Rulings): ops for what the mechanics applied (a won shove's
/// Prone, a drunk potion), a hero's conditions (#281) and an AwardXp on a page where code pays XP are dropped the same way, and foes overcome
/// without a fight pay their XP after the ops. A StartQuest for a job on offer goes too (#272, SideQuests.dropStarts). A refused op that
/// would have changed nothing, or is the same money twice, goes last, so it calls for no repair (#325, #413, Decide.Applied.Idle).
/// A thing only made that is there to be taken is handed over instead, and the page asks for that (#424, Decide.Applied.Taken).
/// When a finished quest's reward was brought down (#312, PageLimit.lowered), the beat is followed by the sum that was paid,
/// and code writes the summary, so no later page reads the larger one.
/// `before`: the world before the page's mechanics; `pages`: the story before the page (an agreed price, #324).
let attempt
    (context: Decide.Context)
    (before: World)
    (mechanics: Mechanics.Outcome)
    (pages: Page list)
    (input: string)
    (raw: Resolution)
    =
    let world, rested = mechanics.World, mechanics.Rested
    let intents = mechanics.Played |> List.map (fst >> _.Intent)
    let plan = raw.Beat :: Replies.named world raw @ intents
    let told, taken = LetGo.dropUntold world input plan raw.Ops
    let told, handedOver = BetweenHeroes.dropUntold world input plan told
    let untold = taken @ handedOver
    let unstarted, startsDropped = SideQuests.dropStarts world told
    let afterFall, fallDropped = Mechanics.fallDamage unstarted
    let shaped, shapeDropped, companionHeld = Mechanics.shapeMoves world afterFall
    let priced, priceFixed = Rulings.fixPrices world (Rulings.lastTold pages) mechanics.Played input shaped
    let won = Rulings.haggled world mechanics.Played
    let sale = Sales.capped world won input priced
    let sold = sale |> Option.map _.Ops |> Option.defaultValue priced
    let resold = sale |> Option.map _.Changed |> Option.defaultValue []
    let sourced, conditionsDropped = Rulings.dropHeroConditions world sold
    let unapplied, appliedDropped = Rulings.dropApplied world mechanics.Events sourced
    let ops, xpDropped = Rulings.dropXp before world mechanics.Rolls unapplied
    let time = Clock.pageTime world rested raw.Time
    let timed = Evolve.fold world time
    let paid = Rulings.applyPaying context before timed mechanics.Rolls ops
    let lateDropped = paid.XpDropped |> List.map _.Op
    let xpDropped = xpDropped @ paid.XpDropped

    let requested, beat, summary =
        match paid.Lowered with
        | Some fair -> fair.Ops, $"{raw.Beat} {fair.Told}".Trim(), fair.Summary
        | None ->
            let idle = paid.Idle |> List.map fst |> Set.ofList
            let taken = Map.ofList paid.Taken

            let kept =
                ops
                |> List.indexed
                |> List.filter (fst >> idle.Contains >> not)
                |> List.map (fun (index, op) -> taken.TryFind index |> Option.defaultValue op)

            // The sum the Resolver told was brought down: the page and later ones read what was paid.
            let told text = sale |> Option.map (fun sale -> $"{text} {sale.Told}".Trim()) |> Option.defaultValue text

            // The summary may tell of the op that was left out, and later pages read it (#468).
            let still =
                untold
                |> List.choose (fun left ->
                    match left.Op with
                    | TransferItem(id, _)
                    | DestroyItem(id, _) ->
                        match world.Items.TryFind id, paid.World.Items.TryFind id with
                        | Some { Holder = HeldBy who }, Some item when
                            item.Holder = HeldBy who && Cues.namesThing raw.Summary item
                            ->
                            Some $"{world.Characters[who].Name} keeps {item.Name}."
                        | _ -> None
                    | _ -> None)
                |> List.distinct

            kept, told raw.Beat, String.concat " " (told raw.Summary :: still)

    // What a shopkeeper bought in words is in their shop, and its gold out of the till (#328).
    let shop = sale |> Option.map (Sales.shopAfter won paid.World paid.Events) |> Option.defaultValue []

    let copies, idle =
        paid.Idle |> List.map snd |> List.partition (fun refused -> refused.Errors = [ FoundTwice.reason ])

    let twice, idle = idle |> List.map _.Op |> List.partition Decide.sameMoney

    { Resolution =
        { raw with
            Beat = beat
            Summary = summary
            Ops = requested |> List.filter (fun op -> not (List.contains op lateDropped)) }
      World = Evolve.fold paid.World shop
      Events = time @ paid.Events @ paid.OvercomeXp @ shop
      Rejected = paid.Rejected
      Dropped =
        under "falldropped" (fallDropped |> List.map _.Op)
        @ under "shapedropped" (shapeDropped |> List.map _.Op)
        @ under "companionheld" companionHeld
        @ under "ruledropped" (startsDropped @ (conditionsDropped @ appliedDropped @ xpDropped |> List.map _.Op))
        @ under "pricefixed" (priceFixed @ resold)
        @ under "idledropped" idle
        @ under "moneydropped" twice
        @ under "copydropped" (copies |> List.map _.Op)
        @ under "madetaken" (paid.Taken |> List.map (fun (index, _) -> ops[index]))
        @ under "untolddropped" (untold |> List.map _.Op)
      Untold = untold
      SumChanged =
        paid.Lowered.IsSome
        || resold |> List.exists _.IsTransferItem
        || (not (priceFixed.IsEmpty && resold.IsEmpty)
            && raw.Reply |> Option.exists (_.Says >> Replies.namesSum)) }

/// Keep the repair if the rules accepted at least as many of its ops (an empty repair must not replace a mostly
/// valid answer); on a tie in accepted ops, fewer rejections wins.
let better (first: Attempt) (repair: Attempt) =
    let accepted (attempt: Attempt) = attempt.Resolution.Ops.Length - attempt.Rejected.Length

    if
        accepted repair > accepted first
        || (accepted repair = accepted first && repair.Rejected.Length <= first.Rejected.Length)
    then
        repair
    else
        first

type Resolved =
    {
        Resolution: Resolution
        World: World // after mechanics and the accepted ops
        Events: Event list // the page's time and the accepted ops (mechanics events are in the Mechanics.Outcome)
        Rejected: Rejection list
        /// Ops code dropped or changed itself, each under its counter's name (`Nets`): the kept answer's
        /// (`Attempt.Dropped`, and on a round page those `dropFight` took), and "slipdropped", the bludgeoning Damage
        /// the slip check dropped from the first answer and the repair.
        Dropped: (string * Op) list
        SumChanged: bool // of the kept answer (`Attempt.SumChanged`)
        Repaired: bool
        FirstOps: Op list // the first answer as the model gave it, before the rest rule (the Resolver set scores it)
        First: Attempt // the first answer applied
        ResolveCall: Llm.CallRecord
        RepairCall: Llm.CallRecord option // the repair call, if there was one (kept or not)
        RepairSeconds: float
        /// The side questions' calls (hostile check, quest check, slip check, move check), first answer and repair.
        SettleCalls: Llm.CallRecord list
        /// The party-move questions asked (#182), on the first answer and the repair, in that order.
        MoveChecks: MoveCheck list
        /// The kept answer's party move was made by the move question (#182).
        MoveMade: bool
        /// On a round page (#210), the first answer's turns with no line and lines dropped (`RoundTurns.beat`); (0, 0)
        /// on other pages.
        TurnGaps: int * int
        /// The kept answer's side-question calls and markers (#259): what that pass's hostile, quest and slip checks
        /// changed is counted from these, so a first answer the repair replaced is not counted, nor counted twice.
        KeptSettleCalls: Llm.CallRecord list
    }

/// The Resolver's request for a page. The refused acts of members who could not act, and their refusals, are the page's,
/// not the Resolver's (#115, #385): it would read them as tries. The DM's notebook (#30) is on turn pages only
/// and only when switched on: with it off (or nothing to say) the request is byte-identical.
let private requestFor
    (fight: Combat option)
    (told: RoundTurns.Round option)
    (engine: Engine)
    (before: World)
    (mechanics: Mechanics.Outcome)
    (pages: Page list)
    (input: string)
    (actions: PlannedAction list)
    (answer: Asked.Answer option)
    (joining: Recruit.Answer option)
    (repliers: Character list)
    =
    let resolverSlice = Slice.resolversState fight.IsSome mechanics.World pages

    let shownActions, shownRolls =
        match fight with
        | Some _ -> Mechanics.hideFallen before actions mechanics.Rolls
        | None -> Mechanics.hideUnable before mechanics actions

    let rollText = Slice.rolls mechanics.World shownRolls
    let mechanicsFacts = Slice.facts before mechanics.World mechanics.Events

    let note =
        fight
        |> Option.map (fun fight -> Prompts.combatNote fight.Round (Prompts.downNote before mechanics.World fight))
        |> Option.defaultWith (fun () ->
            Prompts.unableNote before mechanics.World (actions |> List.map _.Actor)
            + OutcomePrompts.note before mechanics.World mechanics pages)

    let pacing =
        match fight with
        | Some _ -> ""
        | None ->
            if engine.Notebook then
                NotebookPrompts.notebookNote
                    before
                    pages
                    (Dangers.strikes pages mechanics.World mechanics.Rolls)
                    (Denials.foundNothing before mechanics.Rolls)
            else
                ""

    let care =
        match fight with
        | Some _ -> ""
        | None -> Prompts.careNote mechanics.World

    let request =
        match told with
        | Some round ->
            Prompts.resolveRoundUser resolverSlice input (Prompts.roundTurns mechanics.World round) mechanicsFacts
        | None -> Prompts.resolveUser resolverSlice input shownActions rollText mechanicsFacts

    request
    + Prompts.questNote mechanics.World
    + care
    + note
    + pacing
    + AskedPrompts.resolverNote mechanics.World answer
    + CompanionPrompts.joinNote mechanics.World joining
    + NightPrompts.resolverNote mechanics.World mechanics.Events
    + Prompts.replyNote (repliers |> List.map (fun person -> person, AskPerson.aim mechanics.World person.Id))

/// What the rules need to judge an answer.
let private contextFor
    (tier: XpAward)
    (rng: Rng)
    (before: World)
    (mechanics: Mechanics.Outcome)
    (pages: Page list)
    (input: string)
    (actions: PlannedAction list)
    (round: RoundPlay option)
    (answer: Asked.Answer option)
    (gift: CharacterId option)
    (joining: Recruit.Answer option)
    : Decide.Context =
    { Rng = rng
      AttackedThisPage = mechanics.Attacked
      // What the page refused or failed (#244), so the Resolver cannot grant it anyway; not on a round page.
      // Nor what the person asked said no to (#263), nor a gift only the player's words told (#261).
      Denials =
        if round.IsSome then
            None
        else
            Some
                { Denials.ofPage before mechanics.Played with
                    Said = input
                    Answer = answer
                    Told = gift
                    Outside =
                        joining
                        |> Option.filter (fun answer -> answer.Reply.IsRefuses || answer.Reply.IsNotAsked)
                        |> Option.map _.Who }
      // On a round page, the foes with a cause to stop fighting (§3.2); off one, nobody is a foe.
      MayStopFighting = Combat.stopCauses mechanics.World actions mechanics.Rolls
      RoundPage = round.IsSome
      // One Hostile foe over the encounter budget a chapter (#134), for the chapter this page is in (#171).
      // The tier is the story's difficulty's (#154).
      Budget = Decide.budgetFor tier pages }

/// On a round page, drop the answer's harm, XP and Prone (the dice and code own them): the answer and the dropped ops.
let private dropFight (fight: Combat option) (mechanics: Mechanics.Outcome) (resolution: Resolution) =
    match fight with
    | None -> resolution, []
    | Some fight ->
        let unharmed, harm, xp = Combat.dropResolverOps fight resolution.Ops
        let kept, prone = Combat.dropResolverProne fight mechanics.Rolls mechanics.Events unharmed

        { resolution with Ops = kept },
        under Nets.harmDropped harm @ under Nets.xpDropped xp @ under Nets.proneDropped prone

/// The first answer's results as span tags.
let private tagFirst (span: Telemetry.Span) (first: Attempt) (slipDropped: (string * Op) list) =
    span.Tag("rpggen.beat", first.Resolution.Beat)
    span.Tag("rpggen.ops", Json.serialize first.Resolution.Ops)
    span.Tag("rpggen.rejected", Json.serialize first.Rejected)
    span.Tag("rpggen.dropped", Json.serialize (first.Dropped @ slipDropped))

let private moved (check: MoveCheck option) = check |> Option.exists _.Moved

/// The page's answer, once an attempt is kept.
let private resolvedFrom
    (firstRaw: Resolution)
    (first: Attempt)
    (resolveCall: Llm.CallRecord)
    (kept: Attempt)
    (repairCall: Llm.CallRecord option)
    (slipDropped: (string * Op) list)
    (settleCalls: Llm.CallRecord list)
    (moveChecks: MoveCheck list, moveMade: bool)
    (fightDropped: (string * Op) list)
    (turnGaps: int * int)
    (keptCalls: Llm.CallRecord list)
    =
    { Resolution =
        { kept.Resolution with
            Ops = kept.Resolution.Ops @ (kept.Untold |> List.map _.Op) }
      World = kept.World
      Events = kept.Events
      Rejected = kept.Rejected @ kept.Untold
      Dropped = kept.Dropped @ slipDropped @ fightDropped
      SumChanged = kept.SumChanged
      Repaired = repairCall.IsSome
      FirstOps = firstRaw.Ops
      First = first
      ResolveCall = resolveCall
      RepairCall = repairCall
      RepairSeconds = repairCall |> Option.map (fun call -> max call.Seconds 0.001) |> Option.defaultValue 0.0
      SettleCalls = settleCalls
      MoveChecks = moveChecks
      MoveMade = moveMade
      TurnGaps = turnGaps
      KeptSettleCalls = keptCalls }

/// Whose work each promise of coin is for (#287), `Settle.settle`, then the stat block of each new creature by its look (#406) and who was handed each new thing (#449,
/// `dealing`). The first answer and the repair's alike. `known`: the creatures already asked about on this page.
let private settleAll
    (engine: Engine)
    (tier: XpAward)
    (world: World)
    deals
    dealing
    actions
    answer
    input
    known
    undropped
    ct
    =
    task {
        let! owed, whoCalls = AskOrPayStep.judgePromises engine world answer input undropped ct
        let! settled, dropped, moveCheck, calls = settle engine world deals actions input owed ct
        let! settled, known, creatureCalls = CreatureStep.settle engine tier world known settled ct
        let! settled, handed, handedCalls = HandedStep.settle engine world dealing actions input settled ct
        return settled, dropped, moveCheck, whoCalls @ calls @ creatureCalls @ handedCalls, known, handed
    }

/// The answer applied to the world. What the rules refuse to hand over (#449) stands as it was written.
let private applied (tryOut: Resolution -> Attempt) (handed: HandedStep.Change list) (raw: Resolution) =
    let first = tryOut raw

    match HandedStep.putBack handed (first.Rejected |> List.map _.Op) raw with
    | None -> first
    | Some written ->
        let again = tryOut written

        { again with
            Dropped = again.Dropped @ under "handedback" (written.Ops |> List.except raw.Ops) }

/// A call after the first. One that throws is a call that failed, not a lost turn (#341).
let private resolveAgain (engine: Engine) world repliers told prompt ct =
    task {
        try
            return! resolve engine world repliers told prompt ct
        with
        | :? OperationCanceledException when ct.IsCancellationRequested -> return raise (OperationCanceledException ct)
        | error -> return Error error.Message, "", marker engine.Resolver.Name
    }

/// Do the player's words only ask, on an answer that charges a member (#490)? `known`: what they were read as already, once
/// for a page. Nothing is asked when nobody pays.
let private readWords (engine: Engine) (world: World) (known: bool option) input (answer: Resolution) ct =
    match known with
    | None when AskOrPay.pays world answer.Ops ->
        AskOrPayStep.judgePay engine input ct |> Task.map (fun (asks, calls) -> Some asks, calls)
    | known -> Threading.Tasks.Task.FromResult(known, [])

/// An answer to words that only ask: no member pays (`AskOrPay.unpaid`). Counted when it still charged one.
let private uncharged (world: World) (asks: bool option) (answer: Resolution) =
    if asks = Some true && AskOrPay.pays world answer.Ops then
        { answer with
            Ops = AskOrPay.unpaid world answer.Ops },
        [ marker "chargedropped" ]
    else
        answer, []

/// The first answer, or a second in its place when the words only ask and the first charged a member (#490): the page must not
/// tell a sale nobody agreed to. Returns the answer, the request it came from, what the words were read as, and the calls.
let private withoutSale (engine: Engine) (world: World) repliers prompt input (first: Resolution) ct =
    task {
        let! asks, payCalls = readWords engine world None input first ct

        if asks <> Some true then
            return first, prompt, asks, payCalls
        else
            let prompt = prompt + QuestionPrompts.askingNote
            let! second, _, call = resolveAgain engine world repliers None prompt ct
            let second = second |> Result.map fst |> Result.defaultValue first
            let answer, dropped = uncharged world asks second
            return answer, prompt, asks, payCalls @ [ { call with Agent = "askagain" } ] @ dropped
    }

/// The repair pass: a second Resolver call on the rejected ops, kept only if it is no worse than the first answer.
let private repairStage
    (fight: Combat option)
    (told: RoundTurns.Round option)
    (tier: XpAward)
    (engine: Engine)
    (before: World)
    (mechanics: Mechanics.Outcome)
    (repliers: Character list)
    (pages: Page list)
    (actions: PlannedAction list)
    (input: string)
    (context: Decide.Context)
    (prompt: string)
    (first: Attempt)
    (firstDrops: (string * Op) list)
    (moveCheck: MoveCheck option)
    (creatures: Map<CreatureStep.Alike, Creatures.Creature option>)
    (dealing: bool)
    (answer: Asked.Answer option)
    (asks: bool option)
    (emit: TurnEvent -> unit)
    ct
    =
    task {
        emit (Stage "repairing")
        use repairSpan = Telemetry.span "repair"

        let! unsettledRepair, _, repairCall =
            resolveAgain engine mechanics.World repliers told (Prompts.repairUser prompt first.Rejected) ct

        let! second, repairSlipDropped, repairMoveCheck, repairSettleCalls, repairDrops, repairHanded =
            match unsettledRepair with
            | Ok(repair, _) ->
                task {
                    let undropped, drops = dropFight fight mechanics repair

                    let! asks, payCalls =
                        if fight.IsSome then
                            Threading.Tasks.Task.FromResult(asks, [])
                        else
                            readWords engine mechanics.World asks input undropped ct

                    let undropped, charged = uncharged mechanics.World asks undropped

                    let! settled, dropped, moveCheck, calls, _, handed =
                        settleAll
                            engine
                            tier
                            mechanics.World
                            (Trade.settledSince pages)
                            dealing
                            actions
                            answer
                            input
                            creatures
                            undropped
                            ct

                    return Ok settled, under "slipdropped" dropped, moveCheck, payCalls @ charged @ calls, drops, handed
                }
            | Error error -> Threading.Tasks.Task.FromResult(Error error, [], None, [], [], [])

        // A repair that fails keeps the first.
        let kept =
            match second with
            | Ok repair -> better first (applied (attempt context before mechanics pages input) repairHanded repair)
            | Error _ -> first

        let keptRepair = obj.ReferenceEquals(kept, first) |> not
        repairSpan.Tag("rpggen.repair.kept", keptRepair)
        repairSpan.Tag("rpggen.rejected", Json.serialize kept.Rejected)
        let drops = if keptRepair then repairDrops else firstDrops
        let moveMade = moved (if keptRepair then repairMoveCheck else moveCheck)

        return kept, repairCall, repairSlipDropped, repairSettleCalls, repairMoveCheck, moveMade, drops
    }

/// Resolve the rolled actions: one Resolver call, then one repair pass if the rules rejected any ops. `round`: the
/// round a round page plays (#99), which tells the turns (#210: one line each, joined into the beat), adds the combat
/// note and drops the answer's harm and XP (Combat.dropResolverOps) and Prone (Combat.dropResolverProne, #117)
/// before the side questions; None on every other page, where nothing differs. `answer`: what the person asked said
/// (#263), a fact for the request's end and for the rules. `gift`: whose gift the player's words told (#261), for the rules. `joining`: what came of an ask to join the party (#224), the
/// same way. `dealing`: the party wants something of a person here (#449), who may hand them a thing.
let resolveWith
    (round: RoundPlay option)
    (answer: Asked.Answer option)
    (gift: CharacterId option)
    (joining: Recruit.Answer option)
    (dealing: bool)
    (tier: XpAward)
    (engine: Engine)
    (before: World)
    (mechanics: Mechanics.Outcome)
    (pages: Page list)
    (input: string)
    (actions: PlannedAction list)
    (rng: Rng)
    (emit: TurnEvent -> unit)
    ct
    =
    taskResult {
        emit (Stage "resolving")
        use span = Telemetry.span "resolve"
        let fight = round |> Option.map _.Fight

        let told =
            round
            |> Option.map (fun play ->
                RoundTurns.ofRound before mechanics.World (Mechanics.hideFallen before actions [] |> fst) play.Outcome)

        // Whom the players can see, and who can talk (#379); a round page has no reply.
        let players = PlayersView.world pages mechanics.World
        let company = if round.IsSome then [] else Asked.company players

        // The words without the acts of those who cannot act (#385): what the question and the Resolver read.
        let said = if round.IsSome then input else Commands.turnSaid before mechanics actions input

        // Nobody answers in place of the one who was asked (#491): code says who may, where it can.
        let! repliers, _, spokenCalls =
            let ask toHero =
                SideQuestions.spokenTo toHero (askOdds engine "spokencheck") mechanics.World pages said company ct

            match Addressed.onPage players company answer joining said with
            | Addressed.Only people ->
                // Counted, so that play shows how often code leaves nobody to answer.
                let silenced = people.IsEmpty && not company.IsEmpty

                Threading.Tasks.Task.FromResult(
                    (people,
                     [],
                     [ if silenced then
                           marker "answernobody" ])
                )
            | Addressed.PerhapsNobody -> ask true
            | Addressed.AnyoneHere -> ask false

        let prompt = requestFor fight told engine before mechanics pages said actions answer joining repliers
        let context = contextFor tier rng before mechanics pages input actions round answer gift joining

        let! (unsettled, turnGaps), _, resolveCall =
            resolve engine mechanics.World repliers told prompt ct |> Task.map withExtras

        span.Tag("rpggen.turngaps", $"{fst turnGaps} {snd turnGaps}")
        let undropped, firstDrops = dropFight fight mechanics unsettled

        let dealing = dealing && round.IsNone

        let! undropped, prompt, asks, payCalls =
            if round.IsSome then
                Threading.Tasks.Task.FromResult(undropped, prompt, None, [])
            else
                withoutSale engine mechanics.World repliers prompt input undropped ct

        let! firstRaw, slipDropped, moveCheck, settleCalls, creatures, handed =
            settleAll
                engine
                tier
                mechanics.World
                (Trade.settledSince pages)
                dealing
                actions
                answer
                input
                Map.empty
                undropped
                ct

        let settleCalls = spokenCalls @ payCalls @ settleCalls
        let slipDropped = under "slipdropped" slipDropped
        // A dropped op does not call for a repair.
        let first = applied (attempt context before mechanics pages input) handed firstRaw
        tagFirst span first slipDropped
        let resolved = resolvedFrom firstRaw first resolveCall

        if first.Rejected.IsEmpty then
            return
                resolved
                    first
                    None
                    slipDropped
                    settleCalls
                    (Option.toList moveCheck, moved moveCheck)
                    firstDrops
                    turnGaps
                    settleCalls
        else
            let! (kept, repairCall, repairSlipDropped, repairSettleCalls, repairMoveCheck, moveMade, drops) =
                repairStage
                    fight
                    told
                    tier
                    engine
                    before
                    mechanics
                    repliers
                    pages
                    actions
                    input
                    context
                    prompt
                    first
                    firstDrops
                    moveCheck
                    creatures
                    dealing
                    answer
                    asks
                    emit
                    ct

            return
                resolved
                    kept
                    (Some repairCall)
                    (slipDropped @ repairSlipDropped)
                    (settleCalls @ repairSettleCalls)
                    (Option.toList moveCheck @ Option.toList repairMoveCheck, moveMade)
                    drops
                    turnGaps
                    (if obj.ReferenceEquals(kept, first) then settleCalls else repairSettleCalls)
    }

/// The page after the whole party falls (#389): code has made its events, so the Resolver writes only the beat, the
/// summary and the shot. Any op it asks for goes, and nothing is asked about the page.
let aftermath
    (engine: Engine)
    (before: World)
    (mechanics: Mechanics.Outcome)
    (pages: Page list)
    (input: string)
    (note: string)
    (emit: TurnEvent -> unit)
    ct
    =
    taskResult {
        emit (Stage "resolving")
        use span = Telemetry.span "resolve"

        let prompt =
            Prompts.resolveUser
                (Slice.resolversState false mechanics.World pages)
                input
                []
                (Slice.rolls mechanics.World mechanics.Rolls)
                (Slice.facts before mechanics.World mechanics.Events)
            + note

        let! (raw, turnGaps), _, resolveCall =
            resolve engine mechanics.World [] None prompt ct |> Task.map withExtras

        let first =
            { Resolution = { raw with Ops = [] }
              World = mechanics.World
              Events = []
              Rejected = []
              Dropped = under "ruledropped" raw.Ops
              SumChanged = false
              Untold = [] }

        tagFirst span first []
        return resolvedFrom raw first resolveCall first None [] [] ([], false) [] turnGaps []
    }

/// Resolve the rolled actions of a page outside a fight. Public so the Resolver's labelled set can call it on frozen
/// worlds with forced dice.
let resolveStep engine before mechanics pages input actions rng emit ct =
    resolveWith None None None None false Encounter.defaultTier engine before mechanics pages input actions rng emit ct

/// A turn page's timings: seconds per stage, and the counters of `Nets`. "movemade": 1 when the party-move question made
/// the kept answer's move (#182). "resampled": model calls whose first reply did not parse, the repair call included;
/// "salvaged": of those, the ones whose two replies were repetition loops and whose second was kept with its repeats
/// dropped (#187); "retried": structured calls that hit a transport failure, waited for LM Studio's model and ran again
/// (#231).
let pageTimings
    (interpretCall: Llm.CallRecord)
    (extraCalls: Llm.CallRecord list)
    (resolved: Resolved)
    (narrateCall: Llm.CallRecord option)
    (totalSeconds: float)
    =
    let counted: Nets.Counted =
        { Calls = extraCalls @ resolved.SettleCalls
          Kept = resolved.KeptSettleCalls
          Dropped = resolved.Dropped }

    let structured = interpretCall :: resolved.ResolveCall :: Option.toList resolved.RepairCall @ extraCalls

    Map
        [ "interpret", interpretCall.Seconds
          "resolve", resolved.ResolveCall.Seconds
          "movemade", (if resolved.MoveMade then 1.0 else 0.0)
          "repair", resolved.RepairSeconds
          "narrate", narrateCall |> Option.map _.Seconds |> Option.defaultValue 0.0
          "narrate_first", narrateCall |> Option.bind _.FirstTokenSeconds |> Option.defaultValue 0.0
          "resampled", structured |> List.filter _.Resampled |> List.length |> float
          "salvaged", structured |> List.filter _.Salvaged |> List.length |> float
          "retried", structured |> List.filter _.Retried.IsSome |> List.length |> float
          "total", totalSeconds
          yield! Nets.read counted ]
