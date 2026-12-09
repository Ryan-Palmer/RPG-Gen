/// The hostile check (9 Dec): on a calm page (talk or ordinary acts) the Resolver often brings on everyday people
/// as Hostile (the Chapel Keeper answering his door: 2 to 4 times in every dev story run). A side question
/// (Prompts.hostileQuestion: ENEMY or NOT, from the page's beat, two option orders) is asked about each one, and a
/// confident NOT makes them Indifferent. Spike: spikes/phase1/hostile_odds.fsx (dev cases 20/21 people, 0/29 foes).
module RPGGen.Core.Hostility

open FsToolkit.ErrorHandling

let private socialSkills =
    set [ Persuasion; Deception; Insight; Intimidation; Performance ]

/// Talk or a trivial act: no roll, or a check of a social skill.
let private calmAction (action: PlannedAction) =
    match action.Kind with
    | NoRoll _ -> true
    | AbilityOrSkillCheck(_, SkillCheck skill, _) -> socialSkills.Contains skill
    | _ -> false

/// The party only talks or does ordinary things: no fight, no risky act. (Eval's `Metrics.calmPage` is the same
/// test over a stored page.)
let calm (actions: PlannedAction list) =
    not actions.IsEmpty && actions |> List.forall calmAction

/// The characters the check asks about: those an op creates Hostile.
let createdHostile (op: Op) =
    match op with
    | CreateCharacter created when created.Attitude = Hostile -> Some created
    | _ -> None

let threshold = 0.8

/// NOT in every order, by at least the threshold (normalised over ENEMY and NOT, which must hold at least half the
/// mass). Any missing odds keep the character Hostile.
let notEnemy (odds: Map<string, float> option list) =
    let notShare (answers: Map<string, float>) =
        let get answer = answers.TryFind answer |> Option.defaultValue 0.0
        let mass = get "ENEMY" + get "NOT"
        if mass < 0.5 then None else Some(get "NOT" / mass)

    match odds |> List.map (Option.bind notShare) |> List.sequenceOptionM with
    | Some(_ :: _ as shares) -> shares |> List.forall (fun share -> share >= threshold)
    | _ -> false

/// The op with its character made Indifferent.
let calmDown (op: Op) =
    match op with
    | CreateCharacter created when created.Attitude = Hostile -> CreateCharacter { created with Attitude = Indifferent }
    | other -> other
