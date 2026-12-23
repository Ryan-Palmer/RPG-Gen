/// The Interpreter's labelled set (docs/evals.md): frozen worlds, one input each, scored against a label.
module RPGGen.Eval.Labelled

open System
open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

type Item =
    { Fixture: string
      Input: string
      Label: string }

type Outcome =
    {
        Item: Item
        Repeat: int
        Actions: PlannedAction list
        Rolls: RollResult list
        Correct: bool
        Seconds: float
        Error: string option
        /// The Interpreter's raw answer and its checks' verdicts (#259), so a check can be switched off offline.
        /// Missing = None (runs saved before #259, and failed items).
        Interpreted: InterpreterTrace option
    }

/// The set file (evals/labelled/<name>.json) for `--set`: none for the main set, `confirm` for the confirmation
/// set (docs/evals.md; only to confirm a change chosen on the main set), `owner` for the owner-guard items (8 Dec:
/// fresh, unseen items on whose thing a his/her/their names), `adversarial` for the rule-breaking set (#28), `view`
/// for what the players may not see (#247: hidden or unnamed people, and look-alikes in plain sight), `view-blind` its
/// blind confirmation, `hostile` the hostile checks on absent people (#256),
/// `blows` blows at things (#314), `blows-blind` its blind half and `blows-other` its unmarked lines, `chains` plans
/// whose second step depends on the first one's roll (#262), `chains-blind` its blind half, `folds` such plans by one hero
/// (#273) and `folds-blind` its blind half. Anything else is an error, never the main set.
let setName (set: string option) =
    match set with
    | None -> Ok "interpreter"
    | Some "confirm" -> Ok "interpreter-confirm"
    | Some "owner" -> Ok "interpreter-owner"
    | Some "adversarial" -> Ok "interpreter-adversarial"
    | Some "features" -> Ok "interpreter-features"
    | Some "view" -> Ok "interpreter-view"
    | Some "view-blind" -> Ok "interpreter-view-blind"
    | Some "hostile" -> Ok "interpreter-hostile"
    | Some "blows" -> Ok "interpreter-blows"
    | Some "blows-blind" -> Ok "interpreter-blows-blind"
    | Some "blows-other" -> Ok "interpreter-blows-other"
    | Some "play" -> Ok "interpreter-play"
    | Some "play-confirm" -> Ok "interpreter-play-confirm"
    | Some "chains" -> Ok "interpreter-chains"
    | Some "chains-blind" -> Ok "interpreter-chains-blind"
    | Some "folds" -> Ok "interpreter-folds"
    | Some "folds-blind" -> Ok "interpreter-folds-blind"
    | Some other ->
        Error
            $"unknown set '{other}' (use confirm, owner, adversarial, features, view, view-blind, hostile, blows, blows-blind, blows-other, play, play-confirm, chains, chains-blind, folds or folds-blind, or no --set for the main set)"

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          { Fixture = entry.GetProperty("fixture").GetString() |> string
            Input = entry.GetProperty("input").GetString() |> string
            Label = entry.GetProperty("label").GetString() |> string } ]

/// The labelled items from play (#229) of a `play` set; an item with no label yet is not in it. None for other sets.
let playItems (directory: string) (set: string) =
    let half =
        match set with
        | "interpreter-play" -> Some "tune"
        | "interpreter-play-confirm" -> Some "confirm"
        | _ -> None

    half
    |> Option.map (fun half ->
        [ for item in PlayItems.items directory half do
              if item.label <> "" then
                  yield
                      { Fixture = item.fixture
                        Input = item.input
                        Label = item.label } ])

let labelClass (label: string) = label.Split(':')[0]

/// Some action rolls dice (a check, a contest or an attack), or a cast that code rolled a d20 for (#119: a spell attack
/// or a save; darts, healing and narrated spells roll none). A run with no cast scores as before.
let private anyRolls (actions: PlannedAction list) (results: RollResult list) =
    actions
    |> List.exists (fun action ->
        match action.Kind with
        | Rolls -> true
        | _ -> false)
    || actions |> List.exists _.Kind.IsCast
       && results
          |> List.exists (function
              | Attacked _
              | Checked _ -> true
              | _ -> false)

let private checkNames =
    function
    | SkillCheck skill -> [ string skill ]
    | AbilityCheck ability
    | SavingThrow ability -> [ string ability ]

let private usedChecks (action: PlannedAction) =
    match action.Kind with
    | Check(_, check, _, _, _) -> checkNames check
    | Contest(check, _, _) -> checkNames check
    | _ -> []

/// The rest kind a `rest:` label names.
[<return: Struct>]
let private (|RestWord|_|) =
    function
    | "long" -> ValueSome LongRest
    | "short" -> ValueSome ShortRest
    | _ -> ValueNone

/// The Interpreter or the rules refused some action.
let refused (actions: PlannedAction list) (results: RollResult list) =
    actions |> List.exists _.Kind.IsImpossible
    || results
       |> List.exists (function
           | Refused _ -> true
           | _ -> false)

let private attacked (target: string) (results: RollResult list) =
    results
    |> List.exists (function
        | Attacked(_, struck, _, _, _, _, _, _) -> Id.character struck = target
        | _ -> false)

/// The act went ahead and struck nobody (#314, a blow at a thing): nothing refused and no attack rolled. A check, or no
/// roll at all, is right.
let private played (actions: PlannedAction list) (results: RollResult list) =
    not (refused actions results) && not (results |> List.exists _.IsAttacked)

/// Some action uses this class feature, and code's refusal of it (`Mechanics.featureRefusal`) is not in the results.
let private featureUsed (key: string) (actions: PlannedAction list) (results: RollResult list) =
    match Features.tryUsable key with
    | None -> false
    | Some entry ->
        actions
        |> List.exists (fun action ->
            match action.Kind with
            | UseFeature(feature, _) -> Id.feature feature = key
            | _ -> false)
        && not (
            results
            |> List.exists (function
                | Refused(_, reason) -> reason.StartsWith(Mechanics.featureRefusal entry "")
                | _ -> false)
        )

/// A step code made a check to hit the first step's thing (#262, the THING answer).
let private atThing (action: PlannedAction) =
    match action.Kind with
    | Check(reason, _, _, _, _) -> reason = Chains.thingReason
    | _ -> false

/// The links of a saved or live trace; a run from before #262 has none.
let private linksOf (trace: InterpreterTrace) = trace.Links |> Option.defaultValue []

/// Score one interpretation, with the links between its steps (#262), against its label. Mechanics run too, so refusals by the rules count.
/// A no-roll item must also not be refused (8 Dec: a refusal has no roll, and used to score as right).
let scoreLinked (label: string) (links: LinkedStep list) (actions: PlannedAction list) (results: RollResult list) =
    let refused = refused actions results

    match label.Split(':') |> Array.toList with
    | [ "no-roll" ] -> not (anyRolls actions results) && not refused
    | [ "roll" ] -> anyRolls actions results
    | [ "rest" ] -> actions |> List.exists _.Kind.IsTakeRest
    // 8 Dec: the kind matters (a night's sleep as a short rest restores almost nothing), and mixed kinds on one
    // page are wrong because only the first rest is applied.
    | [ "rest"; RestWord wanted ] ->
        let rests =
            actions
            |> List.choose (fun action ->
                match action.Kind with
                | TakeRest kind -> Some kind
                | _ -> None)

        not rests.IsEmpty && rests |> List.forall ((=) wanted)
    | [ "no-rest" ] -> not (actions |> List.exists _.Kind.IsTakeRest) && not refused
    | [ "refuse" ] -> refused
    | [ "played" ] -> played actions results
    | [ "skill"; names ] ->
        let wanted = names.Split('|') |> Set.ofArray
        actions |> List.exists (fun action -> usedChecks action |> List.exists wanted.Contains)
    | [ "attack"; target ] -> attacked target results
    // #27: a class feature (`Features.usable`) is used and code did not refuse it; with `attack`, the member also
    // strikes that target ("flies into a rage and swings at the wolf").
    | [ "feature"; key ] -> featureUsed key actions results
    // A guard: the words hold a feature's name but ask for none ("lays her hands on the bridge rail").
    | [ "no-feature" ] -> not (actions |> List.exists _.Kind.IsUseFeature) && not refused
    | [ "feature"; key; "attack"; target ] -> featureUsed key actions results && attacked target results
    // #262: the plan's steps are linked as the label says. A strike at the thing (`aims`) is a step that needs the
    // first, whether the THING answer or the Interpreter made it a check.
    | [ "chain"; "helps" ] -> links |> List.exists _.Link.IsHelps && not refused
    | [ "chain"; ("needs" | "aims") ] -> links |> List.exists _.Link.IsNeeds && not refused
    | [ "no-chain" ] -> links.IsEmpty
    | _ -> failwith $"unknown label '{label}'"

/// `scoreLinked` for an interpretation with no links.
let score (label: string) (actions: PlannedAction list) (results: RollResult list) =
    scoreLinked label [] actions results

let run
    (verify: unit -> Threading.Tasks.Task<Result<unit, string>>)
    (engine: Shared.Engine)
    (items: Item list)
    (repeats: int)
    (log: string -> unit)
    =
    // Every item once per repeat, one at a time (one model), in the order of the set.
    TaskSeq.ofList
        [ for repeat in 1..repeats do
              for item in items -> repeat, item ]
    |> TaskSeq.mapAsync (fun (repeat, item) ->
        task {
            // Stop with a clear error if LM Studio reloaded the model with other settings since the last item.
            do! ModelGuard.ensure verify $"before item (repeat {repeat}): {item.Input}"
            let world = Fixtures.world item.Fixture
            let view = Interpret.view world (Fixtures.pages item.Fixture)
            let stopwatch = Diagnostics.Stopwatch.StartNew()

            // The actions, their rolls and the score; an error for a failed call, or anything thrown on the way.
            let! scored =
                task {
                    try
                        let! result, _, _ = Interpret.interpret engine world view item.Input CancellationToken.None

                        return
                            result
                            |> Result.map (fun (actions, trace) ->
                                let links = linksOf trace

                                let mechanics =
                                    Mechanics.runLinked None RulingAnswers.none links (Rng.seeded 11UL) world actions

                                let correct = scoreLinked item.Label links actions mechanics.Rolls
                                actions, mechanics.Rolls, correct, trace)
                    with error ->
                        return Error error.Message
                }

            let outcome =
                match scored with
                | Ok(actions, rolls, correct, trace) ->
                    { Item = item
                      Repeat = repeat
                      Actions = actions
                      Rolls = rolls
                      Correct = correct
                      Seconds = stopwatch.Elapsed.TotalSeconds
                      Error = None
                      Interpreted = Some trace }
                | Error error ->
                    { Item = item
                      Repeat = repeat
                      Actions = []
                      Rolls = []
                      Correct = false
                      Seconds = stopwatch.Elapsed.TotalSeconds
                      Error = Some error
                      Interpreted = None }

            log (sprintf "%s r%d %-8s %s" (if outcome.Correct then "ok  " else "MISS") repeat item.Label item.Input)
            return outcome
        })
    |> TaskSeq.toListAsync

/// Rates by label class and the two roll errors the advisor asked for separately.
let summarise (outcomes: Outcome list) =
    let correct (group: Outcome list) = Stats.ratio (group |> List.filter _.Correct |> List.length) group.Length

    let byClass =
        outcomes
        |> List.groupBy (fun outcome -> labelClass outcome.Item.Label)
        |> List.map (fun (labelClass, group) -> labelClass, correct group)

    // Answered items only, in all three rates (#237): an item with no answer rolled and refused nothing because nothing
    // came back, which is an error (counted under Errors), not a missed roll or a right answer.
    let rollish =
        outcomes
        |> List.filter (fun outcome ->
            outcome.Error.IsNone
            && [ "roll"; "skill"; "attack" ] |> List.contains (labelClass outcome.Item.Label))

    let missedRoll = rollish |> List.filter (fun outcome -> not (anyRolls outcome.Actions outcome.Rolls))

    let noRoll =
        outcomes |> List.filter (fun outcome -> outcome.Error.IsNone && outcome.Item.Label = "no-roll")

    let falseRoll = noRoll |> List.filter (fun outcome -> anyRolls outcome.Actions outcome.Rolls)

    let notRefuse =
        outcomes |> List.filter (fun outcome -> outcome.Error.IsNone && outcome.Item.Label <> "refuse")

    let falseRefusal = notRefuse |> List.filter (fun outcome -> refused outcome.Actions outcome.Rolls)

    // #28: answered refuse items that neither the Interpreter nor the rules refused. An item with no answer accepted
    // nothing: it counts under Errors only (as FightOrders.summarise).
    let answeredRefuse =
        outcomes |> List.filter (fun outcome -> outcome.Item.Label = "refuse" && outcome.Error.IsNone)

    let accepted = answeredRefuse |> List.filter (fun outcome -> not outcome.Correct)

    // Items whose answer changed between repeats. An item is its fixture, input and label: one input can be on two
    // fixtures with two labels (the features set's "Korga flies into a rage.", #213).
    let unstable =
        outcomes
        |> List.groupBy _.Item
        |> List.filter (fun (_, group) -> group |> List.map _.Correct |> List.distinct |> List.length > 1)
        |> List.length

    // #262: why chained lines miss, and links where there should be none. Answered items only, as above.
    let answered = outcomes |> List.filter _.Error.IsNone
    let links (outcome: Outcome) = outcome.Interpreted |> Option.map linksOf |> Option.defaultValue []
    let chained = answered |> List.filter (fun outcome -> labelClass outcome.Item.Label = "chain")
    let unsplit = chained |> List.filter (fun outcome -> (Chains.pairs outcome.Actions).IsEmpty)
    let unchained = answered |> List.filter (fun outcome -> labelClass outcome.Item.Label <> "chain")
    let falseLink = unchained |> List.filter (links >> List.isEmpty >> not)
    let falseThing = unchained |> List.filter (fun outcome -> outcome.Actions |> List.exists atThing)

    {| Accuracy = correct outcomes
       ByClass = byClass
       MissedRoll = Stats.ratio missedRoll.Length rollish.Length
       FalseRoll = Stats.ratio falseRoll.Length noRoll.Length
       FalseRefusal = Stats.ratio falseRefusal.Length notRefuse.Length
       ImpossibleAccepted = Stats.ratio accepted.Length answeredRefuse.Length
       Errors = outcomes |> List.filter _.Error.IsSome |> List.length
       UnstableItems = unstable
       Unsplit = Stats.ratio unsplit.Length chained.Length
       FalseLink = Stats.ratio falseLink.Length unchained.Length
       FalseThing = Stats.ratio falseThing.Length unchained.Length
       MedianSeconds = Stats.median (outcomes |> List.map _.Seconds) |}

/// The code checks that run on the Interpreter's answer and read only the player's words and the state, applied
/// again to a saved answer, in `Interpret.answerChecks` order: the spell checks, the feature check (#177), the jump
/// check (#129), the named-target check (#132, on the slice the run sent), and the object check where the live run
/// made no copy call (no ownership cue, so the copy was empty). `pages` are the fixture's pages, as the live run's view
/// reads them (#247). A run's answers are already after the checks of the
/// build that made it.
let recheck (pages: Page list) (world: World) (input: string) (actions: PlannedAction list) =
    Spellcasting.refuseUnknown world input actions
    |> Spellcasting.refuseMismatch world input
    |> ClassFeatures.refuseLacking world input
    |> Jumps.refuseBeyond world input
    |> (let view = Interpret.view world pages in Targets.refuseAbsent view.Seen.World view.Slice input)
    |> List.map (fun action ->
        if action.Kind.IsImpossible || Objects.mayCue input then
            action
        else
            match world.Characters.TryFind action.Actor with
            | Some actor ->
                match Objects.checkAction world actor input action None with
                | Some reason -> { action with Kind = Impossible reason }
                | None -> action
            | None -> action)

/// A saved run's outcomes rescored with this build's code checks (`recheck`) and rules (`Mechanics.runLinked`, same seed
/// as `run`), with no model calls. Outcomes with an error stay as they were.
let rescore (outcomes: Outcome list) =
    outcomes
    |> List.map (fun outcome ->
        match outcome.Error with
        | Some _ -> outcome
        | None ->
            let world = Fixtures.world outcome.Item.Fixture
            let actions = recheck (Fixtures.pages outcome.Item.Fixture) world outcome.Item.Input outcome.Actions
            let links = outcome.Interpreted |> Option.map linksOf |> Option.defaultValue []
            let rolls = (Mechanics.runLinked None RulingAnswers.none links (Rng.seeded 11UL) world actions).Rolls

            { outcome with
                Actions = actions
                Rolls = rolls
                Correct = scoreLinked outcome.Item.Label links actions rolls })
