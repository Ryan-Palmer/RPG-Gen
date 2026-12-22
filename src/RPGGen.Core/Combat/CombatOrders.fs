/// Who stands, who the round's orders may name, and the default orders (§5, §6).
module RPGGen.Core.CombatOrders

open RPGGen.Core.Initiative

let standing (world: World) (id: CharacterId) =
    world.Characters.TryFind id
    |> Option.exists (fun character -> character.Life = Alive && character.Location = world.PartyLocation)

let combatantOf (combat: Combat) (id: CharacterId) = combat.Order |> List.tryFind (fun combatant -> combatant.Id = id)

let private otherSide side =
    match side with
    | PartySide -> FoeSide
    | FoeSide -> PartySide

/// Why a combatant that could act takes no turn: it is not here, or it is a foe that stopped being Hostile
/// (yielded, §3.2: out of the fight, but still in the order, so it counts for the fight's XP).
let outOfFight (world: World) (combatant: Combatant) =
    match world.Characters.TryFind combatant.Id with
    | None -> Some "gone"
    | Some character when character.Location <> world.PartyLocation -> Some "gone"
    | Some character when combatant.Side = FoeSide && character.Attitude <> Hostile -> Some "yielded"
    | Some _ -> None

/// The standing combatants on one side, in initiative order (a foe that yielded is not one).
let standingOn (world: World) (combat: Combat) (side: Side) =
    combat.Order
    |> List.filter (fun combatant ->
        combatant.Side = side && standing world combatant.Id && (outOfFight world combatant).IsNone)

// ---------- who the round's orders may name (§5, §6; Engine `Schema.Ids.forFight`) ----------

/// The combatants on one side who can act this round, in initiative order: standing (alive and here) and able
/// to act. The downed are left out: their turn is code's (a death save, #26).
let actors (world: World) (combat: Combat) (side: Side) =
    standingOn world combat side
    |> List.filter (fun combatant -> world.Characters.TryFind combatant.Id |> Option.exists Sheet.canAct)
    |> List.map _.Id

/// Whom an order from `side` may target: the standing combatants on the other side, in initiative order. For
/// the foes' orders that leaves out downed party members (D2, as `foeTarget` does).
let targets (world: World) (combat: Combat) (side: Side) = standingOn world combat (otherSide side) |> List.map _.Id

/// Whom a spell may be aimed at (#119): everyone in the order who is here and not dead, on either side (the downed
/// included, to be healed), in initiative order.
let fighters (world: World) (combat: Combat) =
    combat.Order
    |> List.filter (fun combatant ->
        world.Characters.TryFind combatant.Id
        |> Option.exists (fun character -> character.Life <> Dead && character.Location = world.PartyLocation))
    |> List.map _.Id

/// A foe's default target:the standing party member with the lowest current HP; ties go to the earlier in the
/// initiative order (§6; the downed are left out while anyone stands, as D2 proposes).
let foeTarget (world: World) (combat: Combat) =
    standingOn world combat PartySide
    |> List.mapi (fun position combatant -> (world.Characters[combatant.Id].Hp.Current, position), combatant.Id)
    |> List.sortBy fst
    |> List.tryHead
    |> Option.map snd

/// A party member's new target when theirs fell earlier in the round: a standing foe, Close ones first, then in
/// initiative order.
let partyRetarget (world: World) (combat: Combat) =
    standingOn world combat FoeSide
    |> List.sortBy (fun combatant -> if combatant.Zone = Some Close then 0 else 1)
    |> List.tryHead
    |> Option.map _.Id

// ---------- who the player's words leave out (#297, docs/design/unclear-action.md) ----------

/// The party members who can act this round and have none of `orders`, in the party's order. An order code refused is
/// still one the player gave.
let leftOut (world: World) (combat: Combat) (orders: PlannedAction list) =
    let able = actors world combat PartySide
    let ordered = orders |> List.map _.Actor

    world.Party |> List.filter (fun id -> List.contains id able && not (List.contains id ordered))

/// The orders call's orders that the player gave (#297). `given` holds a hero the hero question was clear about: true
/// keeps their order though the words do not name them ("the other four"), false drops it though they do ("Pip is
/// very nervous"). For anyone else the names decide, as before (`Mechanics.dropUnasked`).
let keepGiven (world: World) (input: string) (given: Map<CharacterId, bool>) (orders: PlannedAction list) =
    let byName = Mechanics.dropUnasked world input orders

    orders
    |> List.filter (fun order -> given.TryFind order.Actor |> Option.defaultValue (List.contains order byName))

/// The same for a command's orders: `/flee` and `/yield` are written once and are the whole party's.
let leftOutByCommand (world: World) (combat: Combat) (orders: PlannedAction list) =
    if orders |> List.exists (fun order -> order.Kind.IsFlee || order.Kind.IsYield) then
        []
    else
        leftOut world combat orders

/// The DM's question about them, in code's words: names only, so it suggests nothing.
let question (world: World) (who: CharacterId list) =
    let verb = if who.Length = 1 then "does" else "do"
    $"What {verb} {who |> List.map (fun id -> world.Characters[id].Name) |> Names.joinAnd} do?"

// ---------- default orders (§5, §6) ----------

/// The party member a foe with no order attacks (#118): attacks are spread, so the standing member fewest foes
/// already go for this round (`assigned`); ties go to whoever attacked this foe last round (the nearest threat),
/// then to the foe's own last target, then to the lowest current HP, then to the earlier in the initiative order.
let spreadTarget
    (world: World)
    (combat: Combat)
    (lastRound: PlannedAction list)
    (assigned: Map<CharacterId, int>)
    (foe: CharacterId)
    =
    let attacked attacker target =
        lastRound
        |> List.exists (fun action ->
            action.Actor = attacker
            && (match action.Kind with
                | Attack(id, _) -> id = target
                | _ -> false))

    standingOn world combat PartySide
    |> List.mapi (fun position combatant ->
        let id = combatant.Id

        (assigned.TryFind id |> Option.defaultValue 0,
         (if attacked id foe then 0 else 1),
         (if attacked foe id then 0 else 1),
         world.Characters[id].Hp.Current,
         position),
        id)
    |> List.sortBy fst
    |> List.tryHead
    |> Option.map snd

/// Fill in an order for every combatant who can act and has none. A party member repeats last round's attack
/// (same target and weapon) if that target still stands, else Dodges (D1, Ryan's call). A foe attacks a standing
/// party member with its first line, spread across the party (`spreadTarget`, counting the foes' given orders
/// too), else Dodges. Those who cannot act get
/// nothing (their turn is Skipped). Returns the orders (given first, then the defaults in initiative order) and
/// who was defaulted, party and foes alike (a page's `Defaulted` keeps the party members).
let withDefaults (world: World) (combat: Combat) (lastRound: PlannedAction list) (orders: PlannedAction list) =
    // A Bonus Action feature is not the member's action (#27): with no other order they still get the default.
    let ordered =
        orders
        |> List.filter (fun order -> not (isBonusFeature order.Kind))
        |> List.map _.Actor
        |> Set.ofList

    let name id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

    let needing =
        combat.Order
        |> List.filter (fun combatant ->
            not (ordered.Contains combatant.Id)
            && world.Characters.TryFind combatant.Id |> Option.exists Sheet.canAct
            && (outOfFight world combatant).IsNone)

    let isFoe id = combatantOf combat id |> Option.exists (fun combatant -> combatant.Side = FoeSide)

    let given =
        orders
        |> List.choose (fun order ->
            match order.Kind with
            | Attack(target, _) when isFoe order.Actor -> Some target
            | _ -> None)
        |> List.countBy id
        |> Map.ofList

    let _, foeTargets =
        needing
        |> List.filter (fun combatant -> combatant.Side = FoeSide)
        |> List.fold
            (fun (assigned: Map<CharacterId, int>, picks: Map<CharacterId, CharacterId>) foe ->
                match spreadTarget world combat lastRound assigned foe.Id with
                | Some target ->
                    assigned.Add(target, (assigned.TryFind target |> Option.defaultValue 0) + 1),
                    picks.Add(foe.Id, target)
                | None -> assigned, picks)
            (given, Map.empty)

    let defaults =
        needing
        |> List.map (fun combatant ->
            let act =
                (match combatant.Side with
                 | PartySide ->
                     lastRound
                     |> List.tryPick (fun action ->
                         match action.Kind with
                         | Attack(target, weapon) when action.Actor = combatant.Id -> Some(target, weapon)
                         | _ -> None)
                     |> Option.filter (fun (target, _) ->
                         combatantOf combat target
                         |> Option.exists (fun foe -> foe.Side = FoeSide && (outOfFight world foe).IsNone)
                         && standing world target)
                     |> Option.map (fun (target, weapon) ->
                         $"{name combatant.Id} keeps attacking {name target}", Attack(target, weapon))
                 | FoeSide ->
                     foeTargets.TryFind combatant.Id
                     |> Option.map (fun target -> $"{name combatant.Id} attacks {name target}", Attack(target, None)))
                |> Option.defaultValue ($"{name combatant.Id} keeps on guard", Dodge "no order given")

            ({ Actor = combatant.Id
               Intent = fst act
               Kind = snd act }
            : PlannedAction))

    orders @ defaults, defaults |> List.map _.Actor
