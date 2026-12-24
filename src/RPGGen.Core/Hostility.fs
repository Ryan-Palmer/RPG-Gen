/// The hostile check (9 Dec): on a calm page (talk or ordinary acts) the Resolver often brings on everyday people
/// as Hostile (the Chapel Keeper answering his door: 2 to 4 times in every dev story run). A side question
/// (QuestionPrompts.hostileQuestion: ENEMY or NOT, from the page's beat, two option orders) is asked about each one, and a
/// confident NOT makes them Indifferent. Spike: spikes/phase1/hostile_odds.fsx (dev cases 20/21 people, 0/29 foes).
module RPGGen.Core.Hostility

open FsToolkit.ErrorHandling

let private socialSkills = set [ Persuasion; Deception; Insight; Intimidation; Performance ]

/// Talk or a trivial act: no roll, or a check of a social skill.
let private calmAction (action: PlannedAction) =
    match action.Kind with
    // The roll it helps with decides.
    | Help _
    | NoRoll _ -> true
    | AbilityOrSkillCheck(_, SkillCheck skill, _) -> socialSkills.Contains skill
    | _ -> false

/// The party only talks or does ordinary things: no fight, no risky act. (Eval's `Metrics.calmPage` is the same
/// test over a stored page.)
let calm (actions: PlannedAction list) = not actions.IsEmpty && actions |> List.forall calmAction

/// The characters the check asks about: those an op creates Hostile.
let createdHostile (op: Op) =
    match op with
    | CreateCharacter created when created.Attitude = Hostile -> Some created
    | _ -> None

let threshold = 0.8

/// NOT in every order, by at least the threshold (normalised over ENEMY and NOT, which must hold at least half the
/// mass). Any missing odds keep the character Hostile.
let notEnemy (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ "ENEMY"; "NOT" ] "NOT" odds

/// The op with its character made Indifferent.
let calmDown (op: Op) =
    match op with
    | CreateCharacter created when created.Attitude = Hostile -> CreateCharacter { created with Attitude = Indifferent }
    | other -> other
