/// Chained checks (#262, docs/design/chained-checks.md): a step of the party's plan that depends on an earlier step's
/// roll in the same turn. The model picks the link from a fixed set (`SideQuestions.askLinks`); this module says which
/// pairs of steps may have one, and what the earlier roll does to the later one.
module RPGGen.Core.Chains

/// A roll missed by this much or less nearly worked: the SRD marks a bad failure at 5 or more.
let nearMargin = 4

/// A step that may be in a link: an ability or skill check, a contest or an attack. Not a saving throw, which resists
/// something and is no step of a plan.
let private isStep (kind: ActionKind) =
    match kind with
    | AbilityOrSkillCheck _
    | Contest _
    | Attack _ -> true
    | _ -> false

/// The pairs the link question asks about: each step with the step just before it (their places in the list).
let pairs (actions: PlannedAction list) =
    actions
    |> List.indexed
    |> List.filter (fun (_, action) -> isStep action.Kind)
    |> List.pairwise
    |> List.map (fun ((earlier, _), (later, _)) -> earlier, later)

/// The reason on a check that `atThing` made, so a reader can tell it from the Interpreter's own.
let thingReason = "hitting the thing"

/// The strike at the thing an earlier step threw or dropped (the THING answer): a check to hit it, not an attack on
/// whomever the id enum forced. Dexterity with a ranged weapon, Strength with any other. Easy: the SRD gives glass AC 13,
/// and an attack roll would add the proficiency bonus that a check leaves out.
let atThing (world: World) (action: PlannedAction) =
    match action.Kind, world.Characters.TryFind action.Actor with
    | Attack(_, weapon), Some actor ->
        let ability = if (Sheet.attackWith world actor weapon).Ranged then Dexterity else Strength

        { action with
            Kind = Check(thingReason, AbilityCheck ability, Easy, Normal, None) }
    | _ -> action

/// How a step went, from the rolls it made; None when it needed no roll.
let outcomeOf (rolls: RollResult list) =
    let missedBy margin = if margin <= nearMargin then StepOutcome.NearlyWorked else StepOutcome.Failed

    match List.tryLast rolls with
    | Some(Checked(_, _, _, _, true))
    | Some(Contested(_, _, _, _, true))
    | Some(Attacked(_, _, _, _, _, true, _, _)) -> Some StepOutcome.Worked
    | Some(Checked(_, _, dc, roll, false)) -> Some(missedBy (dc - roll.Total))
    | Some(Contested(_, roll, _, opposing, false)) -> Some(missedBy (opposing.Total - roll.Total))
    | Some(Attacked(_, _, _, roll, armorClass, false, _, _)) -> Some(missedBy (armorClass - roll.Total))
    | Some(Refused _)
    | Some(Chained _) -> Some StepOutcome.NotTried
    | _ -> None

/// The link that bears on the action at `index`, and how the step it is linked to went: None without a link, when this
/// action no longer rolls (a check refused it), or when the earlier step needed no roll. `played`: the rolls of each
/// earlier action.
let bearing (links: LinkedStep list) (played: RollResult list list) (index: int) (action: PlannedAction) =
    links
    |> List.tryFind (fun link -> link.Step = index && isStep action.Kind)
    |> Option.bind (fun link ->
        List.tryItem link.After played
        |> Option.bind outcomeOf
        |> Option.map (fun before -> link.Link, before))

/// What the earlier step's outcome does to the linked step's roll; None: the step is not tried.
let effect (link: StepLink) (before: StepOutcome) =
    match link, before with
    | StepLink.Helps, StepOutcome.Worked -> Some Advantage
    | StepLink.Helps, StepOutcome.Failed -> Some Disadvantage
    | StepLink.Helps, (StepOutcome.NearlyWorked | StepOutcome.NotTried)
    | StepLink.Needs, StepOutcome.Worked -> Some Normal
    | StepLink.Needs, StepOutcome.NearlyWorked -> Some Disadvantage
    | StepLink.Needs, (StepOutcome.Failed | StepOutcome.NotTried) -> None

/// The same help or hindrance seen from the other side of a contest.
let opposite =
    function
    | Advantage -> Disadvantage
    | Disadvantage -> Advantage
    | Normal -> Normal

/// A helped check without the Advantage the Interpreter gave it: that was for the help, before its dice were known.
let withoutHelp (link: StepLink) (action: PlannedAction) =
    match link, action.Kind with
    | StepLink.Helps, Check(reason, check, difficulty, Advantage, against) ->
        { action with
            Kind = Check(reason, check, difficulty, Normal, against) }
    | _ -> action

/// The link in plain words, for the page and the Resolver.
let words (link: StepLink) (before: StepOutcome) =
    let went =
        match before with
        | StepOutcome.Worked -> "the step before worked"
        | StepOutcome.NearlyWorked -> "the step before narrowly missed"
        | StepOutcome.Failed -> "the step before failed"
        | StepOutcome.NotTried -> "the step before was not done"

    let so =
        match effect link before with
        | None -> "this is not tried"
        | Some Advantage -> "this is easier"
        | Some Disadvantage -> "this is harder"
        | Some Normal ->
            match link with
            | StepLink.Helps -> "this is no easier"
            | StepLink.Needs -> "this can be tried"

    $"{went}, so {so}"
