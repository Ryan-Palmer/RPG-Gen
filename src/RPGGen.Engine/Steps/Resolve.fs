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
/// the beat (`RoundTurns.beat`); what was wrong with its lines comes back beside it, nothing off a round page.
/// `repliers` (#379): who may answer the party; `mustReply`: one of them does.
let private resolve
    (engine: Engine)
    (world: World)
    (repliers: Character list)
    (mustReply: bool)
    (told: RoundTurns.Round option)
    (prompt: string)
    ct
    =
    task {
        match told with
        | None ->
            let ids =
                { Schema.Ids.ofWorld world with
                    Repliers = repliers |> List.map (_.Id >> Id.character)
                    MustReply = mustReply }

            let schema = Schema.forType<Resolution> ids
            let! result, raw, call = Llm.runJson<Resolution> engine.Resolver "Resolution" schema prompt ct
            return result |> Result.map (fun resolution -> resolution, RoundTurns.Gaps.None), raw, call
        | Some round ->
            let schema = Schema.roundResolution world (repliers |> List.tryHead |> Option.map _.Id) round
            let! result, raw, call = Llm.runJson<RoundResolution> engine.Resolver "Resolution" schema prompt ct

            let joined (answer: RoundResolution) =
                let beat, gaps = RoundTurns.beat (Slice.name world) (Prompts.plainTurn world round) round answer.Turns

                let reply =
                    answer.Reply |> Option.map (Replies.shortened AimPrompts.mostWords AimPrompts.longestSentence)

                // Cut to nothing, its own words are kept in the calls.
                match reply with
                | Some { Says = "" } -> Nets.replyDropped "TooLong" answer.Reply
                | _ -> ()

                { Beat = beat
                  Reply = reply
                  Time = Moments 6
                  Ops = answer.Ops
                  Illustration = answer.Illustration
                  Summary = answer.Summary },
                gaps

            return result |> Result.map joined, raw, call
    }

/// One Resolver answer after the rest rule, applied to the world.
type Attempt =
    {
        Resolution: Resolution
        World: World
        Events: Event list
        Rejected: Rejection list // by the rules (Decide)
        BlowRefused: bool // one of them is a blow outside a fight (`Decide.isBlowOutsideFight`, #578)
        /// Ops code dropped or changed itself, each under its counter's name (`Nets`): "falldropped", "shapedropped",
        /// "companionheld" (for the companion question, #224), "ruledropped", "pricefixed" and
        /// "idledropped" and "moneydropped" (refused, and the answer is right without them: `Decide.Applied.Idle`, #325;
        /// the same money twice, #413), "copydropped" (a thing handed over and made too, #411), "untolddropped" (`Untold`).
        Dropped: (string * Op) list
        /// Code changed a sum the reply (#379) may speak of: a quest's reward brought down (#312), or a price put right
        /// or a sale brought down (#329) while the reply names one; or a shop did not take a thing sold (#328).
        SumChanged: bool
        /// The ops that take a hero's thing nobody spoke of (#284, `LetGo.dropUntold`; #457, `BetweenHeroes.dropUntold`), or a hero's weapon in a
        /// fight (`LetGo.dropWeapons`; #535, `Throws.dropMoved`), left out before the rules see them. No repair is asked for them; on the page they stand with the rejected ops, so the DM screen says which and why.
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
/// `actions`: the page's; on a round page every order played, where `mechanics.Played` is empty.
let attempt
    (context: Decide.Context)
    (before: World)
    (mechanics: Mechanics.Outcome)
    (pages: Page list)
    (actions: PlannedAction list)
    (input: string)
    (raw: Resolution)
    =
    let world, rested = mechanics.World, mechanics.Rested
    let intents = mechanics.Played |> List.map (fst >> _.Intent)
    let plan = raw.Beat :: Replies.named world raw @ intents
    let told, taken = LetGo.dropUntold world input plan raw.Ops
    let told, handedOver = BetweenHeroes.dropUntold world input plan told

    let told, doneAlready, held =
        // A party that gives up may lose its arms.
        let isGivenUp = mechanics.Events |> List.contains (FightEnded FightEnd.Surrendered)

        if context.RoundPage && not isGivenUp then
            let told, kept = LetGo.dropWeapons world actions [ raw.Beat ] told
            // What code has moved itself (#535).
            let told, again, moved = Throws.dropMoved world told
            let told, made = Arms.dropMade world told
            told, again @ made, kept @ moved
        else
            told, [], []

    let untold = taken @ handedOver @ held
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
    let judged = Rulings.applyPaying context before timed mechanics.Rolls ops

    let paid =
        let refused = (judged.Rejected @ List.map snd judged.Idle) |> List.map _.Op

        let events =
            judged.Events
            // A thing a new person carries that the answer also makes by itself is one thing (#545).
            |> OneThing.settle timed raw.Beat ops refused
            // A weapon thrown with no fight on is in hand again as the next page begins (#554).
            |> Throws.marked timed actions

        if events = judged.Events then
            judged
        else
            { judged with
                Events = events
                World = Evolve.fold timed (events @ judged.OvercomeXp) }

    // The ops that were not idle, each with its place in the answer.
    let tried =
        let idle = paid.Idle |> List.map fst |> Set.ofList
        ops |> List.indexed |> List.filter (fst >> idle.Contains >> not)

    let lateDropped = paid.XpDropped |> List.map _.Op
    let xpDropped = xpDropped @ paid.XpDropped

    let requested, beat, summary =
        match paid.Lowered with
        | Some fair -> fair.Ops, $"{raw.Beat} {fair.Told}".Trim(), fair.Summary
        | None ->
            let taken = Map.ofList paid.Taken

            let kept = tried |> List.map (fun (index, op) -> taken.TryFind index |> Option.defaultValue op)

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

    // A hero's potion that a `Heal` was poured from is used up (#530); the answer seldom says so itself.
    let poured =
        // One for one: of a Heal written twice, one stood.
        (List.map snd tried, paid.Rejected)
        ||> List.fold (fun left refused ->
            match left |> List.tryFindIndex ((=) refused.Op) with
            | Some index -> List.removeAt index left
            | None -> left)
        |> List.choose (function
            | Heal(who, reason, _) -> Some(who, reason)
            | _ -> None)
        |> Potions.poured world paid.World paid.Events

    let copies, idle =
        paid.Idle |> List.map snd |> List.partition (fun refused -> refused.Errors = [ FoundTwice.reason ])

    let twice, idle = idle |> List.map _.Op |> List.partition Decide.sameMoney

    { Resolution =
        { raw with
            Beat = beat
            Summary = summary
            Ops = requested |> List.filter (fun op -> not (List.contains op lateDropped)) }
      World = Evolve.fold paid.World (poured @ shop)
      Events = time @ paid.Events @ poured @ paid.OvercomeXp @ shop
      Rejected = paid.Rejected
      BlowRefused =
        paid.Rejected
        |> List.exists (function
            // Whoever struck may have come or left in this same answer.
            | { Op = Damage(who, reason, _, _) } ->
                [ world; paid.World ]
                |> List.exists (fun world -> Decide.isBlowOutsideFight context world who reason)
            | _ -> false)
      Dropped =
        under "falldropped" (fallDropped |> List.map _.Op)
        @ under "shapedropped" (shapeDropped |> List.map _.Op)
        @ under "companionheld" companionHeld
        @ under
            "ruledropped"
            (startsDropped @ doneAlready @ (conditionsDropped @ appliedDropped @ xpDropped |> List.map _.Op))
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
/// valid answer); on a tie in accepted ops, fewer rejections wins. A repair that no longer has a refused blow is
/// kept whatever its length: it is asked to drop the ops that tell of the wound too, and the first answer's beat tells it (#578).
let better (first: Attempt) (repair: Attempt) =
    let accepted (attempt: Attempt) = attempt.Resolution.Ops.Length - attempt.Rejected.Length

    if
        (first.BlowRefused && not repair.BlowRefused)
        || accepted repair > accepted first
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
        /// On a round page (#210), the first answer's turns with no line and lines dropped (`RoundTurns.beat`); none
        /// on other pages.
        TurnGaps: RoundTurns.Gaps
        /// The kept answer's side-question calls and markers (#259): what that pass's hostile, quest and slip checks
        /// changed is counted from these, so a first answer the repair replaced is not counted, nor counted twice.
        KeptSettleCalls: Llm.CallRecord list
        /// Who stood in the way of a job's goal on the page (#334, `JobVisit`).
        InTheWay: CharacterId option
        /// The jobs whose goal somebody stopped the party from meeting.
        Stopped: HookKey list
        /// The jobs that an answer ended though they are not done (`JobDone`): the first answer's and the repair's.
        Doubts: JobStory.Told list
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
    (won: Character list)
    =
    let resolverSlice = Slice.resolversState fight.IsSome mechanics.World pages

    let shownActions, shownRolls =
        match fight with
        | Some _ -> Mechanics.hideFallen before actions mechanics.Rolls
        | None -> Mechanics.hideUnable before mechanics actions

    let rollText = Slice.rolls mechanics.World shownRolls
    let isPartly = told |> Option.exists (fun round -> round.Turns |> List.exists _.Said.IsSome)
    let mechanicsFacts = Slice.facts before mechanics.World mechanics.Events

    let note =
        fight
        |> Option.map (fun fight ->
            Prompts.combatNote fight.Round isPartly (Prompts.downNote before mechanics.World fight))
        |> Option.defaultWith (fun () ->
            Prompts.unableNote before mechanics.World (actions |> List.map _.Actor)
            + OutcomePrompts.note before mechanics.World mechanics pages)

    let pacing =
        match fight with
        | Some _ -> ""
        | None ->
            if engine.Notebook then
                // A danger that ends on this page has a note of its own (#570).
                let givesWay = Dangers.givesWay pages mechanics.World actions mechanics.Rolls

                let shown = if givesWay.IsSome then { before with Notebook.Danger = None } else before

                NotebookPrompts.notebookNote
                    shown
                    pages
                    (Dangers.strikes pages mechanics.World actions mechanics.Rolls)
                    (Denials.foundNothing before mechanics.Rolls)
                    (WayClue.told mechanics.Events).IsSome
                + (givesWay |> Option.map (DangerPrompts.note pages mechanics.World actions) |> Option.defaultValue "")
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
    + ArcPrompts.truthNote before
    + (if fight.IsSome then "" else Prompts.residentsNote mechanics.World)
    + pacing
    + AskedPrompts.resolverNote mechanics.World answer
    + CompanionPrompts.joinNote mechanics.World joining
    + NightPrompts.resolverNote mechanics.World mechanics.Events
    + (if fight.IsSome then
           ""
       else
           Prompts.replyNote won (repliers |> List.map (fun person -> person, AskPerson.aim mechanics.World person.Id))
           + ArcPrompts.lastPageNote before pages)

/// What a round's request says of the foe who speaks (#399), and of the gold that robbers ask for (#531).
let private speaksNote (before: World) (mechanics: Mechanics.Outcome) (play: RoundPlay) =
    let asks foe =
        mechanics.Events
        |> List.tryPick (function
            | RansomAsked(by, gold) when by = foe -> Some gold
            | _ -> None)

    RansomPrompts.resolverNote before mechanics.World mechanics.Events
    + match play.Speaks with
      | Some(foe, aim) ->
          let quits = Aims.quits play.Fight mechanics.Events foe
          AimPrompts.lineNote before mechanics.World.Characters[foe] aim quits (asks foe)
      | None -> ""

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
                    Held = JobVisit.held before pages
                    Jobs = JobPayment.terms pages
                    Recent = TakenBack.recent pages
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

/// On a round page, drop the answer's harm, XP and Prone (the dice and code own them), and its orders for the gold that
/// robbers ask for (#531): the answer and the dropped ops.
let private dropFight
    (fight: Combat option)
    (before: World)
    (actions: PlannedAction list)
    (mechanics: Mechanics.Outcome)
    (resolution: Resolution)
    =
    match fight with
    | None -> resolution, []
    | Some fight ->
        let unharmed, harm, xp = Combat.dropResolverOps fight resolution.Ops
        let kept, prone = Combat.dropResolverProne fight mechanics.Rolls mechanics.Events unharmed

        let kept, paid =
            let mayStop = Combat.stopCauses mechanics.World actions mechanics.Rolls
            Ransom.dropGold before mechanics.World mechanics.Events mayStop kept

        { resolution with Ops = kept },
        under Nets.harmDropped harm
        @ under Nets.xpDropped xp
        @ under Nets.proneDropped prone
        @ under Nets.ransomDropped paid

/// The answer without what code decides: a fight's harm (`dropFight`), or, outside a fight, the lore that gives away a
/// truth no page has told (#507). No told check runs behind a round's page, so its lore stands. Public
/// for its test.
let dropOwn
    (fight: Combat option)
    (before: World)
    (actions: PlannedAction list)
    (mechanics: Mechanics.Outcome)
    (resolution: Resolution)
    =
    if fight.IsSome then
        dropFight fight before actions mechanics resolution
    else
        let ops, untold = Truths.withoutLore mechanics.World (Notebook.waiting mechanics.World) resolution.Ops

        { resolution with Ops = ops }, under "loredropped" untold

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
    (turnGaps: RoundTurns.Gaps)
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
      KeptSettleCalls = keptCalls
      InTheWay = None
      Stopped = []
      Doubts = [] }

/// Whether each promise of coin is a price (#287), `Settle.settle`, then the stat block of each new creature by its look
/// (#406) and who was handed each new thing (#449, `dealing`). The first answer and the repair's alike. `known`: the
/// creatures already asked about on this page.
let private settleAll
    (engine: Engine)
    (tier: XpAward)
    (world: World)
    pages
    dealing
    press
    actions
    input
    known
    undropped
    ct
    =
    task {
        let! owed, whoCalls = PricedPromiseStep.judgePromises engine world input undropped ct

        let! settled, dropped, moveCheck, calls =
            settle engine world (Trade.settledSince pages) press actions input owed ct
        // After the move question, which would ask about a place the party is kept out of (#334).
        let ops, stayed = JobVisit.stay world pages input settled.Ops
        let settled = { settled with Ops = ops }
        let calls = calls @ markers "jobstayed" stayed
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

/// An answer once its jobs are judged: what it may end, and what code pays for that (`JobPaid`).
type private JudgedJobs =
    {
        Context: Decide.Context
        Answer: Resolution
        /// The jobs it ends that are not done.
        Doubts: JobStory.Told list
        /// It takes the party to a job's place that the player's words only speak of.
        IsClaim: bool
        /// Its words may name another sum than code pays.
        IsSumChanged: bool
        Calls: Llm.CallRecord list
    }

/// What the last page told: who is in the scene.
let private lastBeat (pages: Page list) =
    pages
    |> List.tryLast
    |> Option.map (fun page -> $"{page.Input} {page.Beat} {page.Narration}")
    |> Option.defaultValue ""

/// `now`: the world as the answer finds it. The jobs that the answer ends though they are not done are refused it (`JobDone`), and code pays those that end. A round
/// page has no such rules, so there the ending goes from the answer.
let private judgedJobs
    engine
    (before: World)
    (now: World)
    (pages: Page list)
    input
    (refusing: JobWords.Refusing list)
    (isPressed: bool)
    (context: Decide.Context)
    (rolls: RollResult list)
    (raw: Resolution)
    ct
    =
    task {
        let! claimed, goingCalls =
            if context.Denials.IsSome then
                JobWords.onlyTold engine now pages isPressed input raw.Ops ct
            else
                Threading.Tasks.Task.FromResult(None, [])

        let raw =
            { raw with
                Ops = JobWords.ended now refusing raw.Ops }

        let held = context.Denials |> Option.map _.Held |> Option.defaultValue []
        let heldQuests = held |> List.map _.Quest |> Set.ofList

        let isAllowed op =
            let _, _, rejected = Decide.applyOps context now [ op ]
            rejected.IsEmpty

        let ops, proven =
            if context.Denials.IsSome then
                raw.Ops
                |> JobEnd.itself now heldQuests isAllowed
                |> JobEnd.recorded now heldQuests isAllowed rolls $"{raw.Beat} {raw.Summary}"
                |> JobEnd.finish now heldQuests (lastBeat pages) input raw.Beat
            else
                raw.Ops, Set.empty

        let raw =
            { raw with
                Ops = JobEnd.inFront now heldQuests proven ops }

        let! unshown, calls = JobDone.unshown engine before pages held proven input raw ct

        let ops =
            if context.Denials.IsSome then
                raw.Ops
            else
                raw.Ops |> List.filter (Completion.completes >> Option.exists (fst >> unshown.ContainsKey) >> not)

        let refused = Set.ofSeq unshown.Keys + heldQuests

        let paid =
            JobPaid.settle now (JobPayment.terms pages) refused input (JobCoin.isWonByHand now.Party rolls) ops

        return
            { Context =
                { context with
                    Denials =
                        context.Denials
                        |> Option.map (fun denials ->
                            { denials with
                                Unshown = unshown
                                Claimed = claimed }) }
              Answer =
                { raw with
                    Ops = paid.Ops
                    Beat = (if paid.IsChanged then $"{raw.Beat} {HandIn.told}" else raw.Beat)
                    Summary = (if paid.IsChanged then $"{raw.Summary} {HandIn.told}" else raw.Summary) }
              Doubts = unshown.Values |> Seq.toList
              IsClaim = claimed.IsSome
              IsSumChanged = paid.IsChanged && raw.Reply |> Option.exists (_.Says >> Replies.namesSum)
              Calls = goingCalls @ calls }
    }

/// The attempt, with a reply that names another sum than code paid left out.
let private withSum (judged: JudgedJobs) (attempt: Attempt) =
    { attempt with
        SumChanged = attempt.SumChanged || judged.IsSumChanged }

/// The repair pass: a second Resolver call on the rejected ops, kept only if it is no worse than the first answer.
/// `isStopped`: the first answer told a job's goal as met, and somebody stops it or nothing shows it (#334), so the repair is kept and
/// pays nothing. `stopper`: who stops the party on this page, so that it goes nowhere.
let private repairStage
    (fight: Combat option)
    (told: RoundTurns.Round option)
    (tier: XpAward)
    (engine: Engine)
    (before: World)
    (mechanics: Mechanics.Outcome)
    (repliers: Character list)
    (mustReply: bool)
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
    (press: PartyMove.Press option)
    (refusing: JobWords.Refusing list)
    (isStopped: bool)
    (stopper: string option)
    (emit: TurnEvent -> unit)
    ct
    =
    task {
        emit (Stage "repairing")
        use repairSpan = Telemetry.span "repair"

        // A repair call that throws is a repair that failed, not a lost turn (#341).
        let! unsettledRepair, _, repairCall =
            task {
                try
                    return!
                        resolve
                            engine
                            mechanics.World
                            repliers
                            mustReply
                            told
                            (Prompts.repairUser prompt first.Rejected)
                            ct
                with
                | :? OperationCanceledException when ct.IsCancellationRequested ->
                    return raise (OperationCanceledException ct)
                | error -> return Error error.Message, "", marker engine.Resolver.Name
            }

        let! second, repairSlipDropped, repairMoveCheck, repairSettleCalls, repairDrops, repairHanded =
            match unsettledRepair with
            | Ok(repair, _) ->
                let undropped, drops = dropOwn fight before actions mechanics repair

                settleAll engine tier mechanics.World pages dealing press actions input creatures undropped ct
                |> Task.map (fun (settled, dropped, moveCheck, calls, _, handed) ->
                    Ok settled, under "slipdropped" dropped, moveCheck, calls, drops, handed)
            | Error error -> Threading.Tasks.Task.FromResult(Error error, [], None, [], [], [])

        let! second =
            match second with
            | Ok repair ->
                // Its own pay goes first: code pays for what the repair truly ends.
                let repair =
                    if isStopped then
                        { repair with
                            Ops = JobVisit.withoutPay mechanics.World repair.Ops }
                    else
                        repair

                let repair =
                    stopper
                    |> Option.fold (fun repair who -> PartyMove.stoppedBy who pages mechanics.World repair) repair

                // Coin refused in the first answer does not come back with a minus.
                let repair =
                    { repair with
                        Ops = JobClosed.withoutTurnedBack (first.Rejected |> List.map _.Op) repair.Ops }

                judgedJobs
                    engine
                    before
                    mechanics.World
                    pages
                    input
                    refusing
                    press.IsSome
                    context
                    mechanics.Rolls
                    repair
                    ct
                |> Task.map Ok
            | Error error -> Threading.Tasks.Task.FromResult(Error error)

        let jobs = Result.toOption second

        let repairSettleCalls = repairSettleCalls @ (jobs |> Option.map _.Calls |> Option.defaultValue [])

        // A repair that fails keeps the first.
        let kept =
            match second with
            | Ok judged ->
                let tryOut =
                    applied (attempt judged.Context before mechanics pages actions input) repairHanded >> withSum judged

                let repair = tryOut judged.Answer
                if isStopped then repair else better first repair
            | Error _ -> first

        let keptRepair = obj.ReferenceEquals(kept, first) |> not
        repairSpan.Tag("rpggen.repair.kept", keptRepair)
        repairSpan.Tag("rpggen.rejected", Json.serialize kept.Rejected)
        let drops = if keptRepair then repairDrops else firstDrops
        let moveMade = moved (if keptRepair then repairMoveCheck else moveCheck)

        let doubts = jobs |> Option.map _.Doubts |> Option.defaultValue []
        return kept, repairCall, repairSlipDropped, repairSettleCalls, repairMoveCheck, moveMade, drops, doubts
    }

/// The event that waits here (#469), when this page may tell it: found due after the last page, nothing bigger going on
/// (`Arrival.waits`), and the players' words leave it room. With the note for the Resolver and the path's name. `ask`:
/// the odds of one closed question, in each order.
let arriving
    (ask: (string list -> string) -> Threading.Tasks.Task<Map<string, float> option list>)
    (before: World)
    (mechanics: Mechanics.Outcome)
    (pages: Page list)
    (said: string)
    (actions: PlannedAction list)
    (moment: Arrival.Moment)
    =
    task {
        let number = pages.Length

        match StoryArc.dueOn before (number - 1) with
        | Some beat when not (Arrival.waits pages mechanics.World mechanics.Events actions number moment) ->
            let place = before.Locations[before.PartyLocation].Name
            let! odds = ask (ArrivalPrompts.awayQuestion place said)

            // Doubt waits.
            if Odds.allAtLeast 0.8 [ "YES"; "NO" ] "NO" odds then
                return Some(beat, ArrivalPrompts.resolverNote place beat.What, "eventdue")
            else
                return None
        | _ -> return None
    }

/// The event that waits where a press takes the party (#288, docs/design/act-holds.md), told on the page that arrives.
/// A fight, a danger, a hero down, somebody in the way or a person the event needs elsewhere holds it.
let coming (world: World) (pages: Page list) (press: PartyMove.Press) (inTheWay: bool) =
    match press with
    | PartyMove.Kept _ -> None
    | PartyMove.Goes toward when inTheWay || Arrival.busy pages world -> None
    | PartyMove.Goes toward ->
        let there = Evolve.fold world [ PartyMoved(toward, world.Party) ]

        StoryArc.atParty there
        |> List.filter (StoryArc.awaited there pages >> List.isEmpty)
        |> List.sortBy _.Turn
        |> List.tryHead
        |> Option.map (fun beat ->
            let others =
                there.Characters.Values
                |> Seq.filter (fun character ->
                    character.Location = toward
                    && character.Life <> Dead
                    && not (List.contains character.Id there.Party))
                |> Seq.map _.Name
                |> List.ofSeq

            beat, ArrivalPrompts.comingNote (World.placeName there toward) beat.What others, "eventpress")

/// Resolve the rolled actions: one Resolver call, then one repair pass if the rules rejected any ops. `round`: the
/// round a round page plays (#99), which tells the turns (#210: one line each, joined into the beat), adds the combat
/// note and drops the answer's harm and XP (Combat.dropResolverOps) and Prone (Combat.dropResolverProne, #117)
/// before the side questions; None on every other page, where nothing differs. `answer`: what the person asked said
/// (#263), a fact for the request's end and for the rules. `gift`: whose gift the player's words told (#261), for the rules. `joining`: what came of an ask to join the party (#224), the
/// same way. `truth`: the earned truth the words ask for (#507), and who tells it. `closed`: who will not tell what the
/// words go for until tomorrow (#444). `dealing`: the party wants something of a person here (#449), who may hand them a
/// thing. `telling`: the job that somebody here tells the party of (#334); at a job's place whoever stands in the way goes
/// first. `press`: what the map's button for a place near by comes to (#435).
let resolveWith
    (round: RoundPlay option)
    (answer: Asked.Answer option)
    (gift: CharacterId option)
    (joining: Recruit.Answer option)
    (truth: Truths.Asked option)
    (closed: Character option)
    (dealing: bool)
    (telling: JobOffer.Offer option)
    (press: PartyMove.Press option)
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
                RoundTurns.ofRound before mechanics.World (Mechanics.hideFallen before actions [] |> fst) play.Outcome
                |> RoundTurns.withLines play.Lines)

        // Whom the players can see, and who can talk (#379); a round page has no reply.
        let players = PlayersView.world pages mechanics.World

        let company = if round.IsSome then [] else Asked.company players |> Recruit.mayReply joining

        // The words without the acts of those who cannot act (#385): what the question and the Resolver read.
        let said = if round.IsSome then input else Commands.turnSaid before mechanics actions input

        // At a job's place whoever is against the goal answers first, and once more when the party does well (#334).
        let held =
            if round.IsSome then [] else JobVisit.held mechanics.World pages |> JobVisit.inFront mechanics.World

        // A yes that would meet the goal waits: whoever is against it says what they want instead.
        let isWaiting = answer |> Option.exists (JobVisit.isHeldYes held)
        let answer = if isWaiting then None else answer
        let person who = company |> List.tryFind (fun person -> person.Id = who)

        let standing =
            if round.IsSome then
                None
            else
                JobVisit.speaker mechanics.World pages mechanics.Rolls
                |> Option.orElse (
                    held
                    |> List.tryHead
                    |> Option.filter (fun _ -> isWaiting)
                    |> Option.map (fun held ->
                        { Job = held.Job
                          Person = held.By
                          IsLast = true })
                )
                |> Option.filter (_.Person >> person >> Option.isSome)

        let speaker = standing |> Option.bind (_.Person >> person)

        let telling = if speaker.IsSome then None else telling

        // Whoever stops the party keeps it here, wherever the map's button points (#435).
        let isLast = standing |> Option.exists _.IsLast
        let press = if isLast then None else press

        // On a round page, the foe who says a line (#399).
        let foe = round |> Option.bind _.Speaks |> Option.map (fun (foe, _) -> mechanics.World.Characters[foe])

        let standsNote =
            match standing with
            | Some { IsLast = true } -> NotebookPrompts.standsLastNote
            | _ -> NotebookPrompts.standsNote

        // Those who can still tell it after the dice (#507). Whoever stands in the way steps in, whoever was asked: then
        // nobody else tells anything.
        let truth =
            truth
            |> Option.bind (Truths.whoStillTells (speaker |> Option.map List.singleton |> Option.defaultValue company))

        // Nobody answers in place of the one who was asked (#491): code says who may, where it can.
        let! repliers, _, spokenCalls =
            if round.IsSome then
                Threading.Tasks.Task.FromResult(Option.toList foe, [], [])
            else

                let ask perhaps people =
                    SideQuestions.spokenTo perhaps (askOdds engine "spokencheck") mechanics.World pages said people ct

                let addressed =
                    match speaker, truth, telling with
                    | Some person, _, _ -> Addressed.Only [ person ]
                    | None, Some asked, _ -> Addressed.Only asked.People
                    // Seen before or not: the page brings them forward.
                    | None, None, Some offer -> Addressed.Only [ offer.Asker ]
                    | None, None, None -> Addressed.onPage players company answer joining said

                match addressed with
                | Addressed.Only people ->
                    // Counted, so that play shows how often code leaves nobody to answer.
                    let silenced = people.IsEmpty && not company.IsEmpty

                    Threading.Tasks.Task.FromResult(
                        (people,
                         [],
                         [ if silenced then
                               marker "answernobody" ])
                    )
                | Addressed.Perhaps people -> ask true people
                | Addressed.AnyoneHere -> ask false company

        // The party gives or shows what a job asked for, so the job is done as soon as its asker is there (#334).
        let handing =
            if round.IsSome || speaker.IsSome || telling.IsSome then
                []
            else
                JobEnd.handing mechanics.World (lastBeat pages) said

        // Whoever asked for a job hears that the party will not do it (#334): code ends it.
        let! refusing, refusalCalls =
            if round.IsSome || speaker.IsSome || telling.IsSome || not handing.IsEmpty then
                Threading.Tasks.Task.FromResult([], [])
            else
                JobWords.refusing engine mechanics.World (lastBeat pages) said ct

        // A job that is over is paid once: whoever asked for it says no to more (`JobClosed`).
        let jobsOver = JobClosed.settledWith mechanics.World company

        let answer =
            match answer with
            | Some({ Ask = { Person = who
                             Favour = Asked.Favour.Reward }
                     Yes = true } as answer) when
                jobsOver |> List.exists (fun job -> job.Asker = who && not job.Pay.IsFree)
                || refusing |> List.exists (fun job -> job.Asker.Id = who)
                ->
                Some { answer with Yes = false }
            | _ -> answer

        // Whom the dice won over tells what they hide (#444).
        let won = if fight.IsSome then [] else Truths.wonOver before pages repliers actions mechanics.Rolls

        // Whoever answers for today's refusal is one who may answer.
        let closedNote (mayAnswer: Character list) =
            closed
            |> Option.filter (fun person -> mayAnswer |> List.exists (fun other -> other.Id = person.Id))
            |> NotebookPrompts.closedNote

        let! event =
            // A pressed button (#435) takes the party away: nothing is told at the place left, only at the one come to.
            match press with
            | _ when round.IsSome -> Threading.Tasks.Task.FromResult None
            | Some press -> Threading.Tasks.Task.FromResult(coming mechanics.World pages press standing.IsSome)
            | None ->
                let moment: Arrival.Moment =
                    { Answered = answer.IsSome || telling.IsSome || not handing.IsEmpty || not refusing.IsEmpty
                      Joining = joining.IsSome
                      InTheWay = standing.IsSome
                      SpokenTo = repliers |> List.map _.Id
                      Offered = SideQuests.offered before pages.Length
                      Asked = truth.IsSome || not won.IsEmpty }

                let ask question = yesNoOdds engine "awaycheck" ArrivalPrompts.rule question ct

                arriving ask before mechanics pages said actions moment

        let asBefore =
            match event with
            | Some(beat, _, _) ->
                // One thing for this page: what the party has earned waits for another.
                let given = Evolve.fold before [ BeatGiven(beat.Key, pages.Length) ]

                { given with
                    Notebook.Secrets =
                        given.Notebook.Secrets
                        |> List.filter (fun secret -> not (Notebook.earned secret) || secret.ToldOn.IsSome) }
            | None -> before

        let eventNote = event |> Option.map (fun (_, note, _) -> note) |> Option.defaultValue ""

        // A pressed page's note follows the one that says where they go; the others come first, as they always have.
        let beforeGoing, afterGoing = if press.IsSome then "", eventNote else eventNote, ""

        let askedForNote (truth: Truths.Asked option) =
            truth
            |> Option.map (fun asked ->
                { asked with
                    Truth = StoryArc.withPlace before asked.Truth })
            |> NotebookPrompts.askedForNote

        let requestWith =
            requestFor fight told engine asBefore mechanics pages said actions answer joining repliers

        let request = requestWith won

        let prompt =
            request
            + beforeGoing
            + (speaker |> Option.map standsNote |> Option.defaultValue "")
            + askedForNote truth
            + (round |> Option.map (speaksNote before mechanics) |> Option.defaultValue "")
            + closedNote repliers
            + Prompts.goingNote mechanics.World press
            + afterGoing
            + (telling |> Option.map WorkPrompts.tellingNote |> Option.defaultValue "")
            + (handing |> List.map WorkPrompts.handingNote |> String.concat "")
            + (refusing |> List.map (fun job -> WorkPrompts.refusingNote job.Asker job.Goal) |> String.concat "")
            + (jobsOver
               |> List.choose (fun job ->
                   person job.Asker |> Option.map (fun asker -> WorkPrompts.closedNote asker job))
               |> String.concat "")

        let mustReply = speaker.IsSome || telling.IsSome

        let context = contextFor tier rng before mechanics pages input actions round answer gift joining

        let! (unsettled, turnGaps), _, resolveCall =
            resolve engine mechanics.World repliers mustReply told prompt ct |> Task.map withExtras

        span.Tag("rpggen.turngaps", $"{turnGaps.Missing} {turnGaps.Dropped} {turnGaps.Doubled}")
        let undropped, firstDrops = dropOwn fight before actions mechanics unsettled

        let dealing = dealing && round.IsNone

        let! firstRaw, slipDropped, moveCheck, settleCalls, creatures, handed =
            settleAll engine tier mechanics.World pages dealing press actions input Map.empty undropped ct

        let! judged =
            judgedJobs
                engine
                before
                mechanics.World
                pages
                input
                refusing
                press.IsSome
                context
                mechanics.Rolls
                firstRaw
                ct

        let firstRaw = judged.Answer

        // The page took a lie about a job for true, so its repair is kept whatever else it holds.
        let isBelieved = not judged.Doubts.IsEmpty || judged.IsClaim

        let stoppedBy op = JobVisit.stopping (Denials.holderOf mechanics.World Set.empty) mechanics.World held op

        // If the repair fails, the first answer stands, and it pays nothing either.
        let firstRaw =
            if not isBelieved && firstRaw.Ops |> List.forall (stoppedBy >> List.isEmpty) then
                firstRaw
            else
                { firstRaw with
                    Ops = JobVisit.withoutPay mechanics.World firstRaw.Ops }

        // Whoever stops the party does it here: nobody is on the way home while they stand in front of them.
        let stopper =
            standing
            |> Option.filter _.IsLast
            |> Option.map _.Person
            |> Option.orElse (firstRaw.Ops |> List.collect stoppedBy |> List.tryHead |> Option.map _.By)
            |> Option.map (Slice.name mechanics.World)

        let firstRaw =
            stopper
            |> Option.fold (fun answer who -> PartyMove.stoppedBy who pages mechanics.World answer) firstRaw

        let settleCalls = spokenCalls @ refusalCalls @ settleCalls @ judged.Calls
        let slipDropped = under "slipdropped" slipDropped
        // A dropped op does not call for a repair.
        let first =
            applied (attempt judged.Context before mechanics pages actions input) handed firstRaw
            |> withSum judged

        tagFirst span first slipDropped

        // A try for a job's goal in front of whoever is against it: they stop it, so the repair is theirs to answer.
        let stopped = first.Rejected |> List.collect (_.Op >> stoppedBy) |> List.distinct

        let stoodAtFirst = speaker.IsSome
        let speaker = speaker |> Option.orElse (stopped |> List.tryHead |> Option.bind (_.By >> person))

        let resolved kept repairCall slips calls checks drops gaps keptCalls =
            let written =
                { resolvedFrom firstRaw first resolveCall kept repairCall slips calls checks drops gaps keptCalls with
                    Doubts = judged.Doubts }

            // Given once: it has happened (#469), unless the page's beat left it out, or a press did not bring the party
            // there after all, or brought them into a fight. With which path gave it (#288).
            let given =
                match event, before.Arc with
                | Some(beat, _, path), Some arc when
                    StoryArc.takenUp arc beat (List.last pages).Narration written.Resolution.Beat
                    && (path <> "eventpress"
                        || (StoryArc.placeOf arc beat = Some written.World.PartyLocation && written.World.Combat.IsNone))
                    ->
                    Some(StoryArc.givenTo arc pages.Length beat, path)
                | _ -> None

            { written with
                Events = written.Events @ (given |> Option.map fst |> Option.defaultValue [])
                SettleCalls =
                    written.SettleCalls
                    // "eventoffered": the Resolver had the note, whether or not its page took the event up.
                    @ (if event.IsSome then markers "eventoffered" 1 else [])
                    @ (given |> Option.map (fun (_, path) -> markers path 1) |> Option.defaultValue [])
                InTheWay = speaker |> Option.map _.Id |> Option.orElse (stopped |> List.tryHead |> Option.map _.By)
                // Their first page is not the stop, and a repair that failed has told of none.
                Stopped =
                    match standing with
                    | Some standing -> if standing.IsLast then [ standing.Job ] else []
                    | None when obj.ReferenceEquals(kept, first) -> []
                    | None -> stopped |> List.map _.Job }

        // Who steps in only now answers alone, so nobody else is told to tell the truth (#523): it goes on waiting. Nor is
        // the party told to go where the map's button points (#435): they are stopped.
        let repairPrompt =
            match speaker with
            | Some person when not stoodAtFirst ->
                requestWith (won |> List.filter (fun other -> other.Id = person.Id))
                + eventNote
                + askedForNote (truth |> Option.bind (Truths.whoStillTells [ person ]))
                + closedNote [ person ]
                + standsNote person
            | _ -> prompt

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
            let! (kept, repairCall, repairSlipDropped, repairSettleCalls, repairMoveCheck, moveMade, drops, doubts) =
                repairStage
                    fight
                    told
                    tier
                    engine
                    before
                    mechanics
                    (speaker |> Option.map List.singleton |> Option.defaultValue repliers)
                    (speaker.IsSome || telling.IsSome)
                    pages
                    actions
                    input
                    context
                    repairPrompt
                    first
                    firstDrops
                    moveCheck
                    creatures
                    dealing
                    (if stopper.IsSome then None else press)
                    refusing
                    (isBelieved || not stopped.IsEmpty)
                    stopper
                    emit
                    ct

            let page =
                resolved
                    kept
                    (Some repairCall)
                    (slipDropped @ repairSlipDropped)
                    (settleCalls @ repairSettleCalls)
                    (Option.toList moveCheck @ Option.toList repairMoveCheck, moveMade)
                    drops
                    turnGaps
                    (if obj.ReferenceEquals(kept, first) then settleCalls else repairSettleCalls)

            return
                { page with
                    Doubts = page.Doubts @ doubts |> List.distinctBy _.Job }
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
            + ArcPrompts.truthNote before

        let! (raw, turnGaps), _, resolveCall =
            resolve engine mechanics.World [] false None prompt ct |> Task.map withExtras

        let first =
            { Resolution = { raw with Ops = [] }
              World = mechanics.World
              Events = []
              Rejected = []
              BlowRefused = false
              Dropped = under "ruledropped" raw.Ops
              SumChanged = false
              Untold = [] }

        tagFirst span first []
        return resolvedFrom raw first resolveCall first None [] [] ([], false) [] turnGaps []
    }

/// Resolve the rolled actions of a page outside a fight. Public so the Resolver's labelled set can call it on frozen
/// worlds with forced dice.
let resolveStep engine before mechanics pages input actions rng emit ct =
    resolveWith
        None
        None
        None
        None
        None
        None
        false
        None
        None
        Encounter.defaultTier
        engine
        before
        mechanics
        pages
        input
        actions
        rng
        emit
        ct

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
          // Which path gave this page its event (#288); only the one that did.
          for path in [ "eventoffered"; "eventdue"; "eventpress" ] do
              if resolved.SettleCalls |> List.exists (fun call -> call.Agent = path) then
                  path, 1.0
          yield! Nets.read counted ]
