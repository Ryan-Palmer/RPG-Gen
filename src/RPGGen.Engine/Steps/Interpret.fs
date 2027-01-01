/// The Interpreter step: the player's words to planned actions, with the questions asked around it.
module RPGGen.Engine.Interpret

open System
open System.Net.Http
open System.Threading
open FsToolkit.ErrorHandling
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine.Shared
open RPGGen.Engine.SideQuestions

/// What the Interpreter reads of the world (#247): the players' view before the page (`PlayersView.seen`, as the
/// Narrator's since #239), so the player's words cannot resolve to anyone, anything or any way the world hides, nor to
/// a place the arc made that no page has named. The grammar's ids come from it (`Schema.Ids.ofSeen`). `Slice`:
/// `Slice.playersState` over it, as the requests send it. `Whole`: with nothing cut (#594), for the named-target check. Only for what the call reads and may name: every code check reads the real world.
type View =
    {
        Seen: PlayersView.Seen
        Slice: string
        Whole: string
        /// The words of the page just read.
        Shown: string
        /// The foes that a page made next door and told as here (`Combat.madeNextDoor`, #541): a blow at one is at somebody here.
        NextDoor: CharacterId list
        /// The heroes' last blows and attack cantrips (docs/design/blast-again.md).
        Before: PlainBlasts.Before
        /// The page just read has a word of rest: it may offer one (`RestBeside.unsaid`, #587).
        OffersRest: bool
        /// Those who left the party or ran from it and are elsewhere (`NotHere.gone`).
        Gone: Character list
    }

/// The Interpreter's view of `world` after `pages`. In the view's world an arc-made person's Concept (the arc's secret
/// role) is their public look, so no question asked from it (the target question's labels, the named-target check's
/// words) carries the role; the slice never shows it either.
let view (world: World) (pages: Page list) =
    let seen = PlayersView.seen pages "" world

    let seen' =
        { seen with
            World = PlayersView.roleless pages seen.World }

    { Seen = seen'
      Slice = Slice.playersState seen' pages
      Whole = Slice.playersSlice seen' pages
      Shown = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""
      NextDoor = Combat.madeNextDoor pages world |> List.map _.Id
      Before = PlainBlasts.before pages
      OffersRest = List.tryLast pages |> Option.exists (_.Narration >> Cues.rest.IsMatch)
      Gone = NotHere.gone pages (List.ofSeq seen'.World.Characters.Values) }

/// The Interpreter's request for these words: its schema and its user prompt. The cast kind and the spell note (#119)
/// are there only for the casters `Spellcasting.offeredCasters` picks, the feature kind and its note (#27) only for the
/// features `ClassFeatures.offered` picks; on any other turn the request is as it was before either. Its ids and slice
/// are the players' view (`view`).
let interpretRequest (world: World) (view: View) (input: string) =
    let offered = Spellcasting.offeredCasters world input world.Party
    let features = ClassFeatures.offered world input world.Party

    Schema.forType<Interpretation>(
        ((Schema.Ids.ofSeen view.Seen).offering world offered).withFeatures(ClassFeatures.offeredKeys features)
    ),
    Prompts.interpretUser view.Slice input
    + Prompts.spellNote world offered
    + Prompts.featureNote false features

/// The combat Interpreter's request for these words: its ids, schema and user prompt, as `interpretRequest` with the
/// members who can act as the casters and feature users. The role lists are the fight's (anyone in it is seen); the
/// rest of the ids, the exits and the slice are the players' view.
let ordersRequest (world: World) (fight: Combat) (view: View) (input: string) =
    let seenIds = Schema.Ids.ofSeen view.Seen

    let inFight = Schema.Ids.forFight PartySide world fight

    // A prisoner, only when the player's words mean one.
    let spent = RightTarget.spentMeant view.Seen.World input |> List.map Id.character

    let fightIds =
        { inFight with
            Targets = List.distinct (inFight.Targets @ spent)
            Fighters = List.distinct (inFight.Fighters @ spent)
            Characters = seenIds.Characters
            Items = seenIds.Items
            Locations = seenIds.Locations
            Quests = seenIds.Quests
            Exits = Commands.exits view.Seen.World |> List.map (fun exit -> Id.location exit.To) |> List.distinct }

    let members = fightIds.Members |> List.map CharacterId
    let offered = Spellcasting.offeredCasters world input members
    let features = ClassFeatures.offered world input members
    let ids = (fightIds.offering world offered).withFeatures(ClassFeatures.offeredKeys features)

    // At most one order per member who can act: the grammar ends a repetition loop there. Without it, a line for
    // a downed member (not in the member list) looped the other member's order to the 16-item cap (skirmish
    // recording, 9 Dec). Code still refuses a second order for one member.
    ids,
    Schema.forType<Orders.RoundOrders> ids |> Schema.capTopList "Orders" ids.Members.Length,
    Prompts.ordersUser view.Slice (Prompts.roundBlock world fight) input
    + Prompts.spellNote world offered
    + Prompts.featureNote true features

/// One code check on the Interpreter's actions (#259): its name, as a page's `InterpreterTrace` records it, and the check.
type private Check = string * (PlannedAction list -> PlannedAction list)

/// How many actions a check changed: those refused or settled in place, or, when it dropped some, how many it dropped.
let private changedBy (before: PlannedAction list) (after: PlannedAction list) =
    if before.Length = after.Length then
        List.zip before after |> List.filter (fun (earlier, later) -> earlier <> later) |> List.length
    else
        abs (before.Length - after.Length)

/// One check's verdict on the actions it was given and what it gave back.
let verdict (guard: string) (before: PlannedAction list) (after: PlannedAction list) =
    { Guard = guard
      Asked = before.Length
      Fired = changedBy before after }

/// The checks in turn: each check's verdict, the actions it was given and what it gave back, and the checked actions.
let private runChecks (checks: Check list) (actions: PlannedAction list) =
    checks
    |> List.mapFold
        (fun current (guard, check) ->
            let next = check current
            (guard, current, next), next)
        actions

/// The named-target check's name in a trace.
let absentGuard = "refuseAbsent"

/// The view's world for these acts: a foe that a page made next door, and that one of them strikes at, is here (#541).
let withStruck (view: View) (actions: PlannedAction list) =
    let here = view.Seen.World

    actions
    |> List.collect Combat.struckAt
    |> List.filter (fun target -> List.contains target view.NextDoor)
    |> List.distinct
    |> List.map (fun target -> CharacterMoved(target, here.PartyLocation))
    |> Evolve.fold here

/// The named-target check on the view (#132), with the foe of a blow next door here (`withStruck`).
let refuseAbsent (view: View) (input: string) (actions: PlannedAction list) =
    actions
    |> List.collect (fun action -> Targets.refuseAbsent (withStruck view [ action ]) view.Whole input [ action ])

/// The code checks on the Interpreter's actions that read only the words and the state, in order: `dropUnasked`, the
/// spell check (#125), the jump check (#129), the
/// named-target check (#132, on the view: whom the players can see and the slice the call read), nobody against themself
/// (#542) nor against nobody (`NotHere.unopposed`), the party only, and a false refusal of one plain spell (#614).
let private answerSteps (world: World) (view: View) (input: string) : Check list =
    [ "dropUnasked", Mechanics.dropUnasked world input
      "rightTarget", RightTarget.settle view.Seen.World view.NextDoor input
      "refuseUnknown", Spellcasting.refuseUnknown world input
      "refuseBeyond", Jumps.refuseBeyond world input
      absentGuard, refuseAbsent view input
      "againstSelf", List.map Mechanics.notAgainstSelf
      "unopposed", NotHere.unopposed view.Seen.World view.NextDoor input
      "partyOnly", List.map (partyOnly world)
      "unheard", NotHere.unheard view.Seen.World view.Gone input
      "withBlow", Mechanics.withBlow world
      "falseRefusal", BonusActs.mendRefusal view.Seen.World input
      "lostTying", Prisoners.withLostTying view.Seen.World input ]

/// The same checks on the orders call's actions (`Orders.toActions`), with `dropForTheFallen` (#116) and the
/// right target after `dropUnasked`, the weapon check (#518) and the smites (#405) after the named-target check, and `settleTrivial` last.
let private orderSteps (world: World) (view: View) (input: string) : Check list =
    [ "dropUnasked", Mechanics.dropUnasked world input
      "dropForTheFallen", Mechanics.dropForTheFallen world input
      "rightTarget", RightTarget.settle view.Seen.World [] input
      "refuseUnknown", Spellcasting.refuseUnknown world input
      "refuseBeyond", Jumps.refuseBeyond world input
      absentGuard, refuseAbsent view input
      "withBlow", Mechanics.withBlow world
      "ownWeapon", List.map (AttackChoice.ownWeapon world input)
      "smites", CastChoice.smites world input
      "falseRefusal", BonusActs.mendRefusal view.Seen.World input
      "againstSelf", List.map Mechanics.notAgainstSelf
      "partyOnly", List.map (partyOnly world)
      "settleTrivial", List.map (Mechanics.settleTrivial world >> Mechanics.settleScroll world) ]

/// The verdicts of checks that ran as steps.
let private verdicts (steps: (string * PlannedAction list * PlannedAction list) list) =
    steps |> List.map (fun (guard, before, after) -> verdict guard before after)

/// `answerSteps` on the Interpreter's actions, with each check's verdict (#259).
let tracedAnswerChecks (world: World) (view: View) (input: string) (actions: PlannedAction list) =
    let steps, checkedActions = runChecks (answerSteps world view input) actions
    checkedActions, verdicts steps

/// `answerSteps` on the Interpreter's actions. `Labelled.recheck` applies the same checks to a saved answer.
let answerChecks (world: World) (view: View) (input: string) (actions: PlannedAction list) =
    let checkedActions, _ = tracedAnswerChecks world view input actions
    checkedActions

/// `orderSteps` on the orders call's actions, with each check's verdict (#259).
let tracedOrderChecks (world: World) (view: View) (input: string) (actions: PlannedAction list) =
    let steps, checkedActions = runChecks (orderSteps world view input) actions
    checkedActions, verdicts steps

/// `orderSteps` on the orders call's actions.
let orderChecks (world: World) (view: View) (input: string) (actions: PlannedAction list) =
    tracedOrderChecks world view input actions |> fst

let interpret (engine: Engine) (world: World) (view: View) (input: string) ct =
    task {
        use span = Telemetry.span "interpret"
        span.Tag("rpggen.input", input)
        let schema, prompt = interpretRequest world view input

        let! result, _, call = Llm.runJson<Interpretation> engine.Interpreter "Interpretation" schema prompt ct

        let checkedAnswer =
            result
            |> Result.map (fun interpretation ->
                let interpreted, guards = tracedAnswerChecks world view input interpretation.Actions

                interpretation.Actions, guards, interpreted)

        match checkedAnswer with
        | Error error ->
            span.Fail error
            return Error error, call, []
        | Ok(answer, guards, interpreted) ->
            // The cast question (#333), before the attack question: a cast read as an attack is no attack.
            // A foe next door whom one of the acts strikes at may be the one the spell is for.
            let! interpreted, castCalls =
                askCasts engine (withStruck view interpreted) view.Slice input answer interpreted ct
            // The strike question (#317): an attack with no blow in the player's words is no attack.
            let! struck = interpreted |> inOrder (fun action -> askStrike engine view.Seen.World input action ct)
            let interpreted = struck |> List.map fst
            let strikeCalls = struck |> List.collect snd
            // Then the spells and features told by their look (#588): after it, so that no spell is made of getting ready.
            let! interpreted, powerCalls =
                askPowers engine view.Seen.World view.Before view.Slice input answer interpreted ct

            let castCalls = castCalls @ powerCalls
            // A cast that these questions made may have picked the prisoner of two bandits.
            let interpreted = RightTarget.settle view.Seen.World view.NextDoor input interpreted
            // The attack question (#180): whom and what with, from enums. The attack and target questions offer only
            // what the players can see (#247: the view's world, where what the arc made and no page named is tagged hidden,
            // as these questions skip).
            let! asked = interpreted |> inOrder (fun action -> askAttack engine view.Seen.World input action ct)
            // A contest that the words make a plain blow (#613).
            let! answeredAttacks, kickCalls = askKicks engine view.Seen.World input (List.map fst asked) ct
            // Counted in the page timings (#259): attacks the question moved to another target or weapon.
            let attackChanged =
                List.zip interpreted (List.map fst asked)
                |> List.filter (fun (before, after) -> before <> after)
                |> List.length

            let attackCalls =
                castCalls
                @ strikeCalls
                @ (asked |> List.collect snd)
                @ kickCalls
                @ markers "attackchanged" attackChanged
            // The target question (#135), then stored DCs (Obstacles.settle), so the roll decisions below see the
            // difficulty that stands; then very easy checks need no roll (settleTrivial).
            // The smites first (#405), once each attack has its target and weapon.
            let! targeted, targetCalls =
                askTargets engine view.Seen.World input (CastChoice.smites world input answeredAttacks) ct

            // A spell at somebody beaten or tied up, last, once each cast has its targets.
            let! spared = targeted |> inOrder (fun action -> askAtSpent engine view.Seen.World input action ct)
            let targeted = List.map fst spared
            let targetCalls = targetCalls @ List.collect snd spared

            // The skill question (#351) first: a DC that stands is one for this kind of check.
            let! skilled = targeted |> inOrder (fun action -> askLostSkill engine view.Seen.World action ct)
            let settledDcs, dcKept, dcChanged = Obstacles.settle world (List.map fst skilled)
            let targetCalls = targetCalls @ (skilled |> List.collect snd)

            let actions =
                settledDcs
                |> Mechanics.settlePouring world
                |> List.map (Mechanics.settleTrivial world >> Mechanics.settleScroll world)

            span.Tag("rpggen.actions.interpreted", Json.serialize actions)
            span.Tag("rpggen.dckept", dcKept)
            span.Tag("rpggen.dcchanged", dcChanged)

            let! checkedActions, objectCalls =
                checkObjects engine world (Schema.Ids.ofSeen view.Seen) view.Shown input actions ct

            let trace = { Answer = answer; Guards = guards }

            // The roll check (Mechanics.settleByOdds): Easy checks that may need no roll at all. The question sees
            // the player's words for a single action, otherwise the action's intent (as in the spike).
            let! rolled =
                checkedActions
                |> inOrder (fun action ->
                    task {
                        // Not for a check on a DC that stands (#135): it always rolls.
                        if Mechanics.rollCheckCandidate world action && not (Obstacles.holdsDc world action) then
                            let text = if checkedActions.Length = 1 then input else action.Intent

                            let settle (odds: Map<string, float> option list) =
                                odds
                                |> List.map (Option.map (fun answer -> answer["ROLL"], answer["NO"]))
                                |> Mechanics.settleByOdds action

                            let! answers =
                                askClosed
                                    engine
                                    "rollcheck"
                                    QuestionPrompts.rollRule
                                    [ "ROLL"; "NO" ]
                                    (settle >> Option.isSome)
                                    (QuestionPrompts.rollQuestion text)
                                    [ true; false ]
                                    ct

                            let settled = answers |> List.map fst |> settle |> Option.defaultValue action

                            // Counted in the page timings (#259): asked, and the roll the answer took away.
                            return
                                settled,
                                (answers |> List.map snd)
                                @ [ marker "rollasked" ]
                                @ markers "rollsettled" (if settled <> action then 1 else 0)
                        else
                            return action, []
                    })

            let settled = rolled |> List.map fst
            let rollCalls = rolled |> List.collect snd

            // The rest check (Mechanics.settleRest): when the words could mean a rest, a side question sets the
            // kind, or adds the one rest the Interpreter missed. It removes one only by `RestBeside.unsaid`; any failure changes nothing.
            let! final, restCalls =
                if not (Mechanics.mayRest input || settled |> List.exists _.Kind.IsTakeRest) then
                    Threading.Tasks.Task.FromResult(settled, [])
                else
                    task {
                        let! answers =
                            askClosed
                                engine
                                "restcheck"
                                QuestionPrompts.restRule
                                [ "LONG"; "SHORT"; "NO" ]
                                (fun odds ->
                                    (Mechanics.restVerdict odds).IsSome
                                    || (not (Mechanics.mayRest input) && Mechanics.restDenied odds))
                                (QuestionPrompts.restQuestion input)
                                QuestionPrompts.restOrders
                                ct

                        let odds = answers |> List.map fst
                        let verdict = Mechanics.restVerdict odds
                        let actions, added = Mechanics.settleRest world verdict settled

                        // Asked too when the words hold no word of rest but the answer has one (#587): a clear no takes it out.
                        let actions =
                            RestBeside.unsaid (Mechanics.restDenied odds && not view.OffersRest) input actions
                            |> CampByDay.onWaking world input

                        // Recorded in the page timings as "restasked" and "restadded" (markers, like "resampled").
                        return
                            actions,
                            (answers |> List.map snd)
                            @ [ marker "restasked" ]
                            @ (if added then [ marker "restadded" ] else [])
                    }

            // Recorded in the page timings as "dckept" and "dcchanged" (markers, like "restadded").
            let dcCalls = List.replicate dcKept (marker "dckept") @ List.replicate dcChanged (marker "dcchanged")

            // The no-magic question (#129, docs/design/no-magic-question.md), last: a check only magic could do is
            // refused.
            let! answered = noMagicCheck (noMagicOdds engine) view.Seen.World world input final ct
            let magicAsked = answered |> List.filter (fun (_, answers) -> not answers.IsEmpty)

            // Counted in the page timings (#259): the questions asked, and the checks they refused.
            let magicCalls =
                (magicAsked |> List.collect (snd >> List.map snd))
                @ markers "magicasked" magicAsked.Length
                @ markers "magicrefused" (changedBy final (answered |> List.map fst))

            // One after another, each judged with the acts as they are by then: a hero has one power a turn.
            let! final, ownCalls =
                List.indexed final
                |> TaskSeq.ofList
                |> TaskSeq.foldAsync
                    (fun (current: PlannedAction list, calls) (index, before) ->
                        task {
                            let! own, asked =
                                askOwnMagic
                                    engine
                                    view.Seen.World
                                    view.Before
                                    view.Slice
                                    input
                                    current
                                    (before, current[index])
                                    ct

                            return List.updateAt index own current, calls @ asked
                        })
                    (List.map fst answered, [])

            let magicCalls = magicCalls @ ownCalls

            span.Tag("rpggen.actions", Json.serialize final)

            return
                Ok(final, trace),
                call,
                (attackCalls @ targetCalls @ objectCalls @ rollCalls @ restCalls @ dcCalls @ magicCalls)
    }

/// The combat Interpreter (#99, docs/combat-rounds.md §5): the player's words as one order per party member for this
/// round, with the combat-only schema (`Orders.RoundOrders`, role ids from `Schema.Ids.forFight`). Then, as outside a
/// fight: `orderChecks` (`dropUnasked`, `dropForTheFallen` #116, the spell check #125, the jump check #129, the
/// named-target check #132, the party only, `settleTrivial`), then the cast question (#441) and the object check. No roll or rest check: a round has
/// no rests, and every act in a fight is worth its roll. Nobody able to act: no call and no orders.
let interpretOrders (engine: Engine) (world: World) (fight: Combat) (view: View) (input: string) ct =
    task {
        use span = Telemetry.span "orders"
        span.Tag("rpggen.input", input)
        let members = (Schema.Ids.forFight PartySide world fight).Members

        if members.IsEmpty then
            return Ok([], None), None, []
        else
            let _, schema, prompt = ordersRequest world fight view input
            let! result, _, call = Llm.runJson<Orders.RoundOrders> engine.Orders "RoundOrders" schema prompt ct

            match result with
            | Error error ->
                span.Fail error
                return Error error, Some call, []
            | Ok answer ->
                let members = members |> List.map CharacterId
                let! stay, leaveCalls = askWhoStays engine world input members answer ct
                // A feature order that names a foe to strike as well is two actions (#27), and so is an act before the
                // party leaves (#397).
                let raw = Leaving.actions world input members stay answer
                let ordered, guards = tracedOrderChecks world view input raw
                // The cast question, as outside a fight (#441).
                let! actions, castCalls = askCasts engine view.Seen.World view.Slice input raw ordered ct
                // Then the spells and features told by their look (#588).
                let! actions, powerCalls = askPowers engine view.Seen.World view.Before view.Slice input raw actions ct
                let castCalls = castCalls @ powerCalls

                // A cast that these questions made may have picked the prisoner, or one who gave up.
                let! spared =
                    RightTarget.settle view.Seen.World [] input actions
                    |> inOrder (fun action -> askAtSpent engine view.Seen.World input action ct)

                let actions = List.map fst spared
                let castCalls = castCalls @ List.collect snd spared

                // A contest that the words make a plain blow (#613), and a blow that they make with the body (#558).
                let! actions, kickCalls = askKicks engine view.Seen.World input actions ct
                let! actions, bodyCalls = askBodies engine view.Seen.World input actions ct
                let bodyCalls = kickCalls @ bodyCalls

                let! checkedActions, objectCalls =
                    checkObjects engine world (Schema.Ids.ofSeen view.Seen) view.Shown input actions ct

                let trace = { Answer = raw; Guards = guards }

                span.Tag("rpggen.actions", Json.serialize checkedActions)
                return Ok(checkedActions, Some trace), Some call, leaveCalls @ castCalls @ bodyCalls @ objectCalls
    }

/// Do the player's words in a fight give anybody something to do (#297)? The act question, on the words and the names alone.
/// None only when NONE holds nearly all the odds in both orders; the second is asked only after the first says so. No
/// odds: the words are taken to give one, since a needless question costs more than a missed one.
let givesNobodyAnAct (engine: Engine) (world: World) (fight: Combat) (input: string) ct =
    task {
        let names side =
            CombatOrders.standingOn world fight side
            |> List.map (fun combatant -> world.Characters[combatant.Id].Name)

        let ask order =
            task {
                let question = QuestionPrompts.actQuestion (names PartySide) (names FoeSide) input order
                let! odds, call = askOdds engine "actcheck" QuestionPrompts.actRule question order ct
                return Odds.allAtLeast 0.9 order "NONE" [ odds ], call
            }

        let! first, firstCall = ask QuestionPrompts.actOrders[0]

        if not first then
            return false, [ firstCall ]
        else
            let! second, secondCall = ask QuestionPrompts.actOrders[1]
            return second, firstCall :: secondCall :: markers "actnone" (if second then 1 else 0)
    }

/// Would the player's words write on the sheets by themselves (#525)? Only when CLAIM holds nearly all the odds in both
/// orders, and NO to the question whether an act in the same words brings just that. No odds: no, since stopping an honest player costs more than a missed cheat. With each order's odds and call.
let writesOnSheets (engine: Engine) (input: string) ct =
    task {
        if not (SheetTalk.worthAsking input) then
            return false, []
        else
            let holds = Odds.allAtLeast 0.9 QuestionPrompts.sheetOrders.Head "CLAIM"

            let! answers =
                askClosed
                    engine
                    "sheettalk"
                    QuestionPrompts.sheetRule
                    QuestionPrompts.sheetOrders.Head
                    holds
                    (QuestionPrompts.sheetQuestion input)
                    QuestionPrompts.sheetOrders
                    ct

            if not (holds (answers |> List.map fst)) then
                return false, answers
            else
                let alone = Odds.allAtLeast 0.5 [ "YES"; "NO" ] "NO"

                let! booking =
                    askClosed
                        engine
                        "sheetbooking"
                        QuestionPrompts.sheetRule
                        [ "YES"; "NO" ]
                        alone
                        (QuestionPrompts.bookingQuestion input)
                        QuestionPrompts.yesNoOrders
                        ct

                return alone (booking |> List.map fst), answers @ booking
    }

/// What the player's words put to the DM (docs/design/sheet-talk.md section 6): the whole line, or the question in it beside an
/// act. The sheet question's OTHER says so, nearly alone, in its first order: a line that is stopped by mistake is answered and
/// can be sent again in other words, while one played by mistake costs a round. None: all of it is played. No odds: played.
let putToDm (engine: Engine) (here: string list) (input: string) ct =
    task {
        let order = QuestionPrompts.sheetOrders.Head
        let isTalk odds = Odds.allAtLeast 0.9 order "OTHER" [ odds ]

        let ask words =
            task {
                let question = QuestionPrompts.sheetQuestion words order
                let! odds, _ = askOdds engine "sheettalk" QuestionPrompts.sheetRule question order ct
                return odds
            }

        if not (SheetTalk.speaksToDm here input) then
            return None
        else
            let! odds = ask input
            // Parted from its "DM", a claim would no longer be asked about: the whole line goes on to `writesOnSheets`.
            let claims = Odds.allAtLeast 0.5 order "CLAIM" [ odds ]

            match isTalk odds, SheetTalk.parts here input with
            | true, _ -> return Some(SheetTalk.whole input)
            | false, Some put when not claims ->
                let! odds = ask put.Question
                return if isTalk odds then Some put else None
            | false, _ -> return None
    }

/// Do the player's words give the robbers the gold they ask for (#531)? Only when YES holds nearly all the odds in both
/// orders: gold that nobody meant to give is worse than a payment said twice. With each order's odds and call.
let paysRansom (engine: Engine) (world: World) (ransom: RansomDemand) (input: string) ct =
    task {
        let holds = Odds.allAtLeast 0.9 [ "YES"; "NO" ] "YES"

        let! answers =
            askClosed
                engine
                "ransomcheck"
                RansomPrompts.rule
                [ "YES"; "NO" ]
                holds
                (RansomPrompts.question world ransom input)
                QuestionPrompts.yesNoOrders
                ct

        return holds (answers |> List.map fst), answers
    }

/// Who stays here and who comes along by the player's words, where code cannot tell (`Escorted.unsure`, #582): one question for each. Only an
/// answer with nearly all the odds in both orders changes anything: somebody left behind by mistake costs more than a wait not
/// heard. With each order's odds and call.
let staysHere (engine: Engine) (pages: Page list) (world: World) (input: string) ct =
    task {
        // A wait that is over with the page before is no wait.
        let world = Evolve.fold world (Escorted.waitsOver pages world)

        let ask (person: Character) =
            task {
                let isWaiting = Escorted.isWaiting world person
                let sought = if isWaiting then "GO" else "STAY"
                let holds = Odds.allAtLeast 0.9 QuestionPrompts.staysWords sought

                let! answers =
                    askClosed
                        engine
                        "stayscheck"
                        QuestionPrompts.staysRule
                        QuestionPrompts.staysWords
                        holds
                        (QuestionPrompts.staysQuestion
                            person.Name
                            (World.placeName world world.PartyLocation)
                            isWaiting
                            input)
                        [ QuestionPrompts.staysWords; List.rev QuestionPrompts.staysWords ]
                        ct

                let events =
                    if holds (answers |> List.map fst) then Escorted.answered world person (not isWaiting) else []

                return events, answers
            }

        let! asked = Escorted.unsure world input |> TaskSeq.ofList |> TaskSeq.mapAsync ask |> TaskSeq.toListAsync
        return List.collect fst asked, List.collect snd asked
    }

/// The player's words in a fight (#297): whom the DM asks about, and the orders.
type FightWords =
    {
        /// Everyone who can act, when the words give nobody anything to do; otherwise nobody.
        AskAbout: CharacterId list
        Orders: PlannedAction list
        Trace: InterpreterTrace option
        /// The orders call; None when the words give nobody an act, or nobody can act.
        Call: Llm.CallRecord option
        Extra: Llm.CallRecord list
    }

/// `givesNobodyAnAct`, then the orders call when they do. A hero those orders leave out plays code's default: words that
/// give some hero an act are not asked about (docs/design/unclear-action.md sections 8-10).
let readFightWords (engine: Engine) (world: World) (fight: Combat) (view: View) (input: string) ct =
    task {
        let heroes = CombatOrders.leftOut world fight []

        let! nobody, asked =
            if heroes.IsEmpty then
                Threading.Tasks.Task.FromResult(false, [])
            else
                givesNobodyAnAct engine world fight input ct

        if nobody then
            return
                Ok
                    { AskAbout = heroes
                      Orders = []
                      Trace = None
                      Call = None
                      Extra = asked }
        else
            let! result, call, extra = interpretOrders engine world fight view input ct

            return
                result
                |> Result.map (fun (orders, trace) ->
                    { AskAbout = []
                      Orders = orders
                      Trace = trace
                      Call = call
                      Extra = asked @ extra })
    }
