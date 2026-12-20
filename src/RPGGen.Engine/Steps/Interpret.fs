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

    let roleless =
        { seen.World with
            Characters =
                seen.World.Characters
                |> Map.map (fun id character ->
                    if seen.ArcMade.Contains(EntityRef.Character id) then
                        { character with
                            Concept = character.Visual }
                    else
                        character) }

    let seen' = { seen with World = roleless }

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

/// The code checks on the Interpreter's actions that read only the words and the state, in order: `dropUnasked`, the
/// spell checks (#119), the feature check (#177: a class feature the member's class lacks), the jump check (#129), the
/// named-target check (#132, on the view: whom the players can see and the slice the call read) and the party only.
/// `Labelled.recheck` applies the same checks to a saved answer.
let answerChecks (world: World) (view: View) (input: string) (actions: PlannedAction list) =
    actions
    |> Mechanics.dropUnasked world input
    |> Spellcasting.refuseUnknown world input
    |> Spellcasting.refuseMismatch world input
    |> ClassFeatures.refuseLacking world input
    |> Jumps.refuseBeyond world input
    |> Targets.refuseAbsent view.Seen.World view.Slice input
    |> List.map (partyOnly world)

/// The same checks on the orders call's actions (`Orders.toActions`), with `dropForTheFallen` (#116) after
/// `dropUnasked` and `settleTrivial` last.
let orderChecks (world: World) (view: View) (input: string) (actions: PlannedAction list) =
    actions
    |> Mechanics.dropUnasked world input
    |> Mechanics.dropForTheFallen world input
    |> Spellcasting.refuseUnknown world input
    |> Spellcasting.refuseMismatch world input
    |> ClassFeatures.refuseLacking world input
    |> Jumps.refuseBeyond world input
    |> Targets.refuseAbsent view.Seen.World view.Slice input
    |> List.map (partyOnly world >> Mechanics.settleTrivial world)

let interpret (engine: Engine) (world: World) (view: View) (input: string) ct =
    task {
        use span = Telemetry.span "interpret"
        span.Tag("rpggen.input", input)
        let schema, prompt = interpretRequest world view input

        let! result, _, call = Llm.runJson<Interpretation> engine.Interpreter "Interpretation" schema prompt ct

        // Only the actions whose copied words are the player's (#232, Mechanics.keepSaid), then the code checks.
        let said = result |> Result.map (fun interpretation -> Mechanics.keepSaid input interpretation.Actions)

        match said |> Result.map (fun (planned, _) -> answerChecks world view input planned) with
        | Error error ->
            span.Fail error
            return Error error, call, []
        | Ok interpreted ->
            said |> Result.iter (fun (_, dropped) -> span.Tag("rpggen.unsaid", dropped))
            // The attack question (#180), first: whom and what with, from enums. Then the named-target check again on the
            // target it chose: the Interpreter's forced self-target passes that check whenever the words name the attacker
            // ("Mira stabs the goblin lookout", with no lookout here), and the question may move it onto someone the words
            // do not name. The attack and target questions offer only what the players can see (#247: the view's world,
            // where what the arc made and no page named is tagged hidden, as these questions skip).
            let! asked = interpreted |> inOrder (fun action -> askAttack engine view.Seen.World input action ct)
            let attacked = asked |> List.map fst |> Targets.refuseAbsent view.Seen.World view.Slice input
            let attackCalls = asked |> List.choose snd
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
let interpretOrders (engine: Engine) (world: World) (fight: Combat) (view: View) (input: string) ct =
    task {
        use span = Telemetry.span "orders"
        span.Tag("rpggen.input", input)
        let members = (Schema.Ids.forFight PartySide world fight).Members

        if members.IsEmpty then
            return Ok [], None, []
        else
            let _, schema, prompt = ordersRequest world fight view input
            let! result, _, call = Llm.runJson<Orders.RoundOrders> engine.Orders "RoundOrders" schema prompt ct

            match
                result
                |> Result.map (fun answer ->
                    answer.Orders
                    // A feature order that names a foe to strike as well is two actions (#27).
                    |> List.collect Orders.toActions
                    |> orderChecks world view input)
            with
            | Error error ->
                span.Fail error
                return Error error, Some call, []
            | Ok actions ->
                let! checkedActions, objectCalls =
                    checkObjects engine world (Schema.Ids.ofSeen view.Seen) input actions ct

                span.Tag("rpggen.actions", Json.serialize checkedActions)
                return Ok checkedActions, Some call, objectCalls
    }
