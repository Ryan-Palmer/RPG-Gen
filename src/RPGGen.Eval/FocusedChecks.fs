/// Spike #178 (docs/design/focused-checks.md): focused questions decide each check instead of the Interpreter's own
/// fields. For every action the Interpreter returns as a skill or ability check or as NoRoll: the roll question (ROLL
/// or NO, odds in both orders, as play asks it for Easy checks); then, if it rolls, the skill question (an enum of the
/// skills and abilities), the target question (#135, `Pipeline.askTarget`) and the DC (a stored one for that thing
/// and skill, else the DC question, an enum of the ladder's rungs). The Interpreter keeps the split, the actor and
/// every other kind. An eval path only: play is unchanged.
///
/// Three arms are scored on one Interpreter answer per item (paired): `interp` (the Interpreter's own fields),
/// `play` (today: the target question, stored DCs and the roll question for Easy checks) and `focused`. Each arm is
/// written as a labelled run (`outcomes.jsonl`, `summary.json`), so `compare` works on it item by item.
module RPGGen.Eval.FocusedChecks

open System
open System.IO
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

/// The skill question's choices: the 18 skills, then the 6 abilities for a raw check. No saving throw: a save
/// resists something that happens to the character, and the Interpreter keeps it.
[<RequireQualifiedAccess>]
type CheckChoice =
    | Acrobatics
    | AnimalHandling
    | Arcana
    | Athletics
    | Deception
    | History
    | Insight
    | Intimidation
    | Investigation
    | Medicine
    | Nature
    | Perception
    | Performance
    | Persuasion
    | Religion
    | SleightOfHand
    | Stealth
    | Survival
    | Strength
    | Dexterity
    | Constitution
    | Intelligence
    | Wisdom
    | Charisma

/// The skill question's answer: one field, one choice, no reason.
type SkillReply = { Check: CheckChoice }

/// The DC question's answer: one rung of the ladder the Interpreter uses (`Difficulty`), no reason.
type DcReply = { Difficulty: Difficulty }

let toCheck (choice: CheckChoice) =
    match choice with
    | CheckChoice.Acrobatics -> SkillCheck Acrobatics
    | CheckChoice.AnimalHandling -> SkillCheck AnimalHandling
    | CheckChoice.Arcana -> SkillCheck Arcana
    | CheckChoice.Athletics -> SkillCheck Athletics
    | CheckChoice.Deception -> SkillCheck Deception
    | CheckChoice.History -> SkillCheck History
    | CheckChoice.Insight -> SkillCheck Insight
    | CheckChoice.Intimidation -> SkillCheck Intimidation
    | CheckChoice.Investigation -> SkillCheck Investigation
    | CheckChoice.Medicine -> SkillCheck Medicine
    | CheckChoice.Nature -> SkillCheck Nature
    | CheckChoice.Perception -> SkillCheck Perception
    | CheckChoice.Performance -> SkillCheck Performance
    | CheckChoice.Persuasion -> SkillCheck Persuasion
    | CheckChoice.Religion -> SkillCheck Religion
    | CheckChoice.SleightOfHand -> SkillCheck SleightOfHand
    | CheckChoice.Stealth -> SkillCheck Stealth
    | CheckChoice.Survival -> SkillCheck Survival
    | CheckChoice.Strength -> AbilityCheck Strength
    | CheckChoice.Dexterity -> AbilityCheck Dexterity
    | CheckChoice.Constitution -> AbilityCheck Constitution
    | CheckChoice.Intelligence -> AbilityCheck Intelligence
    | CheckChoice.Wisdom -> AbilityCheck Wisdom
    | CheckChoice.Charisma -> AbilityCheck Charisma

// ---------- Prompts (the spike's own; one wording, written before any run) ----------

/// The skill question. The coverage lines are the Interpreter's (`Prompts.interpreter`), without the saving throw.
let skillRule =
    """You help run a D&D 5e storybook game. A character is trying something that needs an ability check. Choose the
one skill the check uses, or a raw ability when no skill fits.
What each check covers (SRD):
  Athletics: climbing, swimming, jumping, grappling, shoving. Acrobatics: balance, tumbling, slipping free.
  SleightOfHand: fine handiwork such as lockwork, disarming small traps, palming, picking pockets.
  Stealth: moving or hiding unseen. Perception: noticing with the senses. Investigation: searching and
  deducing from clues. Insight: reading intentions. Persuasion, Deception, Intimidation: influencing someone
  who resists. Survival: tracking, foraging, finding the way. History, Arcana, Religion, Nature: recalling
  knowledge. AnimalHandling: calming or directing beasts. Medicine: tending the hurt or diagnosing.
  Strength: raw force such as bursting, lifting or prying. The other abilities: a raw check no skill covers."""

/// The DC question. The ladder and its numbers are the Interpreter's (`Prompts.interpreter`).
let dcRule =
    """You help run a D&D 5e storybook game. A character is making an ability check. Set how hard the task is, as
the rules do: VeryEasy 5, Easy 10, Medium 15, Hard 20, VeryHard 25, NearlyImpossible 30. Most tasks are Easy to
Hard. Judge the task and its circumstances, not how good the character is at it."""

let private nameOf (world: World) (actor: CharacterId) =
    world.Characters.TryFind actor |> Option.map _.Name |> Option.defaultValue (Id.character actor)

let checkName (check: CheckKind) =
    match check with
    | SkillCheck skill -> string skill
    | AbilityCheck ability
    | SavingThrow ability -> string ability

let skillUser (world: World) (input: string) (action: PlannedAction) =
    $"THE PLAYER WRITES:\n{input}\n\nTHE ACTION:\n{nameOf world action.Actor}: {action.Intent}\n\nWhich skill or ability does the check use?"

/// `against`: the label of the thing or way the check is made against (`Obstacles.Candidate.Label`), if any.
let dcUser (world: World) (input: string) (action: PlannedAction) (check: CheckKind) (against: string option) =
    let thing =
        match against with
        | Some label -> $"\n\nMADE AGAINST:\n{label}"
        | None -> ""

    $"THE PLAYER WRITES:\n{input}\n\nTHE CHECK:\n{nameOf world action.Actor}: {action.Intent} ({checkName check} check){thing}\n\nHow hard is it?"

// ---------- The decision (pure) ----------

/// The roll question's odds in one option order.
type Odds = { Roll: float; No: float }

/// The actions the focused questions decide: a skill or ability check (not the dying's Medicine check, which is
/// code's), or NoRoll. Every other kind (a save, a contest, an attack, a cast, a feature, a rest, a refusal) stays.
let isOpen (world: World) (action: PlannedAction) =
    match action.Kind with
    | _ when Mechanics.stabilising world action -> false
    | AbilityOrSkillCheck _
    | NoRoll _ -> true
    | _ -> false

/// The roll rule, written before any run: ROLL unless every order gives NO at least `threshold` (play's rule for Easy
/// checks, `Mechanics.settleByOdds`: normalised over ROLL and NO, which must hold half the mass). Missing odds roll.
let rollsAt (threshold: float) (odds: Odds option list) =
    let noRoll =
        odds
        |> List.map (
            Option.bind (fun odds ->
                let mass = odds.Roll + odds.No
                if mass < 0.5 then None else Some(odds.No / mass))
        )

    not (
        not noRoll.IsEmpty
        && noRoll
           |> List.forall (function
               | Some probability -> probability >= threshold
               | None -> false)
    )

/// The pre-registered threshold: play's.
let threshold = Mechanics.rollCheckThreshold

/// The lowest p(NO) over the orders, for the reason line and the slices (None when an order has no odds).
let lowestNo (odds: Odds option list) =
    let each =
        odds
        |> List.map (
            Option.map (fun odds -> if odds.Roll + odds.No > 0.0 then odds.No / (odds.Roll + odds.No) else 0.0)
        )

    if each.IsEmpty || each |> List.exists Option.isNone then
        None
    else
        Some(each |> List.choose id |> List.min)

/// The DC that stands for a check of this kind against this thing (#135, `Obstacles.holdsDc`), if one does: then the
/// DC question is not asked.
let heldDc (world: World) (actor: CharacterId) (check: CheckKind) (against: ObstacleId option) =
    let probe =
        { Actor = actor
          Intent = ""
          Kind = Check("", check, Medium, Normal, against) }

    if Obstacles.holdsDc world probe then
        Some(fst (Obstacles.rolling world check Medium against))
    else
        None

/// What the focused questions answered for one action. Every question is asked for an open action whatever the roll
/// answer (so another threshold can be read offline); `flowCalls` counts only those the flow would make.
type Asked =
    {
        Open: bool
        RollOdds: Odds option list
        /// The skill question's answer; None when it failed or was not asked.
        Check: CheckKind option
        /// The target question's answer (#135); None for none, a failure, or nothing here to offer.
        Against: ObstacleId option
        TargetAsked: bool
        /// The DC that stood for the thing and skill, when one did (then the DC question is not asked).
        HeldDc: Difficulty option
        /// The DC question's answer; None when not asked or failed.
        AskedDc: Difficulty option
        RollSeconds: float
        SkillSeconds: float
        TargetSeconds: float
        DcSeconds: float
        Errors: string list
    }

let notAsked =
    { Open = false
      RollOdds = []
      Check = None
      Against = None
      TargetAsked = false
      HeldDc = None
      AskedDc = None
      RollSeconds = 0.0
      SkillSeconds = 0.0
      TargetSeconds = 0.0
      DcSeconds = 0.0
      Errors = [] }

/// One action decided by the focused answers at `threshold` (before `Obstacles.settle` and `settleTrivial`, which
/// `focusedActions` runs over the page as play does). Not open: as the Interpreter gave it. NO: NoRoll (an
/// Interpreter NoRoll stays as it was). ROLL: a check with the asked skill, the thing, and the held or asked DC; the
/// advantage is the Interpreter's when it gave a check. A missing skill or DC falls back to the Interpreter's check;
/// with none to fall back on, the action stays as it was.
let decide (threshold: float) (action: PlannedAction) (asked: Asked) =
    if not asked.Open then
        action
    elif not (rollsAt threshold asked.RollOdds) then
        match action.Kind with
        | NoRoll _ -> action
        | Check(reason, _, _, _, _) ->
            let lowest = lowestNo asked.RollOdds |> Option.defaultValue 0.0

            { action with
                Kind = NoRoll $"ordinary, no roll needed (focused, p {lowest:F2}; {reason})" }
        | _ -> action
    else
        let interpreted =
            match action.Kind with
            | Check(reason, check, difficulty, advantage, _) -> Some(reason, check, difficulty, advantage)
            | _ -> None

        let check = asked.Check |> Option.orElse (interpreted |> Option.map (fun (_, check, _, _) -> check))

        let difficulty =
            asked.HeldDc
            |> Option.orElse asked.AskedDc
            |> Option.orElse (interpreted |> Option.map (fun (_, _, difficulty, _) -> difficulty))

        let reason, advantage =
            interpreted
            |> Option.map (fun (reason, _, _, advantage) -> reason, advantage)
            |> Option.defaultValue (action.Intent, Normal)

        match check, difficulty with
        | Some check, Some difficulty ->
            { action with
                Kind = Check(reason, check, difficulty, advantage, asked.Against) }
        | _ -> action

/// The focused arm's page: each action decided, then stored DCs and same-page DCs (`Obstacles.settle`), very easy
/// checks (`Mechanics.settleTrivial`) and the rest verdict (`Mechanics.settleRest`), as play does.
let focusedActions
    (threshold: float)
    (world: World)
    (rest: RestKind option)
    (objected: PlannedAction list)
    (asked: Asked list)
    =
    let decided = List.map2 (decide threshold) objected asked
    let settled, _, _ = Obstacles.settle world decided
    settled |> List.map (Mechanics.settleTrivial world) |> Mechanics.settleRest world rest |> fst

/// The calls the flow makes for one action at `threshold`, and their seconds: the roll question's two orders for an
/// open action; then, if it rolls, the skill question, the target question when there is something here, and the DC
/// question when no DC stands.
let flowCost (threshold: float) (asked: Asked) =
    if not asked.Open then
        0, 0.0
    elif not (rollsAt threshold asked.RollOdds) then
        2, asked.RollSeconds
    else
        let dcAsked = asked.HeldDc.IsNone

        2 + 1 + (if asked.TargetAsked then 1 else 0) + (if dcAsked then 1 else 0),
        asked.RollSeconds
        + asked.SkillSeconds
        + asked.TargetSeconds
        + (if dcAsked then asked.DcSeconds else 0.0)

// ---------- One item ----------

/// One item's answers, saved per line in `focused.jsonl`: enough to rebuild all three arms offline at any threshold.
type ItemRecord =
    {
        Item: Labelled.Item
        Repeat: int
        Error: string option
        InterpreterSeconds: float
        /// The Interpreter's answer after code's checks and the object check (shared by every arm).
        Objected: PlannedAction list
        /// The rest question's verdict (shared by every arm).
        Rest: RestKind option
        /// The object and rest questions' seconds (shared by every arm).
        SharedSeconds: float
        /// Today's check step on `Objected` (the target question, stored DCs, very easy checks, the Easy roll
        /// question), before the rest verdict.
        Play: PlannedAction list
        PlayCalls: int
        PlaySeconds: float
        /// One per action of `Objected`, in order.
        Asked: Asked list
    }

/// The skill and DC agents (temperature 0, as the target question).
type Agents = { Skill: Llm.Agent; Dc: Llm.Agent }

let agents (engine: Pipeline.Engine) =
    let client = Llm.chatClient engine.Http engine.Settings

    { Skill = Llm.agent client "focusskill" skillRule 0.0f
      Dc = Llm.agent client "focusdc" dcRule 0.0f }

let private skillSchema = Schema.forType<SkillReply> Schema.Ids.Empty
let private dcSchema = Schema.forType<DcReply> Schema.Ids.Empty

/// Every focused question for one action (none for an action that is not open).
let askAction
    (engine: Pipeline.Engine)
    (agents: Agents)
    (world: World)
    (input: string)
    (count: int)
    (action: PlannedAction)
    (ct: CancellationToken)
    =
    task {
        if not (isOpen world action) then
            return notAsked
        else
            let text = if count = 1 then input else action.Intent
            let! pairs, rollCalls = Pipeline.askRoll engine text ct
            let rollOdds = pairs |> List.map (Option.map (fun (roll, no) -> { Roll = roll; No = no }))
            let rollErrors = if pairs |> List.exists Option.isNone then [ "roll: no odds" ] else []

            let! skillResult, _, skillCall =
                Llm.runJson<SkillReply> agents.Skill "SkillReply" skillSchema (skillUser world input action) ct

            let check, skillErrors =
                match skillResult with
                | Ok reply -> Some(toCheck reply.Check), []
                | Error error -> None, [ $"skill: {error}" ]

            let advantage =
                match action.Kind with
                | Check(_, _, _, advantage, _) -> advantage
                | _ -> Normal

            let! against, targetCall =
                match check with
                | Some check ->
                    task {
                        let probe =
                            { action with
                                Kind = Check(action.Intent, check, Medium, advantage, None) }

                        let! targeted, call = Pipeline.askTarget engine world input probe ct

                        return
                            (match targeted.Kind with
                             | Check(_, _, _, _, against) -> against
                             | _ -> None),
                            call
                    }
                | None -> Threading.Tasks.Task.FromResult(None, None)

            let held = check |> Option.bind (fun check -> heldDc world action.Actor check against)

            let! askedDc, dcCall, dcErrors =
                match check, held with
                | Some check, None ->
                    task {
                        let label =
                            against
                            |> Option.bind (fun id ->
                                Obstacles.here world |> List.tryFind (fun candidate -> candidate.Id = id))
                            |> Option.map _.Label

                        let! result, _, call =
                            Llm.runJson<DcReply> agents.Dc "DcReply" dcSchema (dcUser world input action check label) ct

                        return
                            (match result with
                             | Ok reply -> Some reply.Difficulty, Some call, []
                             | Error error -> None, Some call, [ $"dc: {error}" ])
                    }
                | _ -> Threading.Tasks.Task.FromResult(None, None, [])

            let seconds (call: Llm.CallRecord option) = call |> Option.map _.Seconds |> Option.defaultValue 0.0

            return
                { Open = true
                  RollOdds = rollOdds
                  Check = check
                  Against = against
                  TargetAsked = targetCall.IsSome
                  HeldDc = held
                  AskedDc = askedDc
                  RollSeconds = rollCalls |> List.sumBy _.Seconds
                  SkillSeconds = skillCall.Seconds
                  TargetSeconds = seconds targetCall
                  DcSeconds = seconds dcCall
                  Errors = rollErrors @ skillErrors @ dcErrors }
    }

/// One item: the Interpreter once, the shared object and rest questions, today's check step, then every focused
/// question. Errors thrown on the way are the item's error.
let runItem (engine: Pipeline.Engine) (agents: Agents) (item: Labelled.Item) (repeat: int) (ct: CancellationToken) =
    task {
        let world = Fixtures.world item.Fixture
        let slice = Prompts.stateSlice world []

        let failed error seconds =
            { Item = item
              Repeat = repeat
              Error = Some error
              InterpreterSeconds = seconds
              Objected = []
              Rest = None
              SharedSeconds = 0.0
              Play = []
              PlayCalls = 0
              PlaySeconds = 0.0
              Asked = [] }

        try
            let! answer, call = Pipeline.interpretAnswer engine world slice item.Input ct

            match answer with
            | Error error -> return failed error call.Seconds
            | Ok interpreted ->
                // Shared by every arm: the object check does not read the check fields (only an Attack's), and the
                // rest question reads only the player's words.
                let! objected, objectCalls = Pipeline.checkObjects engine world item.Input interpreted ct
                let! rest, restCalls = Pipeline.askRest engine item.Input ct
                // Today's check step, in play's order.
                let! settled, targetCalls, _, _ = Pipeline.settleChecks engine world item.Input objected ct
                let! play, rollCalls = Pipeline.rollChecks engine world item.Input settled ct

                let! asked =
                    objected
                    |> TaskSeq.ofList
                    |> TaskSeq.mapAsync (fun action ->
                        askAction engine agents world item.Input objected.Length action ct)
                    |> TaskSeq.toListAsync

                return
                    { Item = item
                      Repeat = repeat
                      Error = None
                      InterpreterSeconds = call.Seconds
                      Objected = objected
                      Rest = rest
                      SharedSeconds = (objectCalls @ restCalls) |> List.sumBy _.Seconds
                      Play = play
                      PlayCalls = (targetCalls @ rollCalls).Length
                      PlaySeconds = (targetCalls @ rollCalls) |> List.sumBy _.Seconds
                      Asked = asked }
        with error ->
            return failed error.Message 0.0
    }

// ---------- Arms and the report (pure; live or from a saved focused.jsonl) ----------

type Arm =
    | Interp
    | Play
    | Focused

let armName =
    function
    | Interp -> "interp"
    | Play -> "play"
    | Focused -> "focused"

/// An arm's actions for a record: `Interp` reads the Interpreter's fields (very easy checks need no roll, as code
/// always reads them); `Play` is today's; `Focused` the focused answers at `threshold`.
let armActions (threshold: float) (arm: Arm) (record: ItemRecord) =
    let world = Fixtures.world record.Item.Fixture

    match arm with
    | Interp ->
        record.Objected
        |> List.map (Mechanics.settleTrivial world)
        |> Mechanics.settleRest world record.Rest
        |> fst
    | Play -> record.Play |> Mechanics.settleRest world record.Rest |> fst
    | Focused -> focusedActions threshold world record.Rest record.Objected record.Asked

/// The arm's check-step calls and seconds for a record.
let armCost (threshold: float) (arm: Arm) (record: ItemRecord) =
    match arm with
    | Interp -> 0, 0.0
    | Play -> record.PlayCalls, record.PlaySeconds
    | Focused ->
        record.Asked
        |> List.map (flowCost threshold)
        |> List.fold (fun (calls, seconds) (more, longer) -> calls + more, seconds + longer) (0, 0.0)

/// A record as a labelled outcome of one arm, scored as `Labelled.run` scores (same rules, same seed).
let outcome (threshold: float) (arm: Arm) (record: ItemRecord) : Labelled.Outcome =
    match record.Error with
    | Some error ->
        { Item = record.Item
          Repeat = record.Repeat
          Actions = []
          Rolls = []
          Correct = false
          Seconds = record.InterpreterSeconds
          Error = Some error }
    | None ->
        let world = Fixtures.world record.Item.Fixture
        let actions = armActions threshold arm record
        let rolls = (Mechanics.run (Rng.seeded 11UL) world actions).Rolls

        { Item = record.Item
          Repeat = record.Repeat
          Actions = actions
          Rolls = rolls
          Correct = Labelled.score record.Item.Label actions rolls
          Seconds = record.InterpreterSeconds + record.SharedSeconds + snd (armCost threshold arm record)
          Error = None }

/// Right by item: right in more than half of its repeats (the house rule: 2 of 3).
let byItem (outcomes: Labelled.Outcome list) =
    outcomes
    |> List.groupBy (fun outcome -> outcome.Item.Input)
    |> List.map (fun (_, group) ->
        let right = group |> List.filter _.Correct |> List.length
        group.Head.Item, right * 2 > group.Length)

/// Items right per label class: (class, right, items).
let classTally (outcomes: Labelled.Outcome list) =
    byItem outcomes
    |> List.groupBy (fun (item, _) -> Labelled.labelClass item.Label)
    |> List.map (fun (labelClass, items) -> labelClass, items |> List.filter snd |> List.length, items.Length)
    |> List.sortBy (fun (labelClass, _, _) -> labelClass)

/// Items one arm gets right and the other wrong, by class: (class, gained, lost) of `next` against `base'`.
let flips (base': Labelled.Outcome list) (next: Labelled.Outcome list) =
    let before = byItem base' |> Map.ofList
    let after = byItem next |> Map.ofList

    after
    |> Map.toList
    |> List.choose (fun (item, right) -> before.TryFind item |> Option.map (fun was -> item, was, right))
    |> List.groupBy (fun (item, _, _) -> Labelled.labelClass item.Label)
    |> List.map (fun (labelClass, items) ->
        labelClass,
        items |> List.filter (fun (_, was, right) -> not was && right) |> List.length,
        items |> List.filter (fun (_, was, right) -> was && not right) |> List.length)
    |> List.sortBy (fun (labelClass, _, _) -> labelClass)

let private rungs = [ VeryEasy; Easy; Medium; Hard; VeryHard; NearlyImpossible ]
let private rung (difficulty: Difficulty) = List.findIndex ((=) difficulty) rungs

/// A rolled skill or ability check's (check, difficulty), if the action is one.
let private rolledCheck (action: PlannedAction) =
    match action.Kind with
    | AbilityOrSkillCheck(_, check, difficulty) -> Some(check, difficulty)
    | _ -> None

/// The open actions of the answered records, with their Interpreter and focused versions side by side.
let private openPairs (threshold: float) (records: ItemRecord list) =
    records
    |> List.filter _.Error.IsNone
    |> List.collect (fun record ->
        let world = Fixtures.world record.Item.Fixture
        let interp = record.Objected |> List.map (Mechanics.settleTrivial world)
        let focused = focusedActions threshold world None record.Objected record.Asked

        List.zip3 record.Asked interp focused
        |> List.filter (fun (asked, _, _) -> asked.Open)
        |> List.map (fun (asked, interp, focused) -> record, asked, interp, focused))

/// The agreement between the Interpreter's fields and the focused answers on the open actions, the DCs' stability
/// over repeats, the target fill, the slices and the cost. No DC ground truth: DC lines are agreement, not accuracy.
let agreement (threshold: float) (records: ItemRecord list) =
    let pairs = openPairs threshold records

    let bothRolled =
        pairs
        |> List.choose (fun (_, _, interp, focused) ->
            match rolledCheck interp, rolledCheck focused with
            | Some interp, Some focused -> Some(interp, focused)
            | _ -> None)

    let rollAgree =
        pairs
        |> List.filter (fun (_, _, interp, focused) -> (rolledCheck interp).IsSome = (rolledCheck focused).IsSome)

    let interpOnly =
        pairs
        |> List.filter (fun (_, _, interp, focused) -> (rolledCheck interp).IsSome && (rolledCheck focused).IsNone)

    let focusedOnly =
        pairs
        |> List.filter (fun (_, _, interp, focused) -> (rolledCheck interp).IsNone && (rolledCheck focused).IsSome)

    let dcPairs = bothRolled |> List.map (fun ((_, interp), (_, focused)) -> rung interp, rung focused)

    // The DC confusion matrix, a line per Interpreter rung: the counts by focused rung, VeryEasy to NearlyImpossible.
    let matrix =
        rungs
        |> List.map (fun row ->
            let counts =
                rungs
                |> List.map (fun column ->
                    dcPairs
                    |> List.filter (fun (interp, focused) -> interp = rung row && focused = rung column)
                    |> List.length
                    |> string)

            $"""{row}: {String.Join(" ", counts)}""")

    // Stability: items whose rolled checks' DCs are the same in every repeat, among items with more than one answered
    // repeat and a rolled check in at least one, for each side (each side has its own count of such items).
    let stable (side: PlannedAction -> PlannedAction -> PlannedAction) =
        pairs
        |> List.groupBy (fun (record, _, _, _) -> record.Item.Input)
        |> List.map (fun (_, group) ->
            group
            |> List.groupBy (fun (record, _, _, _) -> record.Repeat)
            |> List.map (fun (_, actions) ->
                actions
                |> List.choose (fun (_, _, interp, focused) -> rolledCheck (side interp focused) |> Option.map snd)))
        |> List.filter (fun repeats -> repeats.Length > 1 && repeats |> List.exists (List.isEmpty >> not))
        |> fun items ->
            items |> List.filter (fun repeats -> List.distinct repeats |> List.length = 1) |> List.length, items.Length

    let interpStable, interpItems = stable (fun interp _ -> interp)
    let focusedStable, focusedItems = stable (fun _ focused -> focused)

    let targetOffered = pairs |> List.filter (fun (_, asked, _, _) -> asked.TargetAsked)
    let targetFilled = targetOffered |> List.filter (fun (_, asked, _, _) -> asked.Against.IsSome)

    // The slices play never asks about: the Interpreter's Stealth checks, and its Medium-or-harder checks.
    let slice (test: CheckKind * Difficulty -> bool) =
        let inSlice = pairs |> List.filter (fun (_, _, interp, _) -> rolledCheck interp |> Option.exists test)
        let dropped = inSlice |> List.filter (fun (_, _, _, focused) -> (rolledCheck focused).IsNone)
        dropped.Length, inSlice.Length

    let open' = pairs.Length
    let answered = records |> List.filter _.Error.IsNone

    let perOpen (arm: Arm) =
        let calls = answered |> List.sumBy (fun record -> fst (armCost threshold arm record))
        if open' = 0 then 0.0 else float calls / float open'

    let checkSeconds (arm: Arm) = Stats.median (answered |> List.map (fun record -> snd (armCost threshold arm record)))

    {| Threshold = threshold
       OpenActions = open'
       RollAgreement = Stats.ratio rollAgree.Length open'
       InterpreterRollsFocusedNot = interpOnly.Length
       FocusedRollsInterpreterNot = focusedOnly.Length
       SkillAgreement =
        Stats.ratio
            (bothRolled |> List.filter (fun ((interp, _), (focused, _)) -> interp = focused) |> List.length)
            bothRolled.Length
       DcExact =
        Stats.ratio (dcPairs |> List.filter (fun (interp, focused) -> interp = focused) |> List.length) dcPairs.Length
       DcWithinOne =
        Stats.ratio
            (dcPairs |> List.filter (fun (interp, focused) -> abs (interp - focused) <= 1) |> List.length)
            dcPairs.Length
       DcMeanShift =
        if dcPairs.IsEmpty then
            0.0
        else
            dcPairs |> List.averageBy (fun (interp, focused) -> float (focused - interp))
       DcMatrix = matrix
       DcStableInterp = Stats.ratio interpStable interpItems
       DcStableFocused = Stats.ratio focusedStable focusedItems
       TargetFill = Stats.ratio targetFilled.Length targetOffered.Length
       StealthDropped = slice (fun (check, _) -> check = SkillCheck Stealth)
       MediumPlusDropped = slice (fun (_, difficulty) -> rung difficulty >= rung Medium)
       CallsPerOpenAction =
        {| Play = perOpen Play
           Focused = perOpen Focused |}
       MedianCheckSeconds =
        {| Play = checkSeconds Play
           Focused = checkSeconds Focused |}
       FocusedErrors = answered |> List.sumBy (fun record -> record.Asked |> List.sumBy _.Errors.Length) |}

let loadRecords (path: string) =
    File.ReadLines path
    |> Seq.filter (String.IsNullOrWhiteSpace >> not)
    |> Seq.map (fun line ->
        match Json.deserialize<ItemRecord> line with
        | Ok record -> record
        | Error error -> failwith $"{path}: {error}")
    |> Seq.toList
