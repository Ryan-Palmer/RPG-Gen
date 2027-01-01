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
        /// One of them is a blow outside a fight (`Decide.isBlowOutsideFight`, #578), a reward paid again (#430) or a potion nobody asked for (#585).
        MustGo: bool
        /// The purse is too short for what the answer buys, so no deal is made (`TypedDeal.settle`).
        IsTooDear: bool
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
/// `traded`: the hero's thing that goes towards what is bought (`judgeTrade`, #586). `parts`: the piles of which only a part goes
/// (`ManyStep`, #582).
let private attemptWith
    (traded: ItemId option)
    (parts: OneOfMany.Part list)
    (context: Decide.Context)
    (before: World)
    (mechanics: Mechanics.Outcome)
    (pages: Page list)
    (actions: PlannedAction list)
    (input: string)
    (raw: Resolution)
    =
    let world, rested = mechanics.World, mechanics.Rested

    // First aid gives no hit points (#582), and the page says so: the answer may have them wake.
    let cared, careless, patients =
        Rulings.dropStable world mechanics.Events mechanics.Played mechanics.Rolls input raw.Ops

    let raw =
        patients
        |> List.fold
            (fun raw who -> Settle.telling $"{world.Characters[who].Name} is out of danger, but still unconscious." raw)
            { raw with Ops = cared }

    let intents = mechanics.Played |> List.map (fst >> _.Intent)
    let plan = raw.Beat :: Replies.named world raw @ intents
    let kept, packs = Packs.keepPacks world mechanics.Events input raw.Ops
    let told, taken = LetGo.dropUntold world input plan kept
    let told, handedOver = BetweenHeroes.dropUntold world input plan told

    let told, doneAlready, held =
        // A party that gives up may lose its arms.
        let isGivenUp = mechanics.Events |> List.contains (FightEnded FightEnd.Surrendered)

        if context.RoundPage && not isGivenUp then
            let told, kept = LetGo.dropWeapons world actions [ raw.Beat ] told
            // What code has moved itself (#535).
            let told, again, moved = Throws.dropMoved world told
            let told, made = Arms.dropMade world told
            let told, kept' = Arms.keepFoes world mechanics.Rolls told
            told, again @ made, kept @ moved @ kept'
        else
            told, [], []

    let told, looks = Looks.dropRewritten world mechanics.Events told
    let untold = packs @ taken @ handedOver @ held @ looks
    let unstarted, startsDropped = SideQuests.dropStarts world told
    let signs, unsigned = unstarted |> List.partition (WayClue.isSignMade mechanics.Events)
    let afterFall, fallDropped = Mechanics.fallDamage unsigned
    let shaped, shapeDropped, companionHeld = Mechanics.shapeMoves world afterFall
    let won = Rulings.haggled world mechanics.Played
    // A purchase, with what is traded in, is settled whole (#586); else a sale is brought down to its price.
    let settled ops = TypedDeal.settle world (Rulings.lastTold pages) won traded input ops
    let deal = settled shaped

    // What is no such deal still has its prices put right, but not when a hero's thing may be part of the price.
    let priced, priceFixed =
        if deal.IsSome || TypedDeal.mayBePrice world shaped then
            shaped, []
        else
            Rulings.fixPrices world (Rulings.lastTold pages) mechanics.Played input shaped

    // A "Steel Dagger" is the shop's dagger only at the dagger's price (docs/design/same-thing.md): read again once the price is right.
    let deal =
        deal
        |> Option.orElseWith (fun () -> if priceFixed.IsEmpty then None else settled priced)
        |> Option.filter (fun found -> deal.IsSome || world.Shops.ContainsKey found.Seller)

    let sale = if deal.IsSome then None else Sales.capped (OneOfMany.pricedIn parts world) won input priced

    let sold =
        deal |> Option.map _.Ops |> Option.orElse (sale |> Option.map _.Ops) |> Option.defaultValue priced

    let resold =
        deal
        |> Option.map _.Changed
        |> Option.orElse (sale |> Option.map _.Changed)
        |> Option.defaultValue []

    let dealTold =
        deal |> Option.map _.Told |> Option.orElse (sale |> Option.map _.Told) |> Option.defaultValue ""

    let sourced, conditionsDropped = Rulings.dropHeroConditions world sold
    let sourced, uncastDropped = Rulings.dropUncast mechanics.Events actions sourced
    let unapplied, appliedDropped = Rulings.dropApplied world mechanics.Events mechanics.Played sourced
    let earned, xpDropped = Rulings.dropXp before world mechanics.Rolls unapplied

    // Not the walk that the page began with, which the Resolver leaves out itself: `before` is after it.
    let passed = World.minutes world.Clock - World.minutes before.Clock

    let rest =
        actions
        |> List.choose (fun action ->
            match action.Kind with
            | TakeRest kind -> Some kind
            | _ -> None)
        |> List.sortBy _.IsShortRest
        |> List.tryHead

    let timeFor ops = TimeTold.pageTime world input rested rest ops (Clock.beside passed raw.Time)

    let judgedWith ops time =
        let timed = Evolve.fold world time
        time, timed, Rulings.applyPaying context before timed mechanics.Rolls ops

    // One act of care heals once (#606), but a TendWound that Core refuses heals nobody: then the Heal beside it stays.
    let ops, careDropped =
        match Rulings.dropTended world Set.empty earned with
        | _, [] -> earned, []
        | once, _ ->
            let _, _, judged = judgedWith once (timeFor once)

            let refused =
                judged.Rejected
                |> List.choose (fun rejection ->
                    match rejection.Op with
                    | TendWound(_, patient, _, _) -> Some patient
                    | _ -> None)
                |> Set.ofList

            Rulings.dropTended world refused earned

    let judgedAt = judgedWith ops

    // A move that Core refuses takes no march (#587).
    let time, timed, judged =
        let time, timed, judged = judgedAt (timeFor ops)

        let goes op = (Decide.goesTo world op).IsSome

        if judged.Rejected |> List.exists (_.Op >> goes) then
            judgedAt (ops |> List.filter (goes >> not) |> timeFor)
        else
            time, timed, judged

    let paid =
        let refused = (judged.Rejected @ List.map snd judged.Idle) |> List.map _.Op

        let events =
            judged.Events
            // A thing a new person carries that the answer also makes by itself is one thing (#545).
            |> OneThing.settle timed raw.Beat ops refused
            |> fun events ->
                if deal.IsSome then
                    events
                else
                    events
                    |> OneOfMany.divide timed parts
                    |> OneOfMany.join timed
                    |> if context.RoundPage || traded.IsSome || sale.IsSome then
                           id
                       else
                           FoundCoin.settle timed input refused
                           >> CoinOnce.strayReward timed
                           >> CoinOnce.toNobody timed
                           >> ShareCoin.settle timed pages mechanics.Rolls input
                           >> ShareCoin.handBack timed input
            // Also beside a thing that changes hands: a bet is no sale.
            |> if context.RoundPage then id else ShareCoin.stake timed mechanics.Rolls input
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
            let told text = if dealTold = "" then text else $"{text} {dealTold}".Trim()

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
    let shop =
        match deal, sale with
        | Some deal, _ -> TypedDeal.after paid.World paid.Events deal
        | None, Some sale -> Sales.shopAfter won paid.World paid.Events sale
        | None, None -> []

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
        // One drunk at a trader's counter is none of the heroes' own.
        |> List.filter (fun _ -> not (Potions.isFromShelf world (List.map snd tried)))
        |> Potions.poured world paid.World paid.Events

    // A lock picked, and what came out of a locked thing after a won roll against it, left it open (#584).
    let unlocked = Obstacles.opened before mechanics.Played paid.Events paid.World

    // Whom an event of the night brought goes on to the bed with the party.
    let followed = Night.follow world mechanics.Events paid.World

    let healed = Road.sleepBeside before mechanics.Events paid.Events paid.World

    let copies, idle =
        paid.Idle |> List.map snd |> List.partition (fun refused -> refused.Errors = [ FoundTwice.reason ])

    let twice, idle = idle |> List.map _.Op |> List.partition Decide.sameMoney

    let isPaidAgain =
        context.Denials
        |> Option.bind _.Finished
        |> Option.exists (fun why ->
            paid.Rejected
            |> List.exists (fun refused ->
                match refused.Op with
                | ChangeGold(who, gold) when gold > 0 && List.contains who world.Party -> true
                | _ -> List.contains why refused.Errors))

    // What else the answer does is told by its own words.
    let isOnlyWords =
        let refused = paid.Rejected |> List.map _.Op

        requested
        |> List.forall (function
            | TransferItem(item, _) ->
                let holder (world: World) = world.Items.TryFind item |> Option.map _.Holder
                holder world = holder paid.World
            | op -> List.contains op refused || PaidAgain.isOnlyWords op)

    let isUnwanted =
        context.Denials
        |> Option.bind _.Unwanted
        |> Option.exists (fun why -> paid.Rejected |> List.exists (_.Errors >> List.contains why))

    let resolution =
        { raw with
            Beat = beat
            Summary = summary
            Ops = requested |> List.filter (fun op -> not (List.contains op lateDropped)) }

    { Resolution =
        // For the page whose repair fails, or pays again too: its words tell of nothing but that payment.
        if isPaidAgain && not isOnlyWords then
            telling "But nobody hands over any coin: the reward was paid before." resolution
        elif isPaidAgain then
            { resolution with
                Beat = PaidAgain.told
                Summary = PaidAgain.told
                Reply = None }
        elif isUnwanted && isOnlyWords then
            { resolution with
                Beat = PotionKept.told
                Summary = PotionKept.told
                Reply = None }
        elif isUnwanted then
            telling "But no potion is used: it stays closed where it was, and it heals nobody." resolution
        elif paid.Rejected |> List.exists (_.Errors >> Gifts.isTooDear) then
            telling
                "But the gold is not enough: that deal is not made, and what it was for is not handed over."
                resolution
        else
            resolution
      World = Evolve.fold paid.World (poured @ shop @ unlocked @ followed @ healed)
      Events = time @ paid.Events @ poured @ paid.OvercomeXp @ shop @ unlocked @ followed @ healed
      Rejected = paid.Rejected
      MustGo =
        isPaidAgain
        || isUnwanted
        || paid.Rejected
           |> List.exists (function
               // Whoever struck may have come or left in this same answer.
               | { Op = Damage(who, reason, _, _) } ->
                   [ world; paid.World ]
                   |> List.exists (fun world -> Decide.isBlowOutsideFight context world who reason)
               | _ -> false)
      IsTooDear = deal |> Option.exists _.IsRefused
      Dropped =
        under "falldropped" (fallDropped |> List.map _.Op)
        @ under "shapedropped" (signs @ (shapeDropped |> List.map _.Op))
        @ under "companionheld" companionHeld
        @ under
            "ruledropped"
            (startsDropped
             @ doneAlready
             @ (careless @ conditionsDropped @ uncastDropped @ appliedDropped @ careDropped @ xpDropped
                |> List.map _.Op))
        @ under "pricefixed" (priceFixed @ resold)
        @ under "idledropped" idle
        @ under "moneydropped" twice
        @ under "copydropped" (copies |> List.map _.Op)
        @ under "madetaken" (paid.Taken |> List.map (fun (index, _) -> ops[index]))
        @ under "untolddropped" (untold |> List.map _.Op)
      Untold = untold
      SumChanged =
        paid.Lowered.IsSome
        || deal |> Option.exists _.IsRefused
        || (deal.IsNone && resold |> List.exists _.IsTransferItem)
        || (not (priceFixed.IsEmpty && resold.IsEmpty)
            && raw.Reply |> Option.exists (_.Says >> Replies.namesSum)) }

let attempt context before mechanics pages actions input raw =
    attemptWith None [] context before mechanics pages actions input raw

/// Keep the repair if the rules accepted at least as many of its ops (an empty repair must not replace a mostly
/// valid answer); on a tie in accepted ops, fewer rejections wins. A repair that no longer has a refused blow, a reward paid again (#430) or a potion nobody asked for (#585) is
/// kept whatever its length: it is asked to drop the ops that tell of the wound too, and the first answer's beat tells it (#578).
/// A deal that the purse cannot pay is not made, whichever of the two answers says so: the other one has the coin go for nothing,
/// or the goods for less.
let better (first: Attempt) (repair: Attempt) =
    // A look that code left out (`Looks`) is no fault of the answer, so it weighs as if it stood.
    let accepted (attempt: Attempt) =
        let looks = attempt.Untold |> List.filter _.Op.IsUpdateDescription
        attempt.Resolution.Ops.Length + looks.Length - attempt.Rejected.Length

    if first.MustGo && not repair.MustGo then
        repair
    elif first.IsTooDear <> repair.IsTooDear then
        if repair.IsTooDear then repair else first
    elif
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
        /// On a round page (#210), the first answer's turns with no line and lines dropped (`RoundTurns.beat`); none
        /// on other pages.
        TurnGaps: RoundTurns.Gaps
        /// The kept answer's side-question calls and markers (#259): what that pass's hostile, quest and slip checks
        /// changed is counted from these, so a first answer the repair replaced is not counted, nor counted twice.
        KeptSettleCalls: Llm.CallRecord list
        /// Who stood in the way of a job's goal on the page (#334, `JobVisit`).
        InTheWay: CharacterId option
        /// They had the page and stopped nothing: the party won its try (docs/design/won-told-lost.md).
        GaveWay: bool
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
            + OutcomePrompts.note before mechanics.World mechanics pages input
            + OutcomePrompts.notHere true mechanics.World mechanics pages input
            + WritingPrompts.note before mechanics.World mechanics pages input
            + SettledPrompts.noBlowNote before mechanics)
        |> fun note -> note + OutcomePrompts.noneLeft before actions input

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
                + ArrivalPrompts.newLandNote before pages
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
    + (if fight.IsSome then "" else Prompts.residentsNote pages.Length input mechanics.World)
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
    (difficulty: StoryDifficulty option)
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
                    SparesSlips = StoryDifficulty.sparesSlips difficulty
                    Answer = answer
                    Told = gift
                    Held = JobVisit.held before pages |> JobVisit.heldAfter mechanics.World mechanics.Rolls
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
      Budget = Decide.budgetFor (Encounter.tierFor difficulty) pages }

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

        let kept, onward = PartyMove.afterFlight before mechanics.World mechanics.Events kept

        // The answer may tell of the next place (#585).
        let resolution =
            if PartyMove.isStopped onward then
                let here = World.placeName mechanics.World mechanics.World.PartyLocation
                telling $"But they stop at {here} and go no further for now." resolution
            else
                resolution

        { resolution with Ops = kept },
        under Nets.harmDropped harm
        @ under Nets.xpDropped xp
        @ under Nets.proneDropped prone
        @ under Nets.ransomDropped paid
        @ under Nets.onwardDropped onward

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

/// One answer of the page, judged and applied: the first one, or the repair's.
type private Pass =
    {
        Attempt: Attempt
        /// What the slip check dropped, and what `dropOwn` did, each under its counter's name.
        SlipDropped: (string * Op) list
        OwnDropped: (string * Op) list
        MoveCheck: MoveCheck option
        /// Its side questions' calls and markers.
        Calls: Llm.CallRecord list
        /// The jobs it ended though they are not done.
        Doubts: JobStory.Told list
    }

/// The repair call, and its answer if it gave one.
type private Repair =
    { Call: Llm.CallRecord
      Pass: Pass option
      IsKept: bool }

/// The page's answer: the repair's if it is kept, else the first. What was asked and counted is of both.
let private resolvedFrom
    (firstOps: Op list)
    (resolveCall: Llm.CallRecord)
    (turnGaps: RoundTurns.Gaps)
    (first: Pass)
    (repair: Repair option)
    =
    let passes = first :: (repair |> Option.bind _.Pass |> Option.toList)

    let kept = repair |> Option.filter _.IsKept |> Option.bind _.Pass |> Option.defaultValue first

    let attempt = kept.Attempt

    // Left out before the rules saw them, and kept in the log with their reason.
    let leftOut =
        attempt.Untold
        @ ([ "countdropped", CountAsGold.reason
             "coinpaidbefore", CoinSaid.paidBefore
             "coinunasked", CoinSaid.notAgreed ]
           |> List.collect (fun (name, reason) ->
               Nets.droppedAs name kept.OwnDropped |> List.map (fun op -> { Op = op; Errors = [ reason ] })))

    { Resolution =
        { attempt.Resolution with
            Ops = attempt.Resolution.Ops @ (leftOut |> List.map _.Op) }
      World = attempt.World
      Events = attempt.Events
      Rejected = attempt.Rejected @ leftOut
      Dropped = attempt.Dropped @ (passes |> List.collect _.SlipDropped) @ kept.OwnDropped
      SumChanged = attempt.SumChanged
      Repaired = repair.IsSome
      FirstOps = firstOps
      First = first.Attempt
      ResolveCall = resolveCall
      RepairCall = repair |> Option.map _.Call
      RepairSeconds = repair |> Option.map (fun repair -> max repair.Call.Seconds 0.001) |> Option.defaultValue 0.0
      SettleCalls = passes |> List.collect _.Calls
      MoveChecks = passes |> List.choose _.MoveCheck
      MoveMade = kept.MoveCheck |> Option.exists _.Moved
      TurnGaps = turnGaps
      KeptSettleCalls = kept.Calls
      InTheWay = None
      GaveWay = false
      Stopped = []
      Doubts = passes |> List.collect _.Doubts |> List.distinctBy _.Job }

/// The first answer's results as span tags.
let private tagFirst (span: Telemetry.Span) (first: Pass) =
    let attempt = first.Attempt
    span.Tag("rpggen.beat", attempt.Resolution.Beat)
    span.Tag("rpggen.ops", Json.serialize attempt.Resolution.Ops)
    span.Tag("rpggen.rejected", Json.serialize attempt.Rejected)
    span.Tag("rpggen.dropped", Json.serialize (attempt.Dropped @ first.SlipDropped))

/// What the page's answers are judged by, the first and the repair's alike.
type private Turn =
    {
        Engine: Engine
        Tier: XpAward
        Before: World // before the page's mechanics
        Mechanics: Mechanics.Outcome
        Pages: Page list
        Input: string
        Actions: PlannedAction list
        Fight: Combat option
        Told: RoundTurns.Round option
        /// The party wants something of a person here (#449).
        Dealing: bool
        /// Whom the player's words send away (#604).
        Leaving: CharacterId list
        /// The words only ask about a price (#490).
        Price: OnlyAsks.Price option
        /// The jobs that the party says it will not do.
        Refusing: JobWords.Refusing list
        Context: Decide.Context
    }

/// An answer after what code drops of it and the side questions about it.
type private Settled =
    {
        Answer: Resolution
        Handed: HandedStep.Change list
        /// The hero's thing that goes towards what is bought (#586).
        Traded: ItemId option
        /// The piles of which only a part goes (#582).
        Parts: OneOfMany.Part list
        SlipDropped: (string * Op) list
        OwnDropped: (string * Op) list
        MoveCheck: MoveCheck option
        Calls: Llm.CallRecord list
        /// The creatures asked about on this page so far.
        Creatures: Map<CreatureStep.Alike, Creatures.Creature option>
    }

/// What code decides goes from the answer (`dropOwn`). Then whether each promise of coin is a price (#287), `Settle.settle`,
/// the stat block of each new creature by its look (#406) and who was handed each new thing (#449).
/// `known`: the creatures already asked about on this page.
let private settleAll (turn: Turn) (press: PartyMove.Press option) known (raw: Resolution) ct =
    task {
        let engine, world, input = turn.Engine, turn.Mechanics.World, turn.Input

        // First of all, so that every step and the rules read the same ops.
        let said = raw.Reply |> Option.fold (fun _ reply -> reply.Says) ""

        let raw =
            { raw with
                Ops =
                    raw.Ops
                    |> AnswerSlips.facing world $"{input} {raw.Beat} {said}"
                    |> AnswerSlips.mend world
                    |> JobEnd.partly world input }

        // Before anything reads a purchase in it (#490, #586).
        let ops, undealt =
            if turn.Price.IsSome then OnlyAsks.withoutDeal world raw.Reply raw.Ops else raw.Ops, []

        let raw =
            turn.Price
            |> Option.bind (fun _ -> OnlyAsks.nothingYet world ops)
            |> Option.fold (fun raw words -> telling words raw) { raw with Ops = ops }

        let raw =
            undealt
            |> List.choose (function
                | TendWound(healer, patient, _, _) -> Some(Id.ofHealer healer, patient)
                | _ -> None)
            |> List.distinct
            |> List.fold (fun answer care -> CareStep.tellUntended world turn.Pages care answer) raw

        // A quest's own thing that the words may keep, and a hero healed by nothing (#587).
        let! raw, kept, moved, termCalls =
            TermsStep.settle engine turn.Pages world turn.Fight.IsNone turn.Mechanics.Events input raw ct

        let undropped, ownDropped = dropOwn turn.Fight turn.Before turn.Actions turn.Mechanics raw

        // The number of things that the answer wrote as gold (#611); the pile is asked about below, as on any page without coin.
        let undropped, ownDropped =
            if turn.Fight.IsSome then
                undropped, ownDropped
            else
                let earlier =
                    turn.Pages
                    |> List.tryLast
                    |> Option.map (fun page ->
                        page.Input
                        :: page.Beat
                        :: (Speakers.quotes page.Narration |> List.map (Speakers.text page.Narration))
                        |> String.concat "\n")
                    |> Option.defaultValue ""

                let page =
                    let says = undropped.Reply |> Option.map _.Says |> Option.defaultValue ""
                    $"{undropped.Beat}\n{says}\n{undropped.Summary}"

                let ops, counted = CountAsGold.drop world earlier input page undropped.Ops
                let ops, again = CoinOnce.repeated world input page ops
                let ops, wage = CoinOnce.ofHired turn.Mechanics.Events ops

                let ops, paidBefore = CoinSaid.alreadyPaid world turn.Pages input ops
                let ops, unasked = CoinSaid.unasked world turn.Pages input undropped.Reply ops

                let told =
                    [ if not paidBefore.IsEmpty then
                          "That was paid before: nothing more is paid now."
                      if not unasked.IsEmpty then
                          "No gold is paid yet: the party has not agreed to the price." ]

                (told, { undropped with Ops = ops }) ||> List.foldBack telling,
                ownDropped
                @ under "countdropped" counted
                @ under "moneydropped" (again @ wage)
                @ under "coinpaidbefore" paidBefore
                @ under "coinunasked" unasked

        let! owed, whoCalls = PricedPromiseStep.judgePromises engine world input undropped ct

        let! owed, careCalls =
            CareStep.judge engine world turn.Pages (turn.Context.Denials |> Option.bind _.Answer) input owed ct

        // A party that got away from the fight is where it ran to: a place made beside that is not asked about (#585).
        let isAway = turn.Fight.IsSome && PartyMove.isAway turn.Before turn.Mechanics.Events

        let! settled, slipDropped, moveCheck, calls =
            settle engine world turn.Pages press isAway moved turn.Actions turn.Mechanics.Rolls input owed ct

        // What was paid for a quest's thing that no words hand over, now that the quest question is answered (#587).
        let settled =
            let denials = Denials.ofPage turn.Before turn.Mechanics.Played
            let settled, stays = TermsStep.untaken world turn.Mechanics.Played moved settled
            TermsStep.unpaid world input denials (Option.orElse stays kept) owed.Ops settled

        // After the move question, which would ask about a place the party is kept out of (#334).
        let ops, stayed = JobVisit.stay world turn.Pages input settled.Ops
        let settled = { settled with Ops = ops }

        // No page but a journey's own takes the party over a road of days (#365); `Pipeline` writes that one.
        let settled =
            match
                PartyMove.overRoad
                    turn.Pages
                    world
                    input
                    turn.Actions
                    turn.Mechanics.Rolls
                    (turn.Mechanics.Events @ CompanionCheck.leaving turn.Leaving)
                    settled.Reply
                    ops
            with
            | Some(PartyMove.Stays told) ->
                { telling told settled with
                    Ops = PartyMove.stay world ops
                    // The hours of a journey that nobody makes do not pass.
                    Time = (if settled.Time.IsTravel then Minutes 10 else settled.Time) }
            | _ -> settled

        // The page and the log have them at one place. Whatever the button or the page's first walk came to is settled already.
        let settled, agreed =
            if press.IsSome || turn.Fight.IsSome || stayed > 0 then
                settled, None
            else
                PageAndLog.agree turn.Pages world input turn.Mechanics.Rolls settled

        let! settled, creatures, creatureCalls = CreatureStep.settle engine turn.Tier world known settled ct

        let! settled, handed, handedCalls =
            HandedStep.settle engine world turn.Dealing turn.Actions input settled ct

        let! traded, tradeCalls = judgeTrade engine world input settled.Ops ct
        let! settled, parts, partCalls = ManyStep.settle engine world input raw.Ops settled ct

        return
            { Answer = settled
              Handed = handed
              Traded = traded
              Parts = parts
              SlipDropped = under "slipdropped" slipDropped
              OwnDropped = under Nets.askingDropped undealt @ ownDropped
              MoveCheck = moveCheck
              Calls =
                termCalls
                @ whoCalls
                @ careCalls
                @ calls
                @ markers "jobstayed" stayed
                @ (agreed |> Option.map (fun name -> markers name 1) |> Option.defaultValue [])
                @ creatureCalls
                @ handedCalls
                @ tradeCalls
                @ partCalls
              Creatures = creatures }
    }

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

/// The jobs that the answer ends though they are not done are refused it (`JobDone`), and code pays those that end. A round
/// page has no such rules, so there the ending goes from the answer.
let private judgedJobs (turn: Turn) (isPressed: bool) (raw: Resolution) ct =
    task {
        // The world as the answer finds it.
        let now, rolls = turn.Mechanics.World, turn.Mechanics.Rolls
        let engine, pages, input, context = turn.Engine, turn.Pages, turn.Input, turn.Context

        let! claimed, goingCalls =
            if context.Denials.IsSome then
                JobWords.onlyTold engine now pages isPressed input raw.Ops ct
            else
                Threading.Tasks.Task.FromResult(None, [])

        let raw =
            { raw with
                Ops = JobWords.ended now turn.Refusing raw.Ops }

        let held = context.Denials |> Option.map _.Held |> Option.defaultValue []
        let heldQuests = held |> List.map _.Quest |> Set.ofList

        let isAllowed op =
            let _, _, rejected = Decide.applyOps context now [ op ]
            rejected.IsEmpty

        let raw =
            { raw with
                Ops = JobEnd.unmade now raw.Ops }

        // A copy of a job's thing that the party found is the thing, for all that the jobs ask.
        let now = JobEnd.withCopies pages now

        let ops, proven =
            if context.Denials.IsSome then
                raw.Ops
                |> JobEnd.itself now heldQuests isAllowed
                // Not what `withoutDeal` has just held back (#490).
                |> (if turn.Price.IsSome then
                        id
                    else
                        JobEnd.recorded now heldQuests isAllowed turn.Actions rolls input $"{raw.Beat} {raw.Summary}")
                |> JobEnd.finish now heldQuests (lastBeat pages) input raw.Beat
            else
                raw.Ops, Set.empty

        let ops, toldJobs = JobTelling.finish now heldQuests (lastBeat pages) input raw.Beat ops
        let proven = proven + toldJobs

        let raw =
            { raw with
                Ops = JobEnd.inFront now heldQuests proven ops }

        let! unshown, calls =
            JobDone.unshown engine (JobEnd.withCopies pages turn.Before) pages held proven input raw ct

        let refused = Set.ofSeq unshown.Keys + heldQuests

        let ops =
            (if context.Denials.IsSome then
                 raw.Ops
             else
                 raw.Ops |> List.filter (Completion.completes >> Option.exists (fst >> unshown.ContainsKey) >> not))
            |> JobTelling.waiting now refused input raw.Beat

        let paid =
            JobPaid.settle
                now
                (JobPayment.terms pages)
                refused
                input
                $"{raw.Beat} {raw.Summary}"
                (JobCoin.isWonByHand now.Party rolls)
                ops

        let! finished, paidCalls =
            match context.Denials with
            | Some denials when denials.Finished.IsNone -> PaidAgainStep.finished engine now input paid.Ops ct
            // A repair: the words are the same, so what the first answer's question said holds.
            | Some denials -> Threading.Tasks.Task.FromResult(denials.Finished, [])
            | None -> Threading.Tasks.Task.FromResult(None, [])

        let! unwanted, potionCalls =
            match context.Denials with
            // Of a repair it is asked again: that may heal the hero whom the words mean.
            | Some _ -> PotionStep.unwanted engine now pages input paid.Ops ct
            | None -> Threading.Tasks.Task.FromResult(None, [])

        let! isUnspent, spentCalls = TermsStep.unspent engine pages now context.Denials paid.Ops ct

        return
            { Context =
                { context with
                    Denials =
                        context.Denials
                        |> Option.map (fun denials ->
                            { denials with
                                // The one who takes a quest's thing for its reward gives nothing away, whoever the words made act.
                                Puppeted =
                                    QuestTerms.exchanged now paid.Ops
                                    |> Option.fold
                                        (fun puppets held -> Set.remove held.Giver.Id puppets)
                                        denials.Puppeted
                                Page =
                                    raw.Reply
                                    |> Option.map (fun { Who = ReplierId who; Says = says } -> [ who; says ])
                                    |> Option.defaultValue []
                                    |> List.append [ raw.Beat; raw.Summary ]
                                    |> String.concat " "
                                Unshown = unshown
                                Claimed = claimed
                                CodePaid = paid.Paid
                                Finished = finished
                                Unwanted = unwanted
                                Unspent = isUnspent }) }
              Answer =
                { raw with
                    Ops = paid.Ops
                    Beat = (if paid.IsChanged then $"{raw.Beat} {HandIn.told}" else raw.Beat)
                    Summary = (if paid.IsChanged then $"{raw.Summary} {HandIn.told}" else raw.Summary) }
              Doubts = unshown.Values |> Seq.toList
              IsClaim = claimed.IsSome
              IsSumChanged = paid.IsChanged && raw.Reply |> Option.exists (_.Says >> Replies.namesSum)
              Calls = goingCalls @ calls @ paidCalls @ potionCalls @ spentCalls }
    }

/// The answer applied to the world. What the rules refuse to hand over (#449) stands as it was written.
let private passFrom (turn: Turn) (settled: Settled) (judged: JudgedJobs) (answer: Resolution) : Pass =
    let tryOut =
        attemptWith
            settled.Traded
            settled.Parts
            judged.Context
            turn.Before
            turn.Mechanics
            turn.Pages
            turn.Actions
            turn.Input

    let first = tryOut answer

    let applied =
        match HandedStep.putBack settled.Handed (first.Rejected |> List.map _.Op) answer with
        | None -> first
        | Some written ->
            let again = tryOut written

            { again with
                Dropped = again.Dropped @ under "handedback" (written.Ops |> List.except answer.Ops) }

    { Attempt =
        { applied with
            SumChanged = applied.SumChanged || judged.IsSumChanged }
      SlipDropped = settled.SlipDropped
      OwnDropped = settled.OwnDropped
      MoveCheck = settled.MoveCheck
      Calls = settled.Calls @ judged.Calls
      Doubts = judged.Doubts }

/// The answer with the pay for its jobs left out.
let private unpaid (turn: Turn) (answer: Resolution) =
    { answer with
        Ops = JobVisit.withoutPay turn.Mechanics.World answer.Ops }

/// The answer when `stopper` stops the party on this page, so that it goes nowhere.
let private keptHere (turn: Turn) (stopper: string option) (answer: Resolution) =
    stopper
    |> Option.fold (fun answer who -> PartyMove.stoppedBy who turn.Pages turn.Mechanics.World answer) answer

/// The repair pass: a second Resolver call on the rejected ops, kept only if it is no worse than the first answer.
/// `isStopped`: the first answer told a job's goal as met, and somebody stops it or nothing shows it (#334), so the repair is kept and
/// pays nothing. `stopper`: who stops the party on this page.
let private repairStage
    (turn: Turn)
    (repliers: Character list)
    (mustReply: bool)
    (prompt: string)
    (first: Pass)
    (creatures: Map<CreatureStep.Alike, Creatures.Creature option>)
    (press: PartyMove.Press option)
    (isStopped: bool)
    (stopper: string option)
    (emit: TurnEvent -> unit)
    ct
    =
    task {
        emit (Stage "repairing")
        use repairSpan = Telemetry.span "repair"
        let refused = first.Attempt.Rejected

        // A repair call that throws is a repair that failed, not a lost turn (#341).
        let! repair, _, call =
            task {
                try
                    return!
                        resolve
                            turn.Engine
                            turn.Mechanics.World
                            repliers
                            mustReply
                            turn.Told
                            (Prompts.repairUser prompt refused)
                            ct
                with
                | :? OperationCanceledException when ct.IsCancellationRequested ->
                    return raise (OperationCanceledException ct)
                | error -> return Error error.Message, "", marker turn.Engine.Resolver.Name
            }

        let! second =
            task {
                match repair with
                | Error _ -> return None
                | Ok(raw, _) ->
                    let! settled = settleAll turn press creatures raw ct

                    // Its own pay goes first: code pays for what the repair truly ends.
                    let answer =
                        (if isStopped then unpaid turn settled.Answer else settled.Answer) |> keptHere turn stopper

                    // Coin refused in the first answer does not come back with a minus.
                    let answer =
                        { answer with
                            Ops =
                                answer.Ops
                                |> JobClosed.withoutTurnedBack turn.Before.Party (refused |> List.map _.Op)
                                |> QuestTerms.unended turn.Mechanics.World first.Attempt.Resolution.Ops }

                    let! judged = judgedJobs turn (press |> Option.exists (_.IsRemains >> not)) answer ct
                    return Some(passFrom turn settled judged judged.Answer)
            }

        // A repair that fails keeps the first.
        let isKept =
            second
            |> Option.exists (fun second ->
                isStopped || obj.ReferenceEquals(better first.Attempt second.Attempt, second.Attempt))

        let kept = second |> Option.filter (fun _ -> isKept) |> Option.defaultValue first
        repairSpan.Tag("rpggen.repair.kept", isKept)
        repairSpan.Tag("rpggen.rejected", Json.serialize kept.Attempt.Rejected)

        return
            { Call = call
              Pass = second
              IsKept = isKept }
    }

/// The party's place as the note of an event names it: in a part of the event's place, with that place (#560).
let private whereMet (world: World) (beat: Beat) =
    let here = World.placeName world world.PartyLocation

    match world.Arc |> Option.bind (fun arc -> StoryArc.placeOf arc beat) with
    | Some whole when whole <> world.PartyLocation -> $"{here}, a part of {World.placeName world whole}"
    | _ -> here

/// After the note of an event in a part of its place: who comes in with it (#560). The log moves them once the page has told it.
let private whoComes (world: World) (beat: Beat) =
    world.Arc
    |> Option.bind (fun arc ->
        match StoryArc.comesIn world arc beat with
        | [] -> None
        | people ->
            people
            |> List.map (fun person -> person.Name, World.placeName world person.Location)
            |> ArrivalPrompts.comesInNote
            |> Some)
    |> Option.defaultValue ""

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
                return
                    Some(
                        beat,
                        ArrivalPrompts.resolverNote (whereMet before beat) beat.What + whoComes before beat,
                        "eventdue"
                    )
            else
                return None
        | _ -> return None
    }

/// The event that waits where a press takes the party (#288, docs/design/act-holds.md), told on the page that arrives.
/// A fight, a danger, a hero down, somebody in the way or a person the event needs elsewhere holds it.
let coming (world: World) (pages: Page list) (press: PartyMove.Press) (inTheWay: bool) =
    match press with
    | PartyMove.Kept _
    | PartyMove.Remains -> None
    | _ when inTheWay || Arrival.busy pages world -> None
    | PartyMove.Goes toward
    | PartyMove.Came(_, toward, _)
    | PartyMove.Stopped(_, toward, _, _, _) ->
        let there = Evolve.fold world (Escorted.moves [] world toward)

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

            beat, ArrivalPrompts.comingNote (whereMet there beat) beat.What others + whoComes there beat, "eventpress")

/// Resolve the rolled actions: one Resolver call, then one repair pass if the rules rejected any ops. `round`: the
/// round a round page plays (#99), which tells the turns (#210: one line each, joined into the beat), adds the combat
/// note and drops the answer's harm and XP (Combat.dropResolverOps) and Prone (Combat.dropResolverProne, #117)
/// before the side questions; None on every other page, where nothing differs. `answer`: what the person asked said
/// (#263), a fact for the request's end and for the rules. `gift`: whose gift the player's words told (#261), for the rules. `joining`: what came of an ask to join the party (#224), the
/// same way. `leaving`: whom the player's words send away (#604), who go when the answer has been applied. `truth`: the earned truth the words ask for (#507), and who tells it. `closed`: who will not tell what the
/// words go for until tomorrow (#444). `dealing`: the party wants something of a person here (#449), who may hand them a
/// thing. `price`: the words only ask about a price (#490). `telling`: the job that somebody here tells the party of (#334); at a job's place whoever stands in the way goes
/// first. `press`: what the map's button for a place near by comes to (#435). `sought`: the place that
/// they name and nobody has told of (#502).
let resolveWith
    (round: RoundPlay option)
    (answer: Asked.Answer option)
    (gift: CharacterId option)
    (joining: Recruit.Answer option)
    (leaving: CharacterId list)
    (truth: Truths.Asked option)
    (closed: Character option)
    (dealing: bool)
    (price: OnlyAsks.Price option)
    (telling: JobOffer.Offer option)
    (press: PartyMove.Press option)
    (sought: Sought.Sought option)
    (difficulty: StoryDifficulty option)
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

        // At a job's place whoever is against the goal answers first, and once more when the party does well (#334). They stop
        // no try that the party won.
        let held =
            if round.IsSome then
                []
            else
                JobVisit.held mechanics.World pages
                |> JobVisit.inFront mechanics.World
                |> JobVisit.heldAfter mechanics.World mechanics.Rolls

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
                          IsLast = true
                          GivesWay = false })
                )
                |> Option.filter (_.Person >> person >> Option.isSome)

        let speaker = standing |> Option.bind (_.Person >> person)

        let telling = if speaker.IsSome then None else telling

        // Whoever stops the party keeps it here, wherever the map's button points (#435).
        let isStopped = standing |> Option.exists JobVisit.stopsParty
        let press = if isStopped then None else press

        // On a round page, the foe who says a line (#399).
        let foe = round |> Option.bind _.Speaks |> Option.map (fun (foe, _) -> mechanics.World.Characters[foe])

        let standsNote =
            match standing with
            | Some { GivesWay = true; IsLast = isLast } ->
                let tries =
                    JobVisit.wonTries mechanics.World mechanics.Rolls
                    |> List.map (fun (who, check) ->
                        let intent =
                            actions
                            |> List.tryPick (fun action ->
                                match action.Kind with
                                | Check(_, asked, _, _, _) when action.Actor = who && asked = check ->
                                    Some action.Intent
                                | _ -> None)

                        Slice.name mechanics.World who, intent |> Option.defaultValue "what they tried")

                NotebookPrompts.givesWayNote isLast tries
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
                    | None, None, None ->
                        match price with
                        | Some { Of = Some asked } ->
                            Addressed.Only(company |> List.filter (fun person -> person.Id = asked))
                        | _ -> Addressed.onPage players company answer joining said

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
                JobEnd.handing (JobEnd.withCopies pages mechanics.World) (lastBeat pages) said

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

        // What the heroes do about the great moment that waits for a deed (docs/design/deed-turns.md).
        let! deeds, deedCalls =
            if round.IsSome then
                Threading.Tasks.Task.FromResult(None, [])
            else
                let refused = answer |> Option.exists (fun answer -> not answer.Yes)
                DeedStep.settle engine before mechanics pages said refused ct

        let settles = deeds |> Option.exists _.End.IsSome

        let! event =
            // A pressed button (#435) takes the party away: nothing is told at the place left, only at the one come to.
            match press with
            // Nor on a page that ends an act by the heroes' own deed.
            | _ when round.IsSome || settles -> Threading.Tasks.Task.FromResult None
            | Some press ->
                // Words that go there may ask somebody something too: that is answered first. And nothing happens on the page that
                // rests.
                let isTaken =
                    answer.IsSome
                    || joining.IsSome
                    || truth.IsSome
                    || telling.IsSome
                    || not won.IsEmpty
                    || actions |> List.exists _.Kind.IsTakeRest

                Threading.Tasks.Task.FromResult(coming mechanics.World pages press (standing.IsSome || isTaken))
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

        let eventNote =
            event
            |> Option.map (fun (beat, note, _) -> note + ArrivalPrompts.landNote before beat)
            |> Option.defaultValue ""

        // Nobody goes anywhere on this page: the player's words say so, or it tells the event that waits here, which it does only
        // when their words keep them here.
        let isStaying = press.IsNone && round.IsNone && PartyMove.staysHere mechanics.World said

        let settlesAs =
            if press.IsNone && round.IsNone && (isStaying || event.IsSome) then
                Some PartyMove.Remains
            else
                press

        // A pressed page's note follows the one that says where they go; the others come first, as they always have.
        let beforeGoing, afterGoing = if press.IsSome then "", eventNote else eventNote, ""

        let askedForNote (truth: Truths.Asked option) =
            truth
            |> Option.map (fun asked ->
                { asked with
                    Truth = StoryArc.withPlace before asked.Truth })
            |> NotebookPrompts.askedForNote

        // A danger that the heroes' own deed settles neither shows itself nor attacks: the deed's note tells of it.
        let asBefore =
            match deeds with
            | Some verdict ->
                let faced = verdict.Met |> List.map (fun how -> MomentFaced(verdict.Act, pages.Length, how))

                { Evolve.fold asBefore faced with
                    Notebook.Danger =
                        asBefore.Notebook.Danger |> Option.filter (fun danger -> not (Deeds.settles danger.Foe verdict)) }
            | None -> asBefore

        let requestWith =
            requestFor fight told engine asBefore mechanics pages said actions answer joining repliers

        let request = requestWith won

        let deedNote = deeds |> Option.map (DeedPrompts.endingNote mechanics.World) |> Option.defaultValue ""

        let prompt =
            request
            + beforeGoing
            + deedNote
            + (speaker |> Option.map standsNote |> Option.defaultValue "")
            + AskedPrompts.onlyAsksNote mechanics.World price
            + askedForNote truth
            + (round |> Option.map (speaksNote before mechanics) |> Option.defaultValue "")
            + closedNote repliers
            + CompanionPrompts.leavingNote mechanics.World leaving
            + Prompts.goingNote mechanics.World (if isStaying then Some PartyMove.Remains else press)
            + SoughtPrompts.goingNote mechanics.World sought
            + afterGoing
            + (telling |> Option.map WorkPrompts.tellingNote |> Option.defaultValue "")
            + (handing |> List.map WorkPrompts.handingNote |> String.concat "")
            + (refusing |> List.map (fun job -> WorkPrompts.refusingNote job.Asker job.Goal) |> String.concat "")
            + (jobsOver
               |> List.choose (fun job ->
                   person job.Asker |> Option.map (fun asker -> WorkPrompts.closedNote asker job))
               |> String.concat "")

        let mustReply = speaker.IsSome || telling.IsSome

        let turn =
            { Engine = engine
              Tier = Encounter.tierFor difficulty
              Before = before
              Mechanics = mechanics
              Pages = pages
              Input = input
              Actions = actions
              Fight = fight
              Told = told
              Dealing = dealing && round.IsNone
              Leaving = leaving
              Price = price
              Refusing = refusing
              Context = contextFor difficulty rng before mechanics pages input actions round answer gift joining }

        let! (raw, turnGaps), _, resolveCall =
            resolve engine mechanics.World repliers mustReply told prompt ct |> Task.map withExtras

        span.Tag("rpggen.turngaps", $"{turnGaps.Missing} {turnGaps.Dropped} {turnGaps.Doubled}")
        let! settled = settleAll turn settlesAs Map.empty raw ct
        let! judged = judgedJobs turn press.IsSome settled.Answer ct

        // The page took a lie about a job for true, so its repair is kept whatever else it holds.
        let isBelieved = not judged.Doubts.IsEmpty || judged.IsClaim

        let stoppedBy op = JobVisit.stopping (Denials.holderOf mechanics.World Set.empty) mechanics.World held op

        // If the repair fails, the first answer stands, and it pays nothing either.
        let answered =
            if not isBelieved && judged.Answer.Ops |> List.forall (stoppedBy >> List.isEmpty) then
                judged.Answer
            else
                unpaid turn judged.Answer

        // Whoever stops the party does it here: nobody is on the way home while they stand in front of them.
        let stopper =
            standing
            |> Option.filter JobVisit.stopsParty
            |> Option.map _.Person
            |> Option.orElse (answered.Ops |> List.collect stoppedBy |> List.tryHead |> Option.map _.By)
            |> Option.map (Slice.name mechanics.World)

        let answered = keptHere turn stopper answered

        // A dropped op does not call for a repair.
        let first =
            let pass = passFrom turn settled judged answered

            { pass with
                Calls = spokenCalls @ refusalCalls @ deedCalls @ pass.Calls }

        let rejected = first.Attempt.Rejected
        tagFirst span first

        // A try for a job's goal in front of whoever is against it: they stop it, so the repair is theirs to answer.
        let stopped = rejected |> List.collect (_.Op >> stoppedBy) |> List.distinct

        let stoodAtFirst = speaker.IsSome
        let speaker = speaker |> Option.orElse (stopped |> List.tryHead |> Option.bind (_.By >> person))

        let finished (repair: Repair option) =
            let written = resolvedFrom answered.Ops resolveCall turnGaps first repair

            // Given once: it has happened (#469), unless the page's beat left it out, or a press did not bring the party
            // there after all, or brought them into a fight. With which path gave it (#288).
            let given =
                // Who comes in was said from the world before the page, with the party where the page has it (#560).
                let noted =
                    { before with
                        PartyLocation = written.World.PartyLocation }

                match event, before.Arc with
                | Some(beat, _, path), Some arc when
                    StoryArc.takenUp arc beat (List.last pages).Narration written.Resolution.Beat
                    && (path <> "eventpress" || (StoryArc.isMetHere noted arc beat && written.World.Combat.IsNone))
                    ->
                    Some(StoryArc.givenTo noted written.World arc pages.Length beat, path)
                | _ -> None

            let told = given |> Option.map fst |> Option.defaultValue []

            // What ends the act has been told as its end, whatever fight begins. A deed that failed is left to that fight.
            let faced =
                match before.Arc, deeds with
                | Some arc, Some verdict when verdict.End.IsSome || written.World.Combat.IsNone ->
                    Deeds.events arc pages.Length verdict
                | Some arc, Some verdict ->
                    Deeds.events
                        arc
                        pages.Length
                        { verdict with
                            Met = verdict.Met |> List.filter _.IsFought }
                | _ -> []

            { written with
                // Who came in with the event is there for the Narrator too (#560).
                World =
                    Evolve.fold
                        written.World
                        (told |> List.filter (fun event -> event.IsCharacterMoved || event.IsTagRemoved))
                Events = written.Events @ told @ faced
                SettleCalls =
                    written.SettleCalls
                    // "eventoffered": the Resolver had the note, whether or not its page took the event up.
                    @ (if event.IsSome then markers "eventoffered" 1 else [])
                    @ (if settles then markers "deedends" 1 else [])
                    @ (given |> Option.map (fun (_, path) -> markers path 1) |> Option.defaultValue [])
                InTheWay = speaker |> Option.map _.Id |> Option.orElse (stopped |> List.tryHead |> Option.map _.By)
                GaveWay = standing |> Option.exists _.GivesWay
                // Their first page is not the stop, and a repair that failed has told of none. Whoever gave way stops nobody after it.
                Stopped =
                    match standing with
                    | Some standing -> if standing.IsLast || standing.GivesWay then [ standing.Job ] else []
                    | None when repair |> Option.exists _.IsKept -> stopped |> List.map _.Job
                    | None -> [] }

        // Who is tied up as the page ends (docs/design/bound.md): asked once, of the answer that stands.
        let withPrisoners (written: Resolved) =
            task {
                // With what the ropes kept from happening.
                let refused =
                    written.Dropped |> List.choose (fun (net, op) -> if net = "idledropped" then Some op else None)

                let answer =
                    { written.Resolution with
                        Ops = written.Resolution.Ops @ refused }

                let! events, calls =
                    BoundStep.settle engine turn.Context players pages mechanics written.World said answer ct

                let tied = Evolve.fold written.World events
                let events = events @ Rulings.tiedXp before tied mechanics.Rolls written.Events
                // Last, so that it takes no other XP's place.
                let after = Evolve.fold written.World events
                let events = events @ Xp.turningPointXp after written.Events

                return
                    { written with
                        World = Evolve.fold written.World events
                        Events = written.Events @ events
                        SettleCalls = written.SettleCalls @ calls }
            }

        // Who steps in only now answers alone, so nobody else is told to tell the truth (#523): it goes on waiting. Nor is
        // the party told to go where the map's button points (#435): they are stopped.
        let repairPrompt =
            match speaker with
            | Some person when not stoodAtFirst ->
                requestWith (won |> List.filter (fun other -> other.Id = person.Id))
                + eventNote
                + deedNote
                + askedForNote (truth |> Option.bind (Truths.whoStillTells [ person ]))
                + closedNote [ person ]
                + standsNote person
            | _ -> prompt

        if rejected.IsEmpty then
            return! withPrisoners (finished None)
        else
            let repairing =
                { turn with
                    Context =
                        { turn.Context with
                            Denials =
                                turn.Context.Denials
                                |> Option.map (fun denials ->
                                    let first = judged.Context.Denials

                                    { denials with
                                        Finished = first |> Option.bind _.Finished
                                        Short = Gifts.short mechanics.World rejected }) } }

            let! repair =
                repairStage
                    repairing
                    (speaker |> Option.map List.singleton |> Option.defaultValue repliers)
                    (speaker.IsSome || telling.IsSome)
                    repairPrompt
                    first
                    settled.Creatures
                    (if stopper.IsSome then None else settlesAs)
                    (isBelieved || not stopped.IsEmpty)
                    stopper
                    emit
                    ct

            return! withPrisoners (finished (Some repair))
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
            { Attempt =
                { Resolution = { raw with Ops = [] }
                  World = mechanics.World
                  Events = []
                  Rejected = []
                  MustGo = false
                  IsTooDear = false
                  Dropped = under "ruledropped" raw.Ops
                  SumChanged = false
                  Untold = [] }
              SlipDropped = []
              OwnDropped = []
              MoveCheck = None
              Calls = []
              Doubts = [] }

        tagFirst span first
        return resolvedFrom raw.Ops resolveCall turnGaps first None
    }

/// Resolve the rolled actions of a page outside a fight. Public so the Resolver's labelled set can call it on frozen
/// worlds with forced dice.
let resolveStep engine before mechanics pages input actions rng emit ct =
    resolveWith
        None
        None
        None
        None
        []
        None
        None
        false
        None
        None
        None
        None
        None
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
          for path in [ "eventoffered"; "eventdue"; "eventpress"; "deedcheck"; "deedends" ] do
              if resolved.SettleCalls |> List.exists (fun call -> call.Agent = path) then
                  path, 1.0
          yield! Nets.read counted ]
