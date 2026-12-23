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
let private resolve (engine: Engine) (world: World) (told: RoundTurns.Round option) (prompt: string) ct =
    task {
        match told with
        | None ->
            let schema = Schema.forType<Resolution>(Schema.Ids.ofWorld world)
            let! result, raw, call = Llm.runJson<Resolution> engine.Resolver "Resolution" schema prompt ct
            return result |> Result.map (fun resolution -> resolution, (0, 0)), raw, call
        | Some round ->
            let schema = Schema.roundResolution world round
            let! result, raw, call = Llm.runJson<RoundResolution> engine.Resolver "Resolution" schema prompt ct

            let joined (answer: RoundResolution) =
                let beat, missing, extra = RoundTurns.beat round answer.Turns

                { Beat = beat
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
        FallDropped: Op list // bludgeoning Damage ops dropped because the same character's Fall does that damage
        ShapeDropped: Op list // moves to where the party already is (Mechanics.shapeMoves, #131)
        CompanionHeld: Op list // a companion's own move or attitude, for the companion question (#224)
        /// Ops for results code already applied by rule (#133: Rulings.dropApplied, Rulings.dropXp), or that code alone starts (#272: SideQuests.dropStarts).
        RuleDropped: Op list
        /// Charges for SRD gear code set to the SRD price, as the Resolver wrote them (#133: Rulings.fixPrices).
        PriceFixed: Op list
        IdleDropped: Op list // refused ops that would have changed nothing (Decide.Applied.Idle, #325)
        /// Each op the rules accepted with the world it was decided against, in the order applied (#251): the
        /// legality question judges it there.
        Accepted: (Op * World) list
        /// Ops the page's denials rejected that the legality question would have asked about (`legalShadow`, #259).
        LegalShadow: int
    }

/// A shadow count (#259): ops the page's denials rejected (#244, `Denials.contradiction`; not the legality question's
/// own refusals) that the legality question (#245) would otherwise have asked about (`Legality.asked`). Each is judged
/// in `world`, the world before the answer's ops, with the answer's accepted ops: a rejected op keeps no world of its
/// own, so this is close to, not exactly, what the question would see. Pure code; 0 off an exploration page.
let legalShadow (denials: Denials.Denials option) (world: World) (accepted: Op list) (rejected: Rejection list) =
    match denials with
    | None -> 0
    | Some denials ->
        rejected
        |> List.filter (fun rejection ->
            rejection.Errors
            |> List.exists (fun error -> Denials.isDenial error && not (error.Contains Legality.questionWords))
            && (Legality.asked denials accepted world rejection.Op).IsSome)
        |> List.length

/// `ops` without `dropped`, each taken out once, the last of equal ops first (a repeat is what changes nothing).
let private without (dropped: Op list) (ops: Op list) =
    List.foldBack
        (fun op (kept, left) ->
            match left |> List.tryFindIndex ((=) op) with
            | Some index -> kept, List.removeAt index left
            | None -> op :: kept, left)
        ops
        ([], dropped)
    |> fst

/// Apply one answer: drop any bludgeoning Damage to
/// someone who falls on the page (Mechanics.fallDamage), and fix the shape of its moves (Mechanics.shapeMoves: a party
/// member's MoveCharacter becomes MoveParty, a move to where the party is goes, #131); all are code's own decisions,
/// not rule rejections, so the dropped ops are neither rejected nor requested. The page's time passes first (`Clock.pageTime`, #1: nothing on a
/// rest page or in a fight), so conditions already running can end and one the page adds starts at its end. Then
/// apply the rest.
///
/// Results the dice already fixed are code's too (#133, Rulings): ops for what the mechanics applied (a won shove's
/// Prone, a drunk potion) and an AwardXp on a page where code pays XP are dropped the same way, and foes overcome
/// without a fight pay their XP after the ops. Refused ops that would have changed nothing are dropped too, so they
/// call for no repair (#325, Decide.Applied.Idle). A StartQuest for a job on offer goes too (#272, SideQuests.dropStarts).
/// `before`: the world before the page's mechanics.
let attempt (context: Decide.Context) (before: World) (mechanics: Mechanics.Outcome) (input: string) (raw: Resolution) =
    let world, rested = mechanics.World, mechanics.Rested
    let unstarted, startsDropped = SideQuests.dropStarts world raw.Ops
    let afterFall, fallDropped = Mechanics.fallDamage unstarted
    let shaped, shapeDropped, companionHeld = Mechanics.shapeMoves world afterFall
    let priced, priceFixed = Rulings.fixPrices world input shaped
    let unapplied, appliedDropped = Rulings.dropApplied world mechanics.Events priced
    let ops, xpDropped = Rulings.dropXp before world mechanics.Rolls unapplied
    let time = Clock.pageTime world rested raw.Time
    let timed = Evolve.fold world time
    let paid = Rulings.applyPaying context before timed mechanics.Rolls ops
    let lateDropped = paid.XpDropped |> List.map _.Op
    let xpDropped = xpDropped @ paid.XpDropped
    let idle = paid.Idle |> List.map _.Op

    { Resolution =
        { raw with
            Ops = ops |> List.filter (fun op -> not (List.contains op lateDropped)) |> without idle }
      World = paid.World
      Events = time @ paid.Events @ paid.OvercomeXp
      Rejected = paid.Rejected
      FallDropped = fallDropped |> List.map _.Op
      ShapeDropped = shapeDropped |> List.map _.Op
      CompanionHeld = companionHeld
      RuleDropped = startsDropped @ (appliedDropped @ xpDropped |> List.map _.Op)
      PriceFixed = priceFixed
      IdleDropped = idle
      Accepted = paid.Accepted
      LegalShadow = legalShadow context.Denials timed (paid.Accepted |> List.map fst) paid.Rejected }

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
        FallDropped: Op list // of the kept answer (Attempt.FallDropped)
        ShapeDropped: Op list // of the kept answer (Attempt.ShapeDropped)
        CompanionHeld: Op list // of the kept answer (Attempt.CompanionHeld, #224)
        RuleDropped: Op list // of the kept answer (Attempt.RuleDropped, #133)
        PriceFixed: Op list // of the kept answer (Attempt.PriceFixed, #133)
        IdleDropped: Op list // of the kept answer (Attempt.IdleDropped, #325)
        SlipDropped: Op list // bludgeoning Damage the slip check dropped, from the first answer and the repair
        /// On a round page (#99), the kept answer's Damage to combatants, dropped before anything else (the dice did
        /// the harm); empty on other pages.
        HarmDropped: Op list
        /// On a round page, the kept answer's AwardXp ops, dropped (code awards the fight's XP); empty on other pages.
        XpDropped: Op list
        /// On a round page (#117), the kept answer's Prone on combatants who lost no contest, dropped (code owns Prone
        /// in a fight: Combat.dropResolverProne); empty on other pages.
        ProneDropped: Op list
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
        /// The legality questions asked (#245), on the first answer and the repair, in that order.
        LegalChecks: Legality.Checked list
        /// The kept answer's side-question calls and markers (#259): what that pass's hostile, quest and slip checks
        /// changed is counted from these, so a first answer the repair replaced is not counted, nor counted twice.
        KeptSettleCalls: Llm.CallRecord list
        /// Ops the page's denials rejected on the kept answer that the legality question would have asked about
        /// (#259, `Attempt.LegalShadow`).
        LegalShadow: int
    }

/// The Resolver's request for a page. A round's refused orders of members who could not act, and their refusals, are
/// the page's, not the Resolver's (#115): it would read them as tries. The DM's notebook (#30) is on turn pages only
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
    =
    let resolverSlice = Slice.stateSlice mechanics.World pages

    let shownActions, shownRolls =
        match fight with
        | Some _ -> Mechanics.hideFallen before actions mechanics.Rolls
        | None -> actions, mechanics.Rolls

    let rollText = Slice.rolls mechanics.World shownRolls
    let mechanicsFacts = Slice.facts before mechanics.World mechanics.Events

    let note =
        fight
        |> Option.map (fun fight -> Prompts.combatNote fight.Round (Prompts.downNote before mechanics.World fight))
        |> Option.defaultValue ""

    let pacing =
        match fight with
        | Some _ -> ""
        | None -> if engine.Notebook then NotebookPrompts.notebookNote before pages else ""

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

/// What the rules need to judge an answer.
let private contextFor
    (tier: XpAward)
    (rng: Rng)
    (before: World)
    (mechanics: Mechanics.Outcome)
    (pages: Page list)
    (actions: PlannedAction list)
    (round: RoundPlay option)
    (answer: Asked.Answer option)
    (joining: Recruit.Answer option)
    : Decide.Context =
    { Rng = rng
      AttackedThisPage = mechanics.Attacked
      // What the page refused or failed (#244), so the Resolver cannot grant it anyway; not on a round page.
      // Nor what the person asked said no to (#263).
      Denials =
        if round.IsSome then
            None
        else
            Some
                { Denials.ofPage before mechanics.Played with
                    Answer = answer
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
    | None -> resolution, ([], [], [])
    | Some fight ->
        let unharmed, harm, xp = Combat.dropResolverOps fight resolution.Ops
        let kept, prone = Combat.dropResolverProne fight mechanics.Rolls unharmed
        { resolution with Ops = kept }, (harm, xp, prone)

/// The legality question on an applied answer (#245, Core/Legality.fs): ask about the risky ops Core accepted; when
/// any is refused, apply the same answer again with those refused (`Denials.withQuestioned`), so they are rejected and
/// the repair sees why. Off a Resolver's exploration page (no denials) nothing is asked. A page with nothing refused
/// is applied once, as before. Returns the attempt, the context the repair is judged with, the questions as asked and
/// the calls. Only the ops the rules accepted are asked about, each in the world it was decided against
/// (`Attempt.Accepted`, #251), so an op the rules rejected is asked when a later answer (the repair) is accepted with
/// it. `odds` asks one question in one order (`Settle.legalityOdds`, or a fake in tests).
let judgedWith
    (odds: string -> string -> CancellationToken -> Threading.Tasks.Task<Map<string, float> option * Llm.CallRecord>)
    (before: World)
    (mechanics: Mechanics.Outcome)
    (pages: Page list)
    (input: string)
    (context: Decide.Context)
    (raw: Resolution)
    (applied: Attempt)
    ct
    =
    task {
        match context.Denials with
        | None -> return applied, context, [], []
        | Some denials ->
            // A yes for a fair price settles nothing when the price was rejected (#263): the question is asked.
            let asking =
                { denials with
                    Answer = Asked.paidFor mechanics.World (applied.Rejected |> List.map _.Op) denials.Answer }

            let! refused, checks, calls =
                askLegality odds mechanics.World pages input mechanics.Rolls asking applied.Accepted ct

            // Only what the question asked and let pass is judged for the repair (review, 19 Dec).
            let judgedDenials =
                denials |> Denials.withJudged (Legality.passed asking applied.Accepted (List.map fst refused))

            if refused.IsEmpty then
                return
                    applied,
                    { context with
                        Denials = Some judgedDenials },
                    checks,
                    calls
            else
                let context =
                    { context with
                        Denials = Some(Denials.withQuestioned refused judgedDenials) }

                return attempt context before mechanics input raw, context, checks, calls
    }

/// `judgedWith` against the engine's model.
let private judged (engine: Engine) = judgedWith (legalityOdds engine)

/// The first answer's results as span tags.
let private tagFirst (span: Telemetry.Span) (first: Attempt) (slipDropped: Op list) =
    span.Tag("rpggen.beat", first.Resolution.Beat)
    span.Tag("rpggen.ops", Json.serialize first.Resolution.Ops)
    span.Tag("rpggen.rejected", Json.serialize first.Rejected)
    span.Tag("rpggen.falldropped", Json.serialize first.FallDropped)
    span.Tag("rpggen.shapedropped", Json.serialize first.ShapeDropped)
    span.Tag("rpggen.ruledropped", Json.serialize first.RuleDropped)
    span.Tag("rpggen.pricefixed", Json.serialize first.PriceFixed)
    span.Tag("rpggen.idledropped", Json.serialize first.IdleDropped)
    span.Tag("rpggen.slipdropped", Json.serialize slipDropped)

let private moved (check: MoveCheck option) = check |> Option.exists _.Moved

/// The page's answer, once an attempt is kept.
let private resolvedFrom
    (firstRaw: Resolution)
    (first: Attempt)
    (resolveCall: Llm.CallRecord)
    (kept: Attempt)
    (repairCall: Llm.CallRecord option)
    (slipDropped: Op list)
    (settleCalls: Llm.CallRecord list)
    (moveChecks: MoveCheck list, moveMade: bool)
    (harm, xp, prone)
    (turnGaps: int * int)
    (legalChecks: Legality.Checked list)
    (keptCalls: Llm.CallRecord list)
    =
    { Resolution = kept.Resolution
      World = kept.World
      Events = kept.Events
      Rejected = kept.Rejected
      FallDropped = kept.FallDropped
      ShapeDropped = kept.ShapeDropped
      CompanionHeld = kept.CompanionHeld
      RuleDropped = kept.RuleDropped
      PriceFixed = kept.PriceFixed
      IdleDropped = kept.IdleDropped
      SlipDropped = slipDropped
      HarmDropped = harm
      XpDropped = xp
      ProneDropped = prone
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
      LegalChecks = legalChecks
      KeptSettleCalls = keptCalls
      LegalShadow = kept.LegalShadow }

/// The repair pass: a second Resolver call on the rejected ops, kept only if it is no worse than the first answer.
let private repairStage
    (fight: Combat option)
    (told: RoundTurns.Round option)
    (engine: Engine)
    (before: World)
    (mechanics: Mechanics.Outcome)
    (pages: Page list)
    (actions: PlannedAction list)
    (input: string)
    (context: Decide.Context)
    (prompt: string)
    (first: Attempt)
    (firstDrops: Op list * Op list * Op list)
    (moveCheck: MoveCheck option)
    (emit: TurnEvent -> unit)
    ct
    =
    task {
        emit (Stage "repairing")
        use repairSpan = Telemetry.span "repair"

        let! unsettledRepair, _, repairCall =
            resolve engine mechanics.World told (Prompts.repairUser prompt first.Rejected) ct

        let! second, repairSlipDropped, repairMoveCheck, repairSettleCalls, repairDrops =
            match unsettledRepair with
            | Ok(repair, _) ->
                let undropped, drops = dropFight fight mechanics repair

                settle engine mechanics.World actions input undropped ct
                |> Task.map (fun (settled, dropped, moveCheck, calls) -> Ok settled, dropped, moveCheck, calls, drops)
            | Error error -> Threading.Tasks.Task.FromResult(Error error, [], None, [], ([], [], []))

        // A repair that fails keeps the first. The repair's own risky ops are asked about too (#245).
        let! judgedRepair, legalChecks, legalCalls =
            match second with
            | Ok repair ->
                task {
                    let applied = attempt context before mechanics input repair

                    let! repaired, _, checks, calls =
                        judged engine before mechanics pages input context repair applied ct

                    return Some repaired, checks, calls
                }
            | Error _ -> Threading.Tasks.Task.FromResult(None, [], [])

        let kept =
            match judgedRepair with
            | Some repair -> better first repair
            | None -> first

        let keptRepair = obj.ReferenceEquals(kept, first) |> not
        repairSpan.Tag("rpggen.repair.kept", keptRepair)
        repairSpan.Tag("rpggen.rejected", Json.serialize kept.Rejected)
        let drops = if keptRepair then repairDrops else firstDrops
        let moveMade = moved (if keptRepair then repairMoveCheck else moveCheck)

        return
            kept,
            repairCall,
            repairSlipDropped,
            repairSettleCalls @ legalCalls,
            repairMoveCheck,
            moveMade,
            drops,
            legalChecks
    }

/// Resolve the rolled actions: one Resolver call, then one repair pass if the rules rejected any ops. `round`: the
/// round a round page plays (#99), which tells the turns (#210: one line each, joined into the beat), adds the combat
/// note and drops the answer's harm and XP (Combat.dropResolverOps) and Prone (Combat.dropResolverProne, #117)
/// before the side questions; None on every other page, where nothing differs. `answer`: what the person asked said
/// (#263), a fact for the request's end and for the rules. `joining`: what came of an ask to join the party (#224), the
/// same way.
let resolveWith
    (round: RoundPlay option)
    (answer: Asked.Answer option)
    (joining: Recruit.Answer option)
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

        let prompt = requestFor fight told engine before mechanics pages input actions answer joining
        let context = contextFor tier rng before mechanics pages actions round answer joining

        let! (unsettled, turnGaps), _, resolveCall =
            resolve engine mechanics.World told prompt ct |> Task.map withExtras

        span.Tag("rpggen.turngaps", $"{fst turnGaps} {snd turnGaps}")
        let undropped, firstDrops = dropFight fight mechanics unsettled

        let! firstRaw, slipDropped, moveCheck, settleCalls =
            settle engine mechanics.World actions input undropped ct
        // A dropped op does not call for a repair. The legality question (#245) may reject risky ops.
        let! first, context, firstChecks, legalCalls =
            judged
                engine
                before
                mechanics
                pages
                input
                context
                firstRaw
                (attempt context before mechanics input firstRaw)
                ct

        let settleCalls = settleCalls @ legalCalls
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
                    firstChecks
                    settleCalls
        else
            let! (kept, repairCall, repairSlipDropped, repairSettleCalls, repairMoveCheck, moveMade, drops, repairChecks) =
                repairStage
                    fight
                    told
                    engine
                    before
                    mechanics
                    pages
                    actions
                    input
                    context
                    prompt
                    first
                    firstDrops
                    moveCheck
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
                    (firstChecks @ repairChecks)
                    (if obj.ReferenceEquals(kept, first) then settleCalls else repairSettleCalls)
    }

/// Resolve the rolled actions of a page outside a fight. Public so the Resolver's labelled set can call it on frozen
/// worlds with forced dice.
let resolveStep engine before mechanics pages input actions rng emit ct =
    resolveWith None None None Encounter.defaultTier engine before mechanics pages input actions rng emit ct

/// A turn page's timings: seconds per stage, plus counts kept with them ("restadded": the rest check added a
/// rest; "hostilecheck", "questcheck", "slipcheck": seconds of those side questions; "legalcheck": seconds of the legality question, #245, and "legalasked", "legalrefused", "legalunclear" (some order with missing odds or too little mass) and "legalnear" (NO at least half in every order, not refused): its questions; "falldropped": its Damage ops dropped because a Fall does that damage, and "shapedropped": its moves to where the party already is (#131), and "ruledropped": its ops for results code already applied by rule (#133), which are in neither Requested (and "pricefixed": its charges for SRD gear set to the SRD price, #133)
/// nor Rejected, as are "idledropped": refused ops that would have changed nothing (#325); "slipdropped": Damage ops the slip check dropped, first answer and repair; "movecheck": seconds of the party-move question and its new-place call, "movemade": 1 when that question made the kept answer's party move (#182); "resampled": model calls whose first reply did not parse, the repair call included; "salvaged": of those, the ones whose two replies were repetition loops and whose second was kept with its repeats dropped, #187; "retried": structured calls that hit a transport failure, waited for LM Studio's model and ran again, #231).
/// "companioncheck": seconds of the companion questions (#224), with "companionasked" (people asked about), "companionheld"
/// (a companion's own moves and attitudes held for them, not in "shapedropped") and "companionstayed" (of those, the ones nobody parted by).
/// Net counters (#259, docs/evals.md "Nets"): how often each side question or code check was asked and how often it
/// changed the outcome: "attackasked"/"attackchanged" (and "attacker" seconds), "magicasked"/"magicrefused" (and
/// "magiccheck" seconds), "rollasked"/"rollsettled", "restasked", "ownerasked"/"ownerother", "objectrefused",
/// "rulingasked"/"rulingused", "hostileasked"/"hostiledemoted", "questasked"/"questheld", "slipasked"/"slipchanged",
/// "saleasked"/"saleturned" (#274, and "salecheck" seconds), "coinsdropped" (coins that repeat a seller's gain, #282),
/// "caredropped" (coin that repeats paid care's price, #250),
/// "gearasked"/"geardropped" (#280, and "gearcheck" seconds; "gearfound": dropped in the first answer and the repair together)
/// (asked: both passes; demoted, held, changed and turned: the kept answer only, `Resolved.KeptSettleCalls`); and two shadow
/// counts, where an earlier layer hides a later one: "absentshadow" (attacks the first named-target check refused that
/// the attack question would have asked about) and "legalshadow" (`Attempt.LegalShadow`).
/// The person asked (#263): "askedcheck" and "personcheck" seconds (the reader; the person's two orders), and the counts
/// "personasked" (a question put to somebody), "persontold" (of those, the player's words told the answer), "personyes",
/// "personno" and "personunclear".
/// Someone asked to join the party (#224): "joincheck" seconds (whether typed words ask it, and how willing they are) and
/// "joinclass" (the class they take up), and the counts "joinasked", "joinyes", "joinno" and "joinoutside" (words that may say so, and nobody asked).
let pageTimings
    (interpretCall: Llm.CallRecord)
    (extraCalls: Llm.CallRecord list)
    (resolved: Resolved)
    (narrateCall: Llm.CallRecord option)
    (totalSeconds: float)
    =
    let byAgent name = extraCalls |> List.filter (fun call -> call.Agent = name)
    let secondsOf name = byAgent name |> List.sumBy _.Seconds
    let count name = float (byAgent name).Length

    let settled name = resolved.SettleCalls |> List.filter (fun call -> call.Agent = name) |> List.length |> float

    let kept name = resolved.KeptSettleCalls |> List.filter (fun call -> call.Agent = name) |> List.length |> float
    let structured = interpretCall :: resolved.ResolveCall :: Option.toList resolved.RepairCall @ extraCalls

    Map
        [ "interpret", interpretCall.Seconds
          "objects", secondsOf "objects"
          "targets", secondsOf "targets"
          "targetasked", float (byAgent "targets").Length
          "ownercheck", secondsOf "ownercheck"
          "ownerasked", count "ownerasked"
          "ownerother", count "ownerother"
          "objectrefused", count "objectrefused"
          "attacker", secondsOf "attacker"
          "attackasked", count "attacker"
          "attackchanged", count "attackchanged"
          "absentshadow", count "absentshadow"
          "magiccheck", secondsOf "magiccheck"
          "magicasked", count "magicasked"
          "magicrefused", count "magicrefused"
          "askedcheck", secondsOf "asked"
          "personcheck", secondsOf "personcheck"
          "personasked", count "personasked"
          "persontold", count "persontold"
          "personyes", count "personyes"
          "personno", count "personno"
          "personunclear", count "personunclear"
          "joincheck", secondsOf "joincheck"
          "joinclass", secondsOf "joinclass"
          "joinasked", count "joinasked"
          "joinyes", count "joinyes"
          "joinno", count "joinno"
          "joinoutside", count "joinoutside"
          "joinaside", count "joinaside"
          "rollasked", count "rollasked"
          "rollsettled", count "rollsettled"
          "restasked", count "restasked"
          "rulingasked", count "rulingasked"
          "rulingused", count "rulingused"
          "rollcheck", secondsOf "rollcheck"
          "restcheck", secondsOf "restcheck"
          "rulingcheck", secondsOf "rulingcheck"
          "restadded", float (byAgent "restadded").Length
          "dckept", float (byAgent "dckept").Length
          "dcchanged", float (byAgent "dcchanged").Length
          "falldropped", float resolved.FallDropped.Length
          "shapedropped", float resolved.ShapeDropped.Length
          "ruledropped", float resolved.RuleDropped.Length
          "pricefixed", float resolved.PriceFixed.Length
          "idledropped", float resolved.IdleDropped.Length
          "resolve", resolved.ResolveCall.Seconds
          "hostilecheck",
          resolved.SettleCalls
          |> List.filter (fun call -> call.Agent = "hostilecheck")
          |> List.sumBy _.Seconds
          "questcheck",
          resolved.SettleCalls |> List.filter (fun call -> call.Agent = "questcheck") |> List.sumBy _.Seconds
          "slipcheck",
          resolved.SettleCalls |> List.filter (fun call -> call.Agent = "slipcheck") |> List.sumBy _.Seconds
          "slipdropped", float resolved.SlipDropped.Length
          "hostileasked", settled "hostileasked"
          "hostiledemoted", kept "hostiledemoted"
          "questasked", settled "questasked"
          "questheld", kept "questheld"
          "slipasked", settled "slipasked"
          "slipchanged", kept "slipchanged"
          "salecheck",
          resolved.SettleCalls |> List.filter (fun call -> call.Agent = "salecheck") |> List.sumBy _.Seconds
          "saleasked", settled "saleasked"
          "saleturned", kept "saleturned"
          "gearcheck",
          resolved.SettleCalls |> List.filter (fun call -> call.Agent = "gearcheck") |> List.sumBy _.Seconds
          "gearasked", settled "gearasked"
          "geardropped", kept "geardropped"
          "gearfound", settled "geardropped"
          "coinsdropped", kept "coinsdropped"
          "caredropped", kept "caredropped"
          "legalshadow", float resolved.LegalShadow
          "legalcheck",
          resolved.SettleCalls |> List.filter (fun call -> call.Agent = "legalcheck") |> List.sumBy _.Seconds
          "legalasked", float resolved.LegalChecks.Length
          "legalrefused", resolved.LegalChecks |> List.filter _.Refused |> List.length |> float
          "legalunclear", resolved.LegalChecks |> List.filter Legality.unclear |> List.length |> float
          "legalnear", resolved.LegalChecks |> List.filter Legality.near |> List.length |> float
          "movecheck",
          resolved.SettleCalls
          |> List.filter (fun call -> call.Agent = "movecheck" || call.Agent = "newplace")
          |> List.sumBy _.Seconds
          "companioncheck",
          resolved.SettleCalls
          |> List.filter (fun call -> call.Agent = "companioncheck")
          |> List.sumBy _.Seconds
          "companionheld", float resolved.CompanionHeld.Length
          "companionasked", settled "companionasked"
          "companionstayed", settled "companionstayed"
          "movemade", (if resolved.MoveMade then 1.0 else 0.0)
          "repair", resolved.RepairSeconds
          "narrate", narrateCall |> Option.map _.Seconds |> Option.defaultValue 0.0
          "narrate_first", narrateCall |> Option.bind _.FirstTokenSeconds |> Option.defaultValue 0.0
          "resampled", structured |> List.filter _.Resampled |> List.length |> float
          "salvaged", structured |> List.filter _.Salvaged |> List.length |> float
          "retried", structured |> List.filter _.Retried.IsSome |> List.length |> float
          "total", totalSeconds ]
