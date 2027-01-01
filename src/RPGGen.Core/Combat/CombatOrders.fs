/// Who stands, who the round's orders may name, and the default orders (§5, §6).
module RPGGen.Core.CombatOrders

open RPGGen.Core.Initiative

/// Why an order past a combatant's one action is refused (`Round.refuseExtras`).
[<Literal>]
let OneAction = "one action per round"

let standing (world: World) (id: CharacterId) =
    world.Characters.TryFind id
    |> Option.exists (fun character -> character.Life = Alive && character.Location = world.PartyLocation)

let combatantOf (combat: Combat) (id: CharacterId) = combat.Order |> List.tryFind (fun combatant -> combatant.Id = id)

let isOn (combat: Combat) (side: Side) (id: CharacterId) =
    combatantOf combat id |> Option.exists (fun combatant -> combatant.Side = side)

let inOrder (combat: Combat) (id: CharacterId) = (combatantOf combat id).IsSome

/// Everyone in the order on one side, standing or not.
let allOn (combat: Combat) (side: Side) = combat.Order |> List.filter (fun combatant -> combatant.Side = side)

let private otherSide side =
    match side with
    | PartySide -> FoeSide
    | FoeSide -> PartySide

/// Why a combatant that could act takes no turn: it is not here, or it is a foe that stopped being Hostile
/// (yielded, §3.2: out of the fight, but still in the order, so it counts for the fight's XP), or that lies tied up, whom the
/// words alone send a blow at.
let outOfFight (world: World) (combatant: Combatant) =
    match world.Characters.TryFind combatant.Id with
    | None -> Some "gone"
    | Some character when character.Location <> world.PartyLocation -> Some "gone"
    | Some character when combatant.Side = FoeSide && character.Attitude <> Hostile -> Some "yielded"
    | Some character when combatant.Side = FoeSide && World.isBound world character -> Some "tied up"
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

/// A foe's default target: of the standing party members who count, the one with the lowest current HP; ties go to the earlier in the
/// initiative order (§6; the downed are left out while anyone stands, as D2 proposes).
let foeTargetAmong (counts: CharacterId -> bool) (world: World) (combat: Combat) =
    standingOn world combat PartySide
    |> List.map _.Id
    |> List.filter counts
    |> List.sortBy (fun id -> world.Characters[id].Hp.Current)
    |> List.tryHead

/// `foeTargetAmong` every standing member.
let foeTarget (world: World) (combat: Combat) = foeTargetAmong (fun _ -> true) world combat

/// Where a Flee order leaves to.
let fleesTo (order: PlannedAction) =
    match order.Kind with
    | Flee toward -> Some toward
    | _ -> None

/// A cleric turned this foe, and a blow would free it (#610).
let isTurned (world: World) id = world.Characters.TryFind id |> Option.exists (Active.has Turned)

/// The standing foes, Close ones first, then in initiative order; those turned come last.
let nearestFoes (world: World) (combat: Combat) =
    standingOn world combat FoeSide
    |> List.sortBy (fun combatant -> isTurned world combatant.Id, combatant.Zone <> Some Close)
    |> List.map _.Id

/// A party member's new target when theirs fell earlier in the round.
let partyRetarget (world: World) (combat: Combat) = nearestFoes world combat |> List.tryHead

// ---------- who the player's words leave out (#297, docs/design/unclear-action.md) ----------

/// The heroes who can act this round and have none of `orders`, in the party's order (an animal needs none, #319). An order code refused is
/// still one the player gave.
let leftOut (world: World) (combat: Combat) (orders: PlannedAction list) =
    let able = actors world combat PartySide
    let ordered = orders |> List.map _.Actor

    World.heroes world
    |> List.map _.Id
    |> List.filter (fun id -> List.contains id able && not (List.contains id ordered))

/// The same for a command's orders: `/flee` and `/yield` are written once and are the whole party's. A power used beside the action
/// (`/power rage`) leaves its hero with an action to give.
let leftOutByCommand (world: World) (combat: Combat) (orders: PlannedAction list) =
    if orders |> List.exists (fun order -> order.Kind.IsFlee || order.Kind.IsYield) then
        []
    else
        leftOut world combat (orders |> List.filter (fun order -> not (isBonusFeature order.Kind)))

/// The DM's question about them, in code's words: names only, so it suggests nothing.
let question (world: World) (who: CharacterId list) =
    let verb = if who.Length = 1 then "does" else "do"
    $"What {verb} {who |> List.map (fun id -> world.Characters[id].Name) |> Names.joinAnd} do?"

/// The heroes who would spend the round on a thing that has run out (`Packs.refusal`), and have no other order: why, by hero.
let withNoneLeft (world: World) (orders: PlannedAction list) : (CharacterId * string) list =
    let noneLeft (order: PlannedAction) =
        match order.Kind with
        | Impossible why when why.StartsWith $"{world.Characters[order.Actor].Name} has no " && why.EndsWith " left" ->
            Some why
        | _ -> None

    World.heroes world
    |> List.choose (fun hero ->
        match orders |> List.filter (fun order -> order.Actor = hero.Id) with
        | first :: others when others |> List.forall (noneLeft >> Option.isSome) ->
            noneLeft first |> Option.map (fun why -> hero.Id, why)
        | _ -> None)

/// The DM's word to the player before such a round: nothing is played, and the foe gets no free blow for it.
let noneLeftQuestion (world: World) (without: (CharacterId * string) list) =
    (without |> List.map (fun (_, why) -> $"{why}.")) @ [ question world (List.map fst without) ]
    |> String.concat " "

// ---------- default orders (§5, §6) ----------

let attackedLast (lastRound: PlannedAction list) attacker target =
    lastRound |> List.exists (fun action -> action.Actor = attacker && blowAt action.Kind = Some target)

/// How many foes these orders send at each target.
let sentAt (combat: Combat) (orders: PlannedAction list) =
    orders
    |> List.choose (fun order ->
        match order.Kind with
        | Attack(target, _) when isOn combat FoeSide order.Actor -> Some target
        | _ -> None)
    |> List.countBy id
    |> Map.ofList

/// One more foe goes for this target.
let sentToo target (sent: Map<CharacterId, int>) = sent.Add(target, (sent.TryFind target |> Option.defaultValue 0) + 1)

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
    standingOn world combat PartySide
    |> List.map _.Id
    |> List.sortBy (fun id ->
        assigned.TryFind id |> Option.defaultValue 0,
        (if attackedLast lastRound id foe then 0 else 1),
        (if attackedLast lastRound foe id then 0 else 1),
        world.Characters[id].Hp.Current)
    |> List.tryHead

/// Whom a free attack spell was cast at (#423): a cantrip that harms and has one target. Not one with an area, which
/// could catch a friend, nor one the caster does not know (its cast was refused, and would be again).
let freeAttackAt (world: World) (action: PlannedAction) =
    match action.Kind with
    | Cast(spell, [ target ]) ->
        Spells.tryFind (Id.spell spell)
        |> Option.filter (fun data ->
            data.Level = 0
            && data.Targets = Spells.Creatures 1
            && Spells.harms data
            && world.Characters.TryFind action.Actor
               |> Option.bind _.Spells
               |> Option.exists (Set.contains data.Key))
        |> Option.map (fun _ -> target)
    | _ -> None

/// Where the party leaves this round (§3.2: it leaves together): Ok when a party member who can act has a Flee order
/// through a visible exit from here, whatever the others do first (#397); otherwise the reason each Flee order is
/// refused: two ways out, no such way, or a member who yields.
let fleeing (world: World) (combat: Combat) (orders: PlannedAction list) =
    let own =
        let able = actors world combat PartySide
        orders |> List.filter (fun order -> List.contains order.Actor able)

    match own |> List.choose fleesTo |> List.distinct with
    | [ toward ] when not (own |> List.exists _.Kind.IsYield) ->
        match Commands.exits world |> List.tryFind (fun exit -> exit.To = toward) with
        | Some exit when exit.Tags.Contains "locked" -> Error "that way is shut"
        | Some _ -> Ok toward
        | None -> Error "there is no such way out of here"
    | [] -> Error "nobody flees"
    | _ -> Error "the party leaves together, by one way out"

/// Fill in an order for every combatant who can act and has none. `toward`: where the party leaves this round, if it does.
/// A party member repeats last round's attack
/// (same target and weapon) if that target still stands, else Dodges (D1, Ryan's call); when the party leaves,
/// they go too (#397: it leaves together). A smite is repeated as a plain blow, since nobody asked for another slot
/// (#423); True Strike costs nothing and is repeated as it was. So is an attack cantrip at one foe (`freeAttackAt`). An
/// animal yields with the heroes, and goes for a standing foe instead of the Dodge (#319: nobody need order the dog). A
/// foe attacks a standing
/// party member with its first line, spread across the party (`spreadTarget`, counting the foes' given orders
/// too), else Dodges. Those who cannot act get
/// nothing (their turn is Skipped). Returns the orders (given first, then the defaults in initiative order) and
/// who was defaulted, party and foes alike (a page's `Defaulted` keeps the party members).
let defaultsToward
    (toward: LocationId option)
    (world: World)
    (combat: Combat)
    (lastRound: PlannedAction list)
    (orders: PlannedAction list)
    =
    // A Bonus Action feature is not the member's action (#27): with no other order they still get the default.
    let ordered =
        orders
        |> List.filter (fun order -> not (isBonusFeature order.Kind))
        |> List.map _.Actor
        |> Set.ofList

    let name = World.characterName world

    let needing =
        combat.Order
        |> List.filter (fun combatant ->
            not (ordered.Contains combatant.Id)
            && world.Characters.TryFind combatant.Id |> Option.exists Sheet.canAct
            && (outOfFight world combatant).IsNone)

    // The same act, and the words that keep a cantrip's blow with the weapon the player named: a cast holds none (#479).
    let again (action: PlannedAction) =
        match Mechanics.plainBlow world action with
        | Some(spell, blow) when spell.Level > 0 -> "", blow.Kind
        | Some(_, { Kind = Attack(_, Some weapon) }) when Cues.namesThing action.Intent world.Items[weapon] ->
            $" with the {world.Items[weapon].Name}", action.Kind
        | _ -> "", action.Kind

    let _, foeTargets =
        needing
        |> List.filter (fun combatant -> combatant.Side = FoeSide)
        |> List.fold
            (fun (assigned: Map<CharacterId, int>, picks: Map<CharacterId, CharacterId>) foe ->
                match spreadTarget world combat lastRound assigned foe.Id with
                | Some target -> sentToo target assigned, picks.Add(foe.Id, target)
                | None -> assigned, picks)
            (sentAt combat orders, Map.empty)

    let yielding =
        orders
        |> List.tryFind (fun order -> not (isOn combat FoeSide order.Actor) && order.Kind.IsYield)
        |> Option.map _.Kind

    let defaults =
        needing
        |> List.map (fun combatant ->
            let isAnimal = World.isAnimal world.Characters[combatant.Id]

            let act =
                (match combatant.Side with
                 | PartySide when toward.IsSome ->
                     toward |> Option.map (fun toward -> $"{name combatant.Id} leaves with the others", Flee toward)
                 | PartySide when isAnimal && yielding.IsSome ->
                     yielding |> Option.map (fun kind -> $"{name combatant.Id} goes with the party", kind)
                 // Nobody strikes in a round in which the party pays the robbers (#531).
                 | PartySide when Ransom.isMet world -> None
                 | FoeSide when Ransom.isMet world && world.FoeAims.TryFind combatant.Id = Some FoeAim.Rob -> None
                 | PartySide ->
                     lastRound
                     |> List.tryPick (fun action ->
                         blowAt action.Kind
                         |> Option.orElse (freeAttackAt world action)
                         |> Option.filter (fun _ -> action.Actor = combatant.Id)
                         |> Option.map (fun target -> target, action))
                     |> Option.filter (fun (target, _) ->
                         combatantOf combat target
                         |> Option.exists (fun foe -> foe.Side = FoeSide && (outOfFight world foe).IsNone)
                         && standing world target
                         && not (isTurned world target))
                     |> Option.map (fun (target, action) ->
                         let weapon, kind = again action

                         $"{name combatant.Id} keeps attacking {name target}{weapon}", kind)
                     |> Option.orElseWith (fun () ->
                         if isAnimal then
                             partyRetarget world combat
                             |> Option.map (fun target ->
                                 $"{name combatant.Id} goes for {name target}", Attack(target, None))
                         else
                             None)
                 | FoeSide ->
                     foeTargets.TryFind combatant.Id
                     |> Option.map (fun target -> $"{name combatant.Id} attacks {name target}", Attack(target, None)))
                |> Option.defaultValue ($"{name combatant.Id} keeps on guard", Dodge "no order given")

            ({ Actor = combatant.Id
               Intent = fst act
               Kind = snd act }
            : PlannedAction))

    orders @ defaults, defaults |> List.map _.Actor

/// The last round's acts, as heroes whom the player's next words leave out go on with them. `rounds`: the acts of the fight's
/// rounds so far; `orders`: this round's. A fist, a kick or a throw is what the words told, once: with none, the weapon in hand (#558), but a Monk's
/// fists go on, and so do everybody's while no hero has used a weapon or a harmful spell (#613): the player may mean to
/// hurt nobody badly.
let toRepeat (world: World) (rounds: PlannedAction list list) (orders: PlannedAction list) : PlannedAction list =
    let hero (action: PlannedAction) =
        world.Characters.TryFind action.Actor |> Option.filter (fun who -> List.contains who.Id world.Party)

    let isArmed (action: PlannedAction) =
        (hero action).IsSome
        && (match action.Kind with
            | Attack(_, Some _)
            | UseFeature(FeatureId "divine-spark", _) -> true
            | kind -> (harmfulCast kind).IsSome)

    let last = List.tryLast rounds |> Option.defaultValue []

    if orders :: rounds |> List.concat |> List.exists isArmed then
        last
        |> List.map (fun action ->
            match action.Kind, hero action with
            | Attack(target, None), Some actor when not (Sheet.hasFeature actor Features.MartialArts) ->
                { action with
                    Kind = Attack(target, AttackChoice.weaponInHand world actor |> Option.map _.Id) }
            | _ -> action)
    else
        last

/// `defaultsToward` the way out that these orders name, when the party can leave by it (`fleeing`).
let withDefaults (world: World) (combat: Combat) (lastRound: PlannedAction list) (orders: PlannedAction list) =
    defaultsToward (fleeing world combat orders |> Result.toOption) world combat lastRound orders
