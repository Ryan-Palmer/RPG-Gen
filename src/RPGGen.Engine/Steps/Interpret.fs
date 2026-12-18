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

/// The Interpreter's request for these words: its schema and its user prompt. The cast kind and the spell note (#119)
/// are there only for the casters `Spellcasting.offeredCasters` picks, the feature kind and its note (#27) only for the
/// features `ClassFeatures.offered` picks; on any other turn the request is as it was before either.
let interpretRequest (world: World) (slice: string) (input: string) =
    let offered = Spellcasting.offeredCasters world input world.Party
    let features = ClassFeatures.offered world input world.Party

    Schema.forType<Interpretation>(
        ((Schema.Ids.ofWorld world).offering world offered).withFeatures(ClassFeatures.offeredKeys features)
    ),
    Prompts.interpretUser slice input
    + Prompts.spellNote world offered
    + Prompts.featureNote false features

/// The combat Interpreter's request for these words: its ids, schema and user prompt, as `interpretRequest` with the
/// members who can act as the casters and feature users.
let ordersRequest (world: World) (fight: Combat) (slice: string) (input: string) =
    let fightIds = Schema.Ids.forFight PartySide world fight
    let members = fightIds.Members |> List.map CharacterId
    let offered = Spellcasting.offeredCasters world input members
    let features = ClassFeatures.offered world input members
    let ids = (fightIds.offering world offered).withFeatures(ClassFeatures.offeredKeys features)

    // At most one order per member who can act: the grammar ends a repetition loop there. Without it, a line for
    // a downed member (not in the member list) looped the other member's order to the 16-item cap (skirmish
    // recording, 9 Dec). Code still refuses a second order for one member.
    ids,
    Schema.forType<Orders.RoundOrders> ids |> Schema.capTopList "Orders" ids.Members.Length,
    Prompts.ordersUser slice (Prompts.roundBlock world fight) input
    + Prompts.spellNote world offered
    + Prompts.featureNote true features

/// The code checks on the Interpreter's actions that read only the words and the state, in order: `dropUnasked`, the
/// spell checks (#119), the feature check (#177: a class feature the member's class lacks), the jump check (#129), the
/// named-target check (#132) and the party only. `Labelled.recheck` applies the same checks to a saved answer.
let answerChecks (world: World) (slice: string) (input: string) (actions: PlannedAction list) =
    actions
    |> Mechanics.dropUnasked world input
    |> Spellcasting.refuseUnknown world input
    |> Spellcasting.refuseMismatch world input
    |> ClassFeatures.refuseLacking world input
    |> Jumps.refuseBeyond world input
    |> Targets.refuseAbsent world slice input
    |> List.map (partyOnly world)

/// The same checks on the orders call's actions (`Orders.toActions`), with `dropForTheFallen` (#116) after
/// `dropUnasked` and `settleTrivial` last.
let orderChecks (world: World) (slice: string) (input: string) (actions: PlannedAction list) =
    actions
    |> Mechanics.dropUnasked world input
    |> Mechanics.dropForTheFallen world input
    |> Spellcasting.refuseUnknown world input
    |> Spellcasting.refuseMismatch world input
    |> ClassFeatures.refuseLacking world input
    |> Jumps.refuseBeyond world input
    |> Targets.refuseAbsent world slice input
    |> List.map (partyOnly world >> Mechanics.settleTrivial world)

let interpret (engine: Engine) (world: World) (slice: string) (input: string) ct =
    task {
        use span = Telemetry.span "interpret"
        span.Tag("rpggen.input", input)
        let schema, prompt = interpretRequest world slice input

        let! result, _, call = Llm.runJson<Interpretation> engine.Interpreter "Interpretation" schema prompt ct

        match result |> Result.map (fun interpretation -> answerChecks world slice input interpretation.Actions) with
        | Error error ->
            span.Fail error
            return Error error, call, []
        | Ok interpreted ->
            // The attack question (#180), first: whom and what with, from enums. Then the named-target check again on the
            // target it chose: the Interpreter's forced self-target passes that check whenever the words name the attacker
            // ("Mira stabs the goblin lookout", with no lookout here), and the question may move it onto someone the words
            // do not name.
            let! asked = interpreted |> inOrder (fun action -> askAttack engine world input action ct)
            let attacked = asked |> List.map fst |> Targets.refuseAbsent world slice input
            let attackCalls = asked |> List.choose snd
            // The target question (#135), then stored DCs (Obstacles.settle), so the roll decisions below see the
            // difficulty that stands; then very easy checks need no roll (settleTrivial).
            let! targeted, targetCalls = askTargets engine world input attacked ct
            let settledDcs, dcKept, dcChanged = Obstacles.settle world targeted
            let actions = settledDcs |> List.map (Mechanics.settleTrivial world)
            span.Tag("rpggen.actions.interpreted", Json.serialize actions)
            span.Tag("rpggen.dckept", dcKept)
            span.Tag("rpggen.dcchanged", dcChanged)
            let! checkedActions, objectCalls = checkObjects engine world input actions ct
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

                            return
                                Mechanics.settleByOdds action pairs |> Option.defaultValue action,
                                answers |> List.map snd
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

                        // Recorded in the page timings as "restadded" (a marker, like "resampled").
                        return actions, (answers |> List.map snd) @ (if added then [ marker "restadded" ] else [])
                    }

            // Recorded in the page timings as "dckept" and "dcchanged" (markers, like "restadded").
            let dcCalls = List.replicate dcKept (marker "dckept") @ List.replicate dcChanged (marker "dcchanged")

            // The no-magic question (#129, docs/design/no-magic-question.md), last: a check only magic could do is
            // refused.
            let! answered = noMagicCheck (noMagicOdds engine) world input final ct
            let final = answered |> List.map fst

            span.Tag("rpggen.actions", Json.serialize final)
            return Ok final, call, (attackCalls @ targetCalls @ objectCalls @ rollCalls @ restCalls @ dcCalls)
    }

/// The combat Interpreter (#99, docs/combat-rounds.md §5): the player's words as one order per party member for this
/// round, with the combat-only schema (`Orders.RoundOrders`, role ids from `Schema.Ids.forFight`). Then, as outside a
/// fight: `orderChecks` (`dropUnasked`, `dropForTheFallen` #116, the spell checks #119, the feature check #177, the jump
/// check #129, the named-target check #132, the party only, `settleTrivial`), then the object check. No roll or rest
/// check: a round has no rests, and every act in a fight is worth its roll. Nobody able to act: no call and no orders.
let interpretOrders (engine: Engine) (world: World) (fight: Combat) (slice: string) (input: string) ct =
    task {
        use span = Telemetry.span "orders"
        span.Tag("rpggen.input", input)
        let members = (Schema.Ids.forFight PartySide world fight).Members

        if members.IsEmpty then
            return Ok [], None, []
        else
            let _, schema, prompt = ordersRequest world fight slice input
            let! result, _, call = Llm.runJson<Orders.RoundOrders> engine.Orders "RoundOrders" schema prompt ct

            match
                result
                |> Result.map (fun answer ->
                    answer.Orders
                    // A feature order that names a foe to strike as well is two actions (#27).
                    |> List.collect Orders.toActions
                    |> orderChecks world slice input)
            with
            | Error error ->
                span.Fail error
                return Error error, Some call, []
            | Ok actions ->
                let! checkedActions, objectCalls = checkObjects engine world input actions ct
                span.Tag("rpggen.actions", Json.serialize checkedActions)
                return Ok checkedActions, Some call, objectCalls
    }
