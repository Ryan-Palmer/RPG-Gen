/// The Interpreter step: the player's words to planned actions, with the questions asked around it.
module RPGGen.Engine.Interpret

open System
open System.Diagnostics
open System.Net.Http
open System.Threading
open FsToolkit.ErrorHandling
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine.Shared
open RPGGen.Engine.SideQuestions

/// What the Interpreter reads of the world (#247): the players' view before the page (`PlayersView.seen`, as the
/// Narrator's since #239), so the player's words cannot resolve to anyone, anything or any way the world hides, nor to
/// a place the arc made that no page has named. `Slice`: `Slice.playersSlice` over it; the grammar's ids come from it
/// too (`Schema.Ids.ofSeen`). Only for what the call reads and may name: every code check reads the real world.
type View =
    { Seen: PlayersView.Seen
      Slice: string }

/// The Interpreter's view of `world` after `pages`. In the view's world an arc-made person's Concept (the arc's secret
/// role) is their public look, so no question asked from it (the target question's labels, the named-target check's
/// words) carries the role; the slice never shows it either.
let view (world: World) (pages: Page list) =
    let seen = PlayersView.seen pages "" world

    let seen' =
        { seen with
            World = PlayersView.roleless pages seen.World }

    { Seen = seen'
      Slice = Slice.playersSlice seen' pages }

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

    let fightIds =
        { Schema.Ids.forFight PartySide world fight with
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

/// The named-target check's name in a trace: `refuseAbsent`, and again on the attack question's target.
let absentGuard = "refuseAbsent"

/// The named-target check's second run, on the attack question's answer (#180).
let private absentAfterAttackGuard = "refuseAbsentAfterAttack"

/// The code checks on the Interpreter's actions that read only the words and the state, in order: `dropUnasked`, the
/// spell checks (#119), the feature check (#177: a class feature the member's class lacks), the jump check (#129), the
/// named-target check (#132, on the view: whom the players can see and the slice the call read) and the party only.
let private answerSteps (world: World) (view: View) (input: string) : Check list =
    [ "dropUnasked", Mechanics.dropUnasked world input
      "refuseUnknown", Spellcasting.refuseUnknown world input
      "refuseMismatch", Spellcasting.refuseMismatch world input
      "refuseLacking", ClassFeatures.refuseLacking world input
      "refuseBeyond", Jumps.refuseBeyond world input
      absentGuard, Targets.refuseAbsent view.Seen.World view.Slice input
      "partyOnly", List.map (partyOnly world) ]

/// The same checks on the orders call's actions (`Orders.toActions`), with `CombatOrders.keepGiven` for `dropUnasked`
/// (#297: `given` is what the hero question was clear about; none is `dropUnasked` alone), `dropForTheFallen` (#116) after
/// `dropUnasked` and `settleTrivial` last.
let private orderSteps (world: World) (view: View) (input: string) (given: Map<CharacterId, bool>) : Check list =
    [ "dropUnasked", CombatOrders.keepGiven world input given
      "dropForTheFallen", Mechanics.dropForTheFallen world input
      "refuseUnknown", Spellcasting.refuseUnknown world input
      "refuseMismatch", Spellcasting.refuseMismatch world input
      "refuseLacking", ClassFeatures.refuseLacking world input
      "refuseBeyond", Jumps.refuseBeyond world input
      absentGuard, Targets.refuseAbsent view.Seen.World view.Slice input
      "partyOnly", List.map (partyOnly world)
      "settleTrivial", List.map (Mechanics.settleTrivial world) ]

/// A shadow count (#259): the actions the first named-target check refused that the attack question (#180) would
/// otherwise have asked about (`AttackChoice.asks` on the action as the Interpreter wrote it). Pure code.
let private absentShadow (world: World) (steps: (string * PlannedAction list * PlannedAction list) list) =
    steps
    |> List.filter (fun (guard, _, _) -> guard = absentGuard)
    |> List.sumBy (fun (_, before, after) ->
        List.zip before after
        |> List.filter (fun (earlier, later) ->
            later.Kind.IsImpossible && not earlier.Kind.IsImpossible && AttackChoice.asks world earlier)
        |> List.length)

/// The verdicts of checks that ran as steps.
let private verdicts (steps: (string * PlannedAction list * PlannedAction list) list) =
    steps |> List.map (fun (guard, before, after) -> verdict guard before after)

/// `answerSteps` on the Interpreter's actions, with what each did (#259): the checked actions, each check's verdict,
/// and the attacks the named-target check refused before the attack question could ask about them (`absentShadow`).
let tracedAnswerChecks (world: World) (view: View) (input: string) (actions: PlannedAction list) =
    let steps, checkedActions = runChecks (answerSteps world view input) actions
    checkedActions, verdicts steps, absentShadow view.Seen.World steps

/// `answerSteps` on the Interpreter's actions. `Labelled.recheck` applies the same checks to a saved answer.
let answerChecks (world: World) (view: View) (input: string) (actions: PlannedAction list) =
    let checkedActions, _, _ = tracedAnswerChecks world view input actions
    checkedActions

/// `orderSteps` on the orders call's actions, with each check's verdict (#259).
let tracedOrderChecks (world: World) (view: View) (input: string) given (actions: PlannedAction list) =
    let steps, checkedActions = runChecks (orderSteps world view input given) actions
    checkedActions, verdicts steps

/// `orderSteps` on the orders call's actions, by the names alone.
let orderChecks (world: World) (view: View) (input: string) (actions: PlannedAction list) =
    tracedOrderChecks world view input Map.empty actions |> fst

let interpret (engine: Engine) (world: World) (view: View) (input: string) ct =
    task {
        use span = Telemetry.span "interpret"
        span.Tag("rpggen.input", input)
        let schema, prompt = interpretRequest world view input

        let! result, _, call = Llm.runJson<Interpretation> engine.Interpreter "Interpretation" schema prompt ct

        let checkedAnswer =
            result
            |> Result.map (fun interpretation ->
                let interpreted, guards, shadow = tracedAnswerChecks world view input interpretation.Actions

                interpretation.Actions, guards, shadow, interpreted)

        match checkedAnswer with
        | Error error ->
            span.Fail error
            return Error error, call, []
        | Ok(answer, guards, shadow, interpreted) ->
            // The attack question (#180), first: whom and what with, from enums. Then the named-target check again on the
            // target it chose: the Interpreter's forced self-target passes that check whenever the words name the attacker
            // ("Mira stabs the goblin lookout", with no lookout here), and the question may move it onto someone the words
            // do not name. The attack and target questions offer only what the players can see (#247: the view's world,
            // where what the arc made and no page named is tagged hidden, as these questions skip).
            let! asked = interpreted |> inOrder (fun action -> askAttack engine view.Seen.World input action ct)
            let answeredAttacks = asked |> List.map fst
            let attacked = answeredAttacks |> Targets.refuseAbsent view.Seen.World view.Slice input
            // Counted in the page timings (#259): attacks the question moved to another target or weapon, and attacks
            // the first named-target check refused before the question could be asked.
            let attackChanged =
                List.zip interpreted answeredAttacks
                |> List.filter (fun (before, after) -> before <> after)
                |> List.length

            let attackCalls =
                (asked |> List.choose snd) @ markers "attackchanged" attackChanged @ markers "absentshadow" shadow
            // The target question (#135), then stored DCs (Obstacles.settle), so the roll decisions below see the
            // difficulty that stands; then very easy checks need no roll (settleTrivial).
            let! targeted, targetCalls = askTargets engine view.Seen.World input attacked ct
            let settledDcs, dcKept, dcChanged = Obstacles.settle world targeted
            let actions = settledDcs |> List.map (Mechanics.settleTrivial world)
            span.Tag("rpggen.actions.interpreted", Json.serialize actions)
            span.Tag("rpggen.dckept", dcKept)
            span.Tag("rpggen.dcchanged", dcChanged)

            let! checkedActions, objectCalls =
                checkObjects engine world (Schema.Ids.ofSeen view.Seen) input actions ct

            let trace =
                { Answer = answer
                  Guards = guards @ [ verdict absentAfterAttackGuard answeredAttacks attacked ] }

            let odds agent rule question answers = askOdds engine agent rule question answers ct

            // The roll check (Mechanics.settleByOdds): Easy checks that may need no roll at all. The question sees
            // the player's words for a single action, otherwise the action's intent (as in the spike).
            let! rolled =
                checkedActions
                |> inOrder (fun action ->
                    task {
                        // Not for a check on a DC that stands (#135): it always rolls.
                        if Mechanics.rollCheckCandidate world action && not (Obstacles.holdsDc world action) then
                            let text = if checkedActions.Length = 1 then input else action.Intent

                            let! answers =
                                [ true; false ]
                                |> inOrder (fun rollFirst ->
                                    odds
                                        "rollcheck"
                                        QuestionPrompts.rollRule
                                        (QuestionPrompts.rollQuestion text rollFirst)
                                        [ "ROLL"; "NO" ])

                            let pairs =
                                answers
                                |> List.map (
                                    fst >> Option.map (fun answerOdds -> answerOdds["ROLL"], answerOdds["NO"])
                                )

                            let settled = Mechanics.settleByOdds action pairs |> Option.defaultValue action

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
            // kind, or adds the one rest the Interpreter missed. Never removes a rest; any failure changes nothing.
            let! final, restCalls =
                if not (Mechanics.mayRest input) then
                    Threading.Tasks.Task.FromResult(settled, [])
                else
                    task {
                        let! answers =
                            QuestionPrompts.restOrders
                            |> inOrder (fun order ->
                                odds
                                    "restcheck"
                                    QuestionPrompts.restRule
                                    (QuestionPrompts.restQuestion input order)
                                    [ "LONG"; "SHORT"; "NO" ])

                        let actions, added =
                            Mechanics.settleRest world (Mechanics.restVerdict (answers |> List.map fst)) settled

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
            // Its calls are timed here (yesNoOdds keeps no call record), with the questions asked and the checks it
            // refused (#259).
            let magicClock = Stopwatch.StartNew()
            let! answered = noMagicCheck (noMagicOdds engine) world input final ct
            let magicAsked = answered |> List.filter (snd >> Option.isSome) |> List.length

            let magicCalls =
                if magicAsked = 0 then
                    []
                else
                    { marker "magiccheck" with
                        Seconds = magicClock.Elapsed.TotalSeconds }
                    :: markers "magicasked" magicAsked
                    @ markers "magicrefused" (changedBy final (answered |> List.map fst))

            let final = answered |> List.map fst

            span.Tag("rpggen.actions", Json.serialize final)

            return
                Ok(final, trace),
                call,
                (attackCalls @ targetCalls @ objectCalls @ rollCalls @ restCalls @ dcCalls @ magicCalls)
    }

/// The combat Interpreter (#99, docs/combat-rounds.md §5): the player's words as one order per party member for this
/// round, with the combat-only schema (`Orders.RoundOrders`, role ids from `Schema.Ids.forFight`). Then, as outside a
/// fight: `orderChecks` (`dropUnasked`, `dropForTheFallen` #116, the spell checks #119, the feature check #177, the jump
/// check #129, the named-target check #132, the party only, `settleTrivial`), then the object check. No roll or rest
/// check: a round has no rests, and every act in a fight is worth its roll. `given`: the heroes the hero question was
/// clear about (`CombatOrders.keepGiven`). Nobody able to act: no call and no orders.
let interpretOrders (engine: Engine) (world: World) (fight: Combat) (view: View) (input: string) given ct =
    task {
        use span = Telemetry.span "orders"
        span.Tag("rpggen.input", input)
        let members = (Schema.Ids.forFight PartySide world fight).Members

        if members.IsEmpty then
            return Ok([], None), None, []
        else
            let _, schema, prompt = ordersRequest world fight view input
            let! result, _, call = Llm.runJson<Orders.RoundOrders> engine.Orders "RoundOrders" schema prompt ct

            match
                result
                |> Result.map (fun answer ->
                    // A feature order that names a foe to strike as well is two actions (#27).
                    let raw = answer.Orders |> List.collect Orders.toActions
                    let actions, guards = tracedOrderChecks world view input given raw
                    raw, guards, actions)
            with
            | Error error ->
                span.Fail error
                return Error error, Some call, []
            | Ok(raw, guards, actions) ->
                let! checkedActions, objectCalls =
                    checkObjects engine world (Schema.Ids.ofSeen view.Seen) input actions ct

                let trace = { Answer = raw; Guards = guards }

                span.Tag("rpggen.actions", Json.serialize checkedActions)
                return Ok(checkedActions, Some trace), Some call, objectCalls
    }

/// The names standing on a side, as the fight's questions give them.
let private namesOn (world: World) (fight: Combat) side =
    CombatOrders.standingOn world fight side
    |> List.map (fun combatant -> world.Characters[combatant.Id].Name)

/// Do the player's words in a fight give anybody something to do (#297)? The act question, on the words and the names alone.
/// None only when NONE holds nearly all the odds in both orders; the second is asked only after the first says so. No
/// odds: the words are taken to give one, since a needless question costs more than a missed one.
let givesNobodyAnAct (engine: Engine) (world: World) (fight: Combat) (input: string) ct =
    task {
        let ask order =
            task {
                let question =
                    QuestionPrompts.actQuestion
                        (namesOn world fight PartySide)
                        (namesOn world fight FoeSide)
                        input
                        order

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

/// Do the words give each of these heroes something to do (#297)? The hero question, one hero at a time. In the answer
/// only when it is clear: true when YES holds nearly all the odds in the first order, false when NO does in both. A hero
/// in doubt, or with no odds, is left out of the map: the names decide.
let whoIsGiven (engine: Engine) (world: World) (fight: Combat) (input: string) (heroes: CharacterId list) ct =
    task {
        let ask hero order =
            let question =
                QuestionPrompts.heroQuestion
                    world.Characters[hero].Name
                    (namesOn world fight PartySide)
                    (namesOn world fight FoeSide)
                    input
                    order

            askOdds engine "herocheck" QuestionPrompts.heroRule question order ct

        let clear answer odds = Odds.allAtLeast 0.9 [ "YES"; "NO" ] answer odds

        let! answers =
            heroes
            |> inOrder (fun hero ->
                task {
                    let! first, firstCall = ask hero QuestionPrompts.heroOrders[0]

                    if clear "YES" [ first ] then
                        return Some(hero, true), [ firstCall ]
                    elif not (clear "NO" [ first ]) then
                        return None, [ firstCall ]
                    else
                        let! second, secondCall = ask hero QuestionPrompts.heroOrders[1]

                        return (if clear "NO" [ second ] then Some(hero, false) else None), [ firstCall; secondCall ]
                })

        return answers |> List.choose fst |> Map.ofList, answers |> List.collect snd
    }

/// The player's words in a fight (#297): whom they leave without anything to do, and the orders for the rest.
type FightWords =
    {
        /// The heroes who can act and were given nothing, in the party's order: the DM asks about them.
        LeftOut: CharacterId list
        Orders: PlannedAction list
        Trace: InterpreterTrace option
        /// The orders call; None when the words give nobody an act, or nobody can act.
        Call: Llm.CallRecord option
        Extra: Llm.CallRecord list
    }

/// `givesNobodyAnAct`, then `whoIsGiven`, then the orders call unless the words give nobody anything: the heroes left
/// with no order are the ones left out. That holds for a hero the words clearly give something and the call gave no
/// order: the DM asks, since code's default would play them with no word to the player.
let readFightWords (engine: Engine) (world: World) (fight: Combat) (view: View) (input: string) ct =
    task {
        let leftOut = CombatOrders.leftOut world fight

        let! nobody, asked =
            if (leftOut []).IsEmpty then
                Threading.Tasks.Task.FromResult(false, [])
            else
                givesNobodyAnAct engine world fight input ct

        let! given, heroCalls =
            if nobody then
                Threading.Tasks.Task.FromResult(Map.empty, [])
            else
                whoIsGiven engine world fight input (leftOut []) ct

        let asked = asked @ heroCalls

        let noHero =
            not (leftOut []).IsEmpty && leftOut [] |> List.forall (fun hero -> given.TryFind hero = Some false)

        if nobody || noHero then
            return
                Ok
                    { LeftOut = leftOut []
                      Orders = []
                      Trace = None
                      Call = None
                      Extra =
                        (if nobody then asked else marker "actnone" :: asked) @ markers "leftout" (leftOut []).Length }
        else
            let! result, call, extra = interpretOrders engine world fight view input given ct

            return
                result
                |> Result.map (fun (orders, trace) ->
                    { LeftOut = leftOut orders
                      Orders = orders
                      Trace = trace
                      Call = call
                      Extra = asked @ extra @ markers "leftout" (leftOut orders).Length })
    }
