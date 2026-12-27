/// A weapon that a hero throws, or lays down in a fight (#535, #554, docs/design/thrown-weapons.md).
/// - Thrown: code moves it to the ground, never to the foe, and it is in hand again as the next round begins.
/// - Thrown with no fight on: the Resolver moves it, code knows by the order whose it is, and the next page begins with it in hand.
/// - Laid down (the Resolver's op): it stays there until a blow is made with it, for picking up a weapon is part of the attack
///   (SRD 5.2.1), or until the fight ends with the party on the field.
module RPGGen.Core.Throws

open System.Text.RegularExpressions

/// The order says that the hero throws this weapon at something: the one fact that no plan holds. A verb that heads a clause,
/// the weapon itself, "at". Other words leave it in hand.
let private isThrown (actor: Character) (order: PlannedAction) (item: Item) =
    let name = (Cues.ownName item).Split " of " |> Array.head

    match Cues.namingWords name |> List.tryLast with
    | None -> false
    | Some word ->
        // "Her sword" for a longsword.
        let short =
            [ "sword"; "bow"; "axe"; "hammer"; "staff" ]
            |> List.filter (fun ending -> word.ToLowerInvariant().EndsWith ending)

        let noun = word :: short |> List.map Regex.Escape |> String.concat "|"
        let hero = actor.Name.Split ' ' |> Array.map Regex.Escape |> String.concat "|"

        Regex.IsMatch(
            order.Intent,
            $@"(?:^\s*|[,.;]\s*|\b(?:and|then)\s+)(?:(?:{hero})\s+)*(?:(?:attempts|tries)\s+to\s+)?"
            + @"(?:throws?|threw|hurl(?:s|ed)?|flings?|flung|toss(?:es|ed)?|lob(?:s|bed)?|chuck(?:s|ed)?)\s+"
            + $@"(?:his|her|their|my|the|an?)\s+(?:(?!(?:of|and|from|with|at)\b)[\w-]+\s+){{0,2}}(?:{noun})\s+at\b",
            RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
        )

/// The weapon that this order throws. One of a stack is not moved: eight javelins stay eight.
let thrown (world: World) (actor: Character) (order: PlannedAction) : Item option =
    World.itemsHeldBy actor.Id world
    |> List.filter (fun item ->
        item.Kind.IsWeapon
        && item.Quantity = 1
        && not (item.Tags.Contains "destroyed")
        && isThrown actor order item)
    // Of two daggers, the one that the blow is made with.
    |> List.sortBy (fun item ->
        match order.Kind with
        | Attack(_, Some weapon) -> weapon <> item.Id
        | _ -> true)
    |> List.tryHead

/// The events of a hero's turn after which the thrown weapon lies on the ground. `rolls`: the turn's own.
let letGo (world: World) (order: PlannedAction) (rolls: RollResult list) : Event list =
    // Refused, lost, or spent on closing in from too far off: nothing was thrown.
    let isPlayed =
        rolls |> List.exists (fun roll -> not (roll.IsRefused || roll.IsSkipped))
        && not (rolls |> List.exists _.IsClosed)

    match world.Characters.TryFind order.Actor with
    | Some actor when isPlayed && List.contains actor.Id world.Party ->
        match thrown world actor order with
        | Some item ->
            [ ItemTransferred(item.Id, InLocation actor.Location)
              WeaponThrown item.Id
              if actor.Equipped.Contains item.Id then
                  Unequipped(actor.Id, item.Id) ]
        | None -> []
    | _ -> []

/// Thrown down to yield it: "at the guard's feet", "at the ground".
let private isYielded (order: PlannedAction) =
    Regex.IsMatch(
        order.Intent,
        @"\bat\s+(?:[\w'’-]+\s+){0,3}(?:feet|ground|floor)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// With no fight on (#554), the events of the Resolver's ops, each weapon marked that its hero's order throws at something and that
/// they put on the ground. The mark comes first, while the weapon is still in hand. `world`: before those events. One that
/// somebody else has now, or that was thrown away, given up or lost in some other way, stays gone.
let marked (world: World) (orders: PlannedAction list) (events: Event list) : Event list =
    let isThrownByOwner id =
        match world.Items.TryFind id with
        | Some { Holder = HeldBy owner } when List.contains owner world.Party ->
            orders
            |> List.exists (fun order ->
                order.Actor = owner
                && not (isYielded order)
                && thrown world world.Characters[owner] order |> Option.exists (fun item -> item.Id = id))
        | _ -> false

    let after = Evolve.fold world events
    let isOnGround id = after.Items[id].Holder.IsInLocation

    let flung =
        if world.Combat.IsSome then
            []
        else
            events
            |> List.choose (function
                | ItemTransferred(id, InLocation _) when isThrownByOwner id && isOnGround id -> Some id
                | _ -> None)
            |> List.distinct

    List.map WeaponThrown flung @ events

/// The weapons on the ground for which this holds are in hand again, and ready if they were.
let private regain (world: World) (holds: ItemId -> LeftWeapon -> bool) : Event list =
    [ for KeyValue(id, left) in world.Lying do
          let item = world.Items[id]

          if item.Holder.IsInLocation && not (item.Tags.Contains "destroyed") && holds id left then
              ItemTransferred(id, HeldBy left.Owner)

              if left.WasReady then
                  Equipped(left.Owner, id) ]

let private isWhereOwnerStands (world: World) id (left: LeftWeapon) =
    world.Items[id].Holder = InLocation world.Characters[left.Owner].Location

/// As a round or a page begins: what was thrown on the page before, also when the party went on after the throw.
let returned (world: World) = regain world (fun _ left -> left.IsThrown && List.contains left.Owner world.Party)

/// As a fight ends: every one, if the party holds the field.
let regained (world: World) (ending: FightEnd) =
    regain world (fun id left ->
        isWhereOwnerStands world id left && (ending = FightEnd.Won || ending = FightEnd.Routed))

/// The hero's own weapon, laid down, that this blow is made with. A cast has no weapon, so its words name it
/// (`CastChoice.smites`).
let private isStruckWith (world: World) (order: PlannedAction) id (left: LeftWeapon) =
    left.Owner = order.Actor
    && match order.Kind with
       | Attack(_, weapon) -> weapon = Some id
       | Cast(SpellId(Spells.Carried _), _) -> Cues.namesThing order.Intent world.Items[id]
       | _ -> false

/// Before a blow: the weapon is in hand.
let takenUp (world: World) (order: PlannedAction) =
    regain world (fun id left -> isWhereOwnerStands world id left && isStruckWith world order id left)

/// The Resolver's ops without those on a weapon that lies on the ground: the other ops, those that only say again that it lies
/// there, and those that give it to a foe or break it, each with its reason. A hero may take it.
let dropMoved (world: World) (ops: Op list) : Op list * Op list * Rejection list =
    let isMember id = List.contains (CharacterId id) world.Party

    let aboutLying, others =
        ops
        |> List.partition (function
            | TransferItem(id, Destination target) -> world.Lying.ContainsKey id && not (isMember target)
            | DestroyItem(id, _) -> world.Lying.ContainsKey id
            | _ -> false)

    let again, wrong =
        aboutLying
        |> List.partition (function
            | TransferItem(_, Destination target) ->
                not (world.Characters.ContainsKey(CharacterId target) || world.Items.ContainsKey(ItemId target))
            | _ -> false)

    others,
    again,
    wrong
    |> List.map (fun op ->
        { Op = op
          Errors = [ "the weapon lies on the ground, where a hero threw or laid it in this fight" ] })
