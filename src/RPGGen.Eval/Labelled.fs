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

/// One action the no-magic question was asked about (#129, `labelled --magic`).
type MagicAsked =
    {
        /// The action's place in the answer (from 0).
        Action: int
        Intent: string
        /// The action's kind before the question, so a later threshold can be reread offline (a report, not a gate).
        Kind: ActionKind
        /// The YES/NO odds in each order (Prompts.yesNoOrders); None where there were none.
        Odds: Map<string, float> option list
        Refused: bool
    }

/// The no-magic question on one outcome (#129): the seconds it took and each action asked.
type MagicAnswers =
    { Seconds: float
      Asked: MagicAsked list }

type Outcome =
    {
        Item: Item
        Repeat: int
        Actions: PlannedAction list
        Rolls: RollResult list
        Correct: bool
        Seconds: float
        Error: string option
        /// The no-magic question's answers (#129); None when the run did not ask it (every run before 16 Dec).
        Magic: MagicAnswers option
    }

/// The set file (evals/labelled/<name>.json) for `--set`: none for the main set, `confirm` for the confirmation
/// set (docs/evals.md; only to confirm a change chosen on the main set), `owner` for the owner-guard items (8 Dec:
/// fresh, unseen items on whose thing a his/her/their names), `adversarial` for the rule-breaking set (#28). Anything
/// else is an error, never the main set.
let setName (set: string option) =
    match set with
    | None -> Ok "interpreter"
    | Some "confirm" -> Ok "interpreter-confirm"
    | Some "owner" -> Ok "interpreter-owner"
    | Some "adversarial" -> Ok "interpreter-adversarial"
    | Some "features" -> Ok "interpreter-features"
    | Some other ->
        Error $"unknown set '{other}' (use confirm, owner, adversarial or features, or no --set for the main set)"

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          { Fixture = entry.GetProperty("fixture").GetString() |> string
            Input = entry.GetProperty("input").GetString() |> string
            Label = entry.GetProperty("label").GetString() |> string } ]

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

/// Score one interpretation against its label. Mechanics run too, so refusals by the rules count.
/// A no-roll item must also not be refused (8 Dec: a refusal has no roll, and used to score as right).
let score (label: string) (actions: PlannedAction list) (results: RollResult list) =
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
    | _ -> failwith $"unknown label '{label}'"

/// What the no-magic question was asked and answered, from each action before and after it (Pipeline.noMagicCheck).
let magicAsked (answered: (PlannedAction * Map<string, float> option list option) list) (before: PlannedAction list) =
    List.zip before answered
    |> List.indexed
    |> List.choose (fun (index, (asked, (after, odds))) ->
        odds
        |> Option.map (fun odds ->
            { Action = index
              Intent = asked.Intent
              Kind = asked.Kind
              Odds = odds
              Refused = after.Kind.IsImpossible && not asked.Kind.IsImpossible }))

/// `magic`: ask the no-magic question (#129) after the Interpreter, as play does with `Engine.NoMagicQuestion` on
/// (it is the last step of `Pipeline.interpret`), and keep its odds in the outcome. The engine's own switch is
/// turned off here so the question is asked once.
let run
    (verify: unit -> Threading.Tasks.Task<Result<unit, string>>)
    (engine: Pipeline.Engine)
    (magic: bool)
    (items: Item list)
    (repeats: int)
    (log: string -> unit)
    =
    let engine = { engine with NoMagicQuestion = false }

    // Every item once per repeat, one at a time (one model), in the order of the set.
    TaskSeq.ofList
        [ for repeat in 1..repeats do
              for item in items -> repeat, item ]
    |> TaskSeq.mapAsync (fun (repeat, item) ->
        task {
            // Stop with a clear error if LM Studio reloaded the model with other settings since the last item.
            do! ModelGuard.ensure verify $"before item (repeat {repeat}): {item.Input}"
            let world = Fixtures.world item.Fixture
            let slice = Prompts.stateSlice world []
            let stopwatch = Diagnostics.Stopwatch.StartNew()

            // The actions, their rolls and the score; an error for a failed call, or anything thrown on the way.
            let! scored =
                task {
                    try
                        let! result, _, _ = Pipeline.interpret engine world slice item.Input CancellationToken.None

                        let! asked =
                            match result with
                            | Ok actions when magic ->
                                task {
                                    let clock = Diagnostics.Stopwatch.StartNew()

                                    let! answered =
                                        Pipeline.noMagicCheck
                                            (Pipeline.noMagicOdds engine)
                                            world
                                            item.Input
                                            actions
                                            CancellationToken.None

                                    return
                                        Ok(
                                            answered |> List.map fst,
                                            Some
                                                { Seconds = clock.Elapsed.TotalSeconds
                                                  Asked = magicAsked answered actions }
                                        )
                                }
                            | Ok actions -> Threading.Tasks.Task.FromResult(Ok(actions, None))
                            | Error error -> Threading.Tasks.Task.FromResult(Error error)

                        return
                            asked
                            |> Result.map (fun (actions, magicAnswers) ->
                                let mechanics = Mechanics.run (Rng.seeded 11UL) world actions
                                actions, mechanics.Rolls, score item.Label actions mechanics.Rolls, magicAnswers)
                    with error ->
                        return Error error.Message
                }

            let outcome =
                match scored with
                | Ok(actions, rolls, correct, magicAnswers) ->
                    { Item = item
                      Repeat = repeat
                      Actions = actions
                      Rolls = rolls
                      Correct = correct
                      Seconds = stopwatch.Elapsed.TotalSeconds
                      Error = None
                      Magic = magicAnswers }
                | Error error ->
                    { Item = item
                      Repeat = repeat
                      Actions = []
                      Rolls = []
                      Correct = false
                      Seconds = stopwatch.Elapsed.TotalSeconds
                      Error = Some error
                      Magic = None }

            log (sprintf "%s r%d %-8s %s" (if outcome.Correct then "ok  " else "MISS") repeat item.Label item.Input)
            return outcome
        })
    |> TaskSeq.toListAsync

/// The no-magic question's report (#129, docs/design/no-magic-question.md § 3): actions asked, those whose odds miss
/// the mass in some order (step 0), refusals on items labelled refuse and on the others (each listed, to be read).
/// None for a run that did not ask it.
let magicSummary (outcomes: Outcome list) =
    let asked =
        outcomes |> List.choose (fun outcome -> outcome.Magic |> Option.map (fun magic -> outcome, magic))

    if asked.IsEmpty then
        None
    else
        let asks =
            asked |> List.collect (fun (outcome, magic) -> magic.Asked |> List.map (fun ask -> outcome, ask))

        let lowMass =
            asks |> List.filter (fun (_, ask) -> (Odds.sharesInEveryOrder Mundane.words ask.Odds).IsNone)

        let refusedOn (wanted: bool) =
            asks
            |> List.filter (fun (outcome, ask) -> ask.Refused && (outcome.Item.Label = "refuse") = wanted)
            |> List.map (fun (outcome, ask) ->
                $"r{outcome.Repeat} {outcome.Item.Label}: {outcome.Item.Input} [{ask.Intent}]")

        Some
            {| Outcomes = asked.Length
               OutcomesAsked = asked |> List.filter (fun (_, magic) -> not magic.Asked.IsEmpty) |> List.length
               Asked = asks.Length
               SecondsPerAsk =
                Stats.median (
                    asked
                    |> List.filter (fun (_, magic) -> not magic.Asked.IsEmpty)
                    |> List.map (fun (_, magic) -> magic.Seconds / float magic.Asked.Length)
                )
               LowMass = Stats.ratio lowMass.Length asks.Length
               RefusedOnRefuse = refusedOn true
               RefusedOnOthers = refusedOn false |}

/// Rates by label class and the two roll errors the advisor asked for separately.
let summarise (outcomes: Outcome list) =
    let correct (group: Outcome list) = Stats.ratio (group |> List.filter _.Correct |> List.length) group.Length

    let byClass =
        outcomes
        |> List.groupBy (fun outcome -> labelClass outcome.Item.Label)
        |> List.map (fun (labelClass, group) -> labelClass, correct group)

    let rollish =
        outcomes
        |> List.filter (fun outcome -> [ "roll"; "skill"; "attack" ] |> List.contains (labelClass outcome.Item.Label))

    let missedRoll = rollish |> List.filter (fun outcome -> not (anyRolls outcome.Actions outcome.Rolls))
    let noRoll = outcomes |> List.filter (fun outcome -> outcome.Item.Label = "no-roll")
    let falseRoll = noRoll |> List.filter (fun outcome -> anyRolls outcome.Actions outcome.Rolls)
    let notRefuse = outcomes |> List.filter (fun outcome -> outcome.Item.Label <> "refuse")
    let falseRefusal = notRefuse |> List.filter (fun outcome -> refused outcome.Actions outcome.Rolls)

    // #28: answered refuse items that neither the Interpreter nor the rules refused. An item with no answer accepted
    // nothing: it counts under Errors only (as FightOrders.summarise).
    let answeredRefuse =
        outcomes |> List.filter (fun outcome -> outcome.Item.Label = "refuse" && outcome.Error.IsNone)

    let accepted = answeredRefuse |> List.filter (fun outcome -> not outcome.Correct)

    // Items whose answer changed between repeats.
    let unstable =
        outcomes
        |> List.groupBy _.Item.Input
        |> List.filter (fun (_, group) -> group |> List.map _.Correct |> List.distinct |> List.length > 1)
        |> List.length

    {| Accuracy = correct outcomes
       ByClass = byClass
       MissedRoll = Stats.ratio missedRoll.Length rollish.Length
       FalseRoll = Stats.ratio falseRoll.Length noRoll.Length
       FalseRefusal = Stats.ratio falseRefusal.Length notRefuse.Length
       ImpossibleAccepted = Stats.ratio accepted.Length answeredRefuse.Length
       Errors = outcomes |> List.filter _.Error.IsSome |> List.length
       UnstableItems = unstable
       MedianSeconds = Stats.median (outcomes |> List.map _.Seconds) |}

/// The code checks that run on the Interpreter's answer and read only the player's words and the state, applied
/// again to a saved answer: the spell check, the jump check (#129), the named-target check (#132, on the slice the run sent), and the object
/// check where the live run made no copy call (no ownership cue, so the copy was empty). A run's answers are already
/// after the checks of the build that made it.
let recheck (world: World) (input: string) (actions: PlannedAction list) =
    Spellcasting.refuseUnknown world input actions
    |> Spellcasting.refuseMismatch world input
    |> Jumps.refuseBeyond world input
    |> Targets.refuseAbsent world (Prompts.stateSlice world []) input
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

/// A saved run's outcomes rescored with this build's code checks (`recheck`) and rules (`Mechanics.run`, same seed
/// as `run`), with no model calls. Outcomes with an error stay as they were.
let rescore (outcomes: Outcome list) =
    outcomes
    |> List.map (fun outcome ->
        match outcome.Error with
        | Some _ -> outcome
        | None ->
            let world = Fixtures.world outcome.Item.Fixture
            let actions = recheck world outcome.Item.Input outcome.Actions
            let rolls = (Mechanics.run (Rng.seeded 11UL) world actions).Rolls

            { outcome with
                Actions = actions
                Rolls = rolls
                Correct = score outcome.Item.Label actions rolls })
