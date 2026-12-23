/// What a hero's won act in a fight gives the party (#398, docs/design/clever-acts.md): an edge the dice use. Before #398 a
/// won check cost the hero their attack and gave nothing.
module RPGGen.Core.Edges

open RPGGen.Core.CombatOrders

/// The standing foes of a fight, the nearest first.
let foes (world: World) (combat: Combat) =
    standingOn world combat FoeSide
    |> List.sortBy (fun combatant -> if combatant.Zone = Some Close then 0 else 1)
    |> List.map _.Id

/// Whom an act is aimed at: the contest's opponent, else the foe its words name, else the first of `foes`.
let private aimedAt (world: World) (foes: CharacterId list) (action: PlannedAction) =
    let named id =
        world.Characters.TryFind id
        |> Option.exists (fun foe -> Cues.namesSomeone foe.Name (Id.character id) action.Intent)

    match action.Kind with
    | Contest(_, opponent, _) -> foes |> List.tryFind ((=) opponent)
    | _ -> foes |> List.tryFind named |> Option.orElse (List.tryHead foes)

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
    | Contest(_, opponent, _) when not (List.contains opponent foes) -> Settled
    | Check(_, SkillCheck Stealth, _, _, _)
    | Contest(SkillCheck Stealth, _, _) -> if foes.IsEmpty then Settled else Hides
    | Check(_, (Rulings.OfStrength | SkillCheck Acrobatics | AbilityCheck Dexterity), _, _, _)
    | Contest((Rulings.OfStrength | SkillCheck Acrobatics | AbilityCheck Dexterity), _, _) when held -> Settled
    | Contest(Rulings.OfStrength, opponent, _) ->
        match Rulings.contestEffect answer world.Characters[opponent] action.Intent with
        | Some(Grapple | ShoveDown) -> Settled
        | Some PushAway -> Pushes opponent
        | Some NoHold
        | None -> asks ()
    | Contest _
    | Check _ -> asks ()
    | _ -> Settled

/// Whether the edge question is asked for this action, before the dice: the actor and the foe it is aimed at. `foes`: the
/// foes of the round, the nearest first. `answer`: the contest question's answer, if it was asked and clear.
let asked (answer: RulingAnswer option) (world: World) (foes: CharacterId list) (action: PlannedAction) =
    match read answer world foes action with
    | Asks foe -> Some(world.Characters[action.Actor], world.Characters[foe])
    | _ -> None

/// The events of a hero's won act, and the foe told to give up, if one was. With no clear answer the act hinders the foe.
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
        | Contest _, Contested(who, _, _, _, true) -> who = action.Actor
        | _ -> false

    let edge who kind =
        EdgeWon
            { On = who
              Kind = kind
              By = action.Actor
              EndsAfterRound = combat.Round + (if kind = EdgeKind.Hindered then 2 else 1) }

    if not success then
        [], None
    else
        match read answer before (foes before began) action, answer with
        | Settled, _
        | Asks _, Some(EdgeAnswer NoEdge) -> [], None
        | Hides, _ -> [ edge action.Actor EdgeKind.Hidden ], None
        | Pushes foe, _ ->
            let close = combatantOf combat foe |> Option.exists (fun combatant -> combatant.Zone = Some Close)

            [ if close then
                  ZoneChanged(foe, Near)
              edge foe EdgeKind.Unbalanced ],
            None
        | Asks foe, Some(EdgeAnswer Opening) -> [ edge foe EdgeKind.Open ], None
        | Asks foe, Some(EdgeAnswer GiveUp) -> [ edge foe EdgeKind.Unbalanced ], Some foe
        | Asks foe, _ -> [ edge foe EdgeKind.Hindered ], None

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

/// Whether this foe has already held its nerve when told to give up: it is not asked again this fight.
let steeled (combat: Combat) id =
    combat.Edges
    |> Option.defaultValue []
    |> List.exists (fun edge -> edge.On = id && edge.Kind = EdgeKind.Steeled)

/// The edges that are over when this round ends.
let ending (combat: Combat) =
    combat.Edges
    |> Option.defaultValue []
    |> List.filter (fun edge -> edge.EndsAfterRound <= combat.Round)
    |> List.map (fun edge -> EdgeEnded(edge.On, edge.Kind))
