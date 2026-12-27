/// What a hero's won act in a fight gives the party (#398, docs/design/clever-acts.md): an edge the dice use.
/// Before #398 a won check cost the hero their attack and gave nothing.
module RPGGen.Core.Edges

open RPGGen.Core.CombatOrders

/// The standing foes of a fight, the nearest first.
let foes (world: World) (combat: Combat) =
    standingOn world combat FoeSide
    |> List.sortBy (fun combatant -> if combatant.Zone = Some Close then 0 else 1)
    |> List.map _.Id

/// Whom an act is aimed at: the contest's opponent, else the foe whose name its words say the most of ("the bandit
/// captain" is not the bandit), else the first of `foes`.
let aimedAt (world: World) (foes: CharacterId list) (action: PlannedAction) =
    let wordsSaid (foe: Character) =
        foe.Name.Split(' ', System.StringSplitOptions.RemoveEmptyEntries)
        |> Array.filter (fun word ->
            (Cues.wholeWords [ System.Text.RegularExpressions.Regex.Escape word ]).IsMatch action.Intent)
        |> Array.length

    let named =
        foes
        |> List.choose world.Characters.TryFind
        |> List.filter (fun foe -> Cues.namesSomeone foe.Name (Id.character foe.Id) action.Intent)
        |> List.sortByDescending wordsSaid
        |> List.map _.Id

    match action.Kind with
    | Contest(_, opponent, _) -> foes |> List.tryFind ((=) opponent)
    | _ -> named @ foes |> List.tryHead

/// What code makes of a hero's act, if its roll is won.
type private Reading =
    /// The rules say what it wins (a hold, a knock-down, a freed or tended hero), or it wins nothing here.
    | Settled
    /// The SRD's Hide.
    | Hides
    /// The foe is shoved back.
    | Pushes of CharacterId
    /// The edge question decides.
    | Asks of CharacterId

let private read (answer: RulingAnswer option) (world: World) (foes: CharacterId list) (action: PlannedAction) =
    let aimed = aimedAt world foes action
    let asks () = aimed |> Option.map Asks |> Option.defaultValue Settled

    // A held hero's effort goes to breaking free (`Clock.breakFree`).
    let held = world.Characters.TryFind action.Actor |> Option.exists Sheet.held

    match action.Kind with
    | _ when not (List.contains action.Actor world.Party) -> Settled
    | Check(_, (SkillCheck Medicine | SavingThrow _), _, _, _) -> Settled
    | Check(_, SkillCheck Stealth, _, _, _)
    | Contest(SkillCheck Stealth, _, _) -> if foes.IsEmpty then Settled else Hides
    | Contest(_, opponent, _) when not (List.contains opponent foes) -> Settled
    | Check(_, (OfStrength | SkillCheck Acrobatics | AbilityCheck Dexterity), _, _, _)
    | Contest((OfStrength | SkillCheck Acrobatics | AbilityCheck Dexterity), _, _) when held -> Settled
    | Contest(OfStrength, opponent, _) ->
        match Rulings.contestEffect answer world.Characters[opponent] action.Intent with
        | Some(Grapple | ShoveDown) -> Settled
        | Some PushAway -> Pushes opponent
        | Some NoHold
        | None -> asks ()
    | Contest _
    | Check _ -> asks ()
    | _ -> Settled

/// Whether an act rolled so may get its hero out of the way (#547): the question is asked when the act does nothing to the
/// foe.
let isBodily (check: CheckKind) =
    match check with
    | SkillCheck(Acrobatics | Athletics)
    | AbilityCheck(Dexterity | Strength) -> true
    | _ -> false

/// Whether the edge question is asked for this action, before the dice: the actor and the foe it is aimed at. `foes`: the
/// foes of the round, the nearest first. `answer`: the contest question's answer, if it was asked and clear.
let asked (answer: RulingAnswer option) (world: World) (foes: CharacterId list) (action: PlannedAction) =
    match read answer world foes action with
    | Asks foe -> Some(world.Characters[action.Actor], world.Characters[foe])
    | _ -> None

/// Whether this foe has already held its nerve when told to give up: it is not asked again this fight.
let steeled (combat: Combat) id =
    combat.Edges
    |> Option.defaultValue []
    |> List.exists (fun edge -> edge.On = id && edge.Kind = EdgeKind.Steeled)

/// How many rounds after its own an opening or a hindrance lasts. Tuned on the simulation marks (design, section 4): a
/// shorter one made a won act worth much less than the blow it cost.
let private lasting = 3

/// The events of a hero's won act, and the foe told to give up, if one was. The edge falls on the foe
/// the question was about, if it still stands; an act nothing was asked about (a command's) wins none.
/// `before`: the world and fight as the turn began (a held hero who has just broken free did only that); `combat`: the
/// fight now (a contest may have closed with the foe).
let won
    (answer: RulingAnswer option)
    (before: World, began: Combat)
    (combat: Combat)
    (action: PlannedAction)
    (roll: RollResult)
    =
    let success =
        match action.Kind, roll with
        | Check _, Checked(who, _, _, _, true)
        // Hiding from one who is gone is a check (#479).
        | Contest(SkillCheck Stealth, _, _), Checked(who, _, _, _, true)
        | Contest _, Contested(who, _, _, _, true) -> who = action.Actor
        | _ -> false

    let edge who kind =
        EdgeWon
            { On = who
              Kind = kind
              By = action.Actor
              EndsAfterRound =
                combat.Round
                + (match kind with
                   | EdgeKind.Hidden
                   | EdgeKind.Unbalanced -> 1
                   | _ -> lasting) }

    if not success then
        [], None
    else
        let standing = foes before began

        match read answer before standing action, answer with
        | Hides, _ -> [ edge action.Actor EdgeKind.Hidden ], None
        | Pushes foe, _ ->
            let close = combatantOf combat foe |> Option.exists (fun combatant -> combatant.Zone = Some Close)

            [ if close then
                  ZoneChanged(foe, Near)
              edge foe EdgeKind.Open ],
            None
        | Asks _, Some(EdgeAnswer(foe, given)) when List.contains foe standing ->
            match given with
            | Opening -> [ edge foe EdgeKind.Open ], None
            | Hinder -> [ edge foe EdgeKind.Hindered ], None
            | GiveUp -> [ edge foe EdgeKind.Unbalanced ], Some foe
            | Clear -> [ UseFeature.dodging before combat action.Actor ], None
            | NoEdge -> [], None
        | (Settled | Asks _), _ -> [], None

/// The edges an attack uses up: the attacker's own Unbalanced or Hidden.
let spent (world: World) (roll: RollResult) =
    match roll, world.Combat with
    | Attacked(attacker, _, _, _, _, _, _, _), Some combat ->
        combat.Edges
        |> Option.defaultValue []
        |> List.filter (fun edge ->
            edge.On = attacker && (edge.Kind = EdgeKind.Unbalanced || edge.Kind = EdgeKind.Hidden))
        |> List.map (fun edge -> EdgeEnded(edge.On, edge.Kind))
    | _ -> []

/// The end of a hero's hiding when their turn did something to a foe, or was a spell, which is spoken (an attack roll has
/// used it up already, `spent`). Not when the turn came to nothing or only closed in, and not for hiding again. `world`: as
/// the turn ended; `rolls`: the turn's.
let shown (answer: RulingAnswer option) (world: World) (action: PlannedAction) (rolls: RollResult list) =
    match world.Combat with
    | None -> []
    | Some combat ->
        let isFoe id = combatantOf combat id |> Option.exists (fun combatant -> combatant.Side = FoeSide)

        let hidden =
            combat.Edges
            |> Option.defaultValue []
            |> List.exists (fun edge -> edge.On = action.Actor && edge.Kind = EdgeKind.Hidden)

        let didNothing = rolls |> List.forall (fun roll -> roll.IsRefused || roll.IsSkipped || roll.IsClosed)

        let seen =
            match action.Kind with
            | Cast _ -> true
            | Contest(SkillCheck Stealth, _, _) -> false
            | Contest(_, opponent, _) -> isFoe opponent
            // A trick on a foe, won or lost: the edge question said what it aims to do.
            | Check(_, SkillCheck Stealth, _, _, _) -> false
            | Check _ ->
                match answer with
                | Some(EdgeAnswer(_, given)) -> given <> NoEdge && given <> Clear
                | _ -> false
            // Divine Spark, Turn Undead: the foe rolls against it.
            | UseFeature _ ->
                rolls
                |> List.exists (function
                    | Checked(who, SavingThrow _, _, _, _) -> isFoe who
                    | _ -> false)
            | _ -> false

        [ if hidden && not didNothing && seen then
              EdgeEnded(action.Actor, EdgeKind.Hidden) ]

/// The edges that are over when this round ends.
let ending (combat: Combat) =
    combat.Edges
    |> Option.defaultValue []
    |> List.filter (fun edge -> edge.EndsAfterRound <= combat.Round)
    |> List.map (fun edge -> EdgeEnded(edge.On, edge.Kind))
