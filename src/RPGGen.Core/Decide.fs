/// Ops -> events. Every rule lives here: validation (all errors collected, so one repair prompt can fix
/// them all), dice for hazards and healing, HP and life after damage, level-ups, condition expiry, AC.
module RPGGen.Core.Decide

open FsToolkit.ErrorHandling

/// Per-page context: the page's dice, and who was attacked by the mechanics step (their damage is already
/// applied, so a Resolver Damage op on them would apply it twice).
type Ctx =
    { Rng: Rng
      AttackedThisPage: Set<CharacterId> }

type V<'a> = Validation<'a, string>

// ---------- lookups ----------

let private find name (tryFind: 'k -> 'v option) (show: 'k -> string) (key: 'k) : V<'v> =
    tryFind key |> Result.requireSome [ $"no {name} with id '{show key}'" ]

let private findCharacter (world: World) id =
    find "character" world.Characters.TryFind Id.character id

let private findItem (world: World) id =
    find
        "item"
        (fun key -> world.Items.TryFind key |> Option.filter (fun item -> not (item.Tags.Contains "destroyed")))
        Id.item
        id

let private findLocation (world: World) id =
    find "location" world.Locations.TryFind Id.location id

let private findQuest (world: World) id = find "quest" world.Quests.TryFind Id.quest id

let private require (rules: (bool * string) list) : V<unit> =
    match rules |> List.filter (fst >> not) |> List.map snd with
    | [] -> Ok()
    | errors -> Error errors

let private notBlank field (text: string) = not (System.String.IsNullOrWhiteSpace text), $"{field} must not be empty"

let private alive (character: Character) = character.Life <> Dead, $"{character.Name} is dead"

let private entityExists (world: World) =
    function
    | Character id -> findCharacter world id |> Validation.map ignore
    | Item id -> findItem world id |> Validation.map ignore
    | Location id -> findLocation world id |> Validation.map ignore
    | Quest id -> findQuest world id |> Validation.map ignore

/// The word "here": the party's location.
let private (|Here|_|) (text: string) = text.Trim().ToLowerInvariant() = "here"

/// The id of a place in the world.
[<return: Struct>]
let private (|PlaceIn|_|) (world: World) (text: string) =
    if world.Locations.ContainsKey(LocationId text) then ValueSome(LocationId text) else ValueNone

/// The id of a person or creature in the world.
[<return: Struct>]
let private (|PersonIn|_|) (world: World) (text: string) =
    if world.Characters.ContainsKey(CharacterId text) then ValueSome(CharacterId text) else ValueNone

let private place (world: World) (Place text) =
    match text with
    | Here -> Ok world.PartyLocation
    | _ -> findLocation world (LocationId text) |> Validation.map _.Id

/// The item and every container around it, innermost first.
let private containerChain (world: World) (id: ItemId) =
    Some id
    |> List.unfold (
        Option.map (fun current ->
            match world.Items.TryFind current with
            | Some { Holder = InContainer parent } -> current, Some parent
            | _ -> current, None)
    )

/// Resolve a destination string: "here", or a location, character or container-item id.
let private holder (world: World) (itemId: ItemId option) (Destination text) =
    match text with
    | Here -> Ok(InLocation world.PartyLocation)
    | PlaceIn world placeId -> Ok(InLocation placeId)
    | PersonIn world personId -> Ok(HeldBy personId)
    | _ ->
        validation {
            let! box =
                findItem world (ItemId text)
                |> Result.mapError (fun _ -> [ $"no place, person or container with id '{text}'" ])

            do!
                require
                    [ Some box.Id <> itemId, "an item cannot go inside itself"
                      (match itemId with
                       | Some me when me <> box.Id -> not (containerChain world box.Id |> List.contains me)
                       | _ -> true),
                      "that would put a container inside itself" ]

            return InContainer box.Id
        }

/// The place a holder is in: the place itself, where the holding person stands, or where the container is.
[<TailCall>]
let rec private placeOf (world: World) (seen: Set<ItemId>) (holder: Holder) =
    match holder with
    | InLocation id -> Some id
    | HeldBy id -> world.Characters.TryFind id |> Option.map _.Location
    | InContainer box ->
        match world.Items.TryFind box with
        | Some container when not (seen.Contains box) -> placeOf world (seen.Add box) container.Holder
        | _ -> None

let private placeName (world: World) (id: LocationId) =
    world.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.location id)

let private newId (world: World) (name: string) =
    let slug = Slug.ofName name
    if slug = "" then Error [ $"'{name}' gives an empty id" ] else Ok(Slug.unique (World.idTaken world) slug)

// ---------- shared consequences ----------

/// The average level of the living party (the downed count, the dead do not), rounded down: the SRD has no
/// party-level rule, and its general "Round Down" rule applies to any division (SRD 5.2.1, #88).
let partyLevel (world: World) =
    match world.Party |> List.choose world.Characters.TryFind |> List.filter (fun character -> character.Life <> Dead) with
    | [] -> 1
    | members -> (members |> List.sumBy _.Level) / members.Length

/// HP after damage (temporary HP first), and what that does to life: a PC at 0 HP goes Down (unconscious);
/// damage that leaves at least the HP maximum still to take kills outright; an NPC at 0 HP dies.
let damage (character: Character) (amount: int) (damageType: DamageType) (reason: string) =
    let fromTemp = min character.Hp.Temp amount
    let rest = amount - fromTemp
    let current = max 0 (character.Hp.Current - rest)
    let overflow = rest - character.Hp.Current
    let hp = { character.Hp with Temp = character.Hp.Temp - fromTemp; Current = current }

    [ Damaged(character.Id, amount, damageType, reason, hp)
      if current = 0 && character.Life = Alive then
          if character.Kind = NonPlayer || overflow >= character.Hp.Max then
              LifeChanged(character.Id, Dead)
          else
              LifeChanged(character.Id, Down)
              ConditionAdded(character.Id, Unconscious, None)
              // SRD 5.2.1 Unconscious: "You have the Incapacitated and Prone conditions" (#88).
              if not (character.Conditions.ContainsKey Prone) then
                  ConditionAdded(character.Id, Prone, None)
      elif current = 0 && character.Life = Down && character.Kind = PlayerCharacter && overflow >= character.Hp.Max then
          LifeChanged(character.Id, Dead) ]

/// `damage`, then Concentration (#24): a concentrating character who took damage makes the Constitution save, and one
/// who went down or died loses it. `world` is the world before the damage. Dice are drawn only for a concentrating
/// character, so no other roll moves.
let damageRolled (rng: Rng) (world: World) (character: Character) (amount: int) (damageType: DamageType) (reason: string) =
    let hurt = damage character amount damageType reason
    hurt @ snd (Spellcasting.concentrationSave rng (Evolve.fold world hurt) character.Id amount)

/// Healing up to the HP maximum; Healed records what was restored, not the roll (#88). Waking from Down ends
/// Unconscious but leaves the character Prone (SRD 5.2.1 Unconscious: "When this condition ends, you remain Prone").
let heal (character: Character) (amount: int) =
    let hp = { character.Hp with Current = min character.Hp.Max (character.Hp.Current + amount) }

    [ Healed(character.Id, hp.Current - character.Hp.Current, hp)
      if character.Life = Down && hp.Current > 0 then
          LifeChanged(character.Id, Alive)
          ConditionRemoved(character.Id, Unconscious) ]

/// Conditions whose time is up when the clock reaches `now`. A downed character's Unconscious never expires: only
/// healing ends it (#82).
let expiries (world: World) (now: int) =
    [ for character in world.Characters.Values do
          for KeyValue(condition, until) in character.Conditions do
              match until with
              | Some _ when condition = Unconscious && character.Life = Down -> ()
              | Some(GameTime expiresAt) when expiresAt <= now -> ConditionRemoved(character.Id, condition)
              | _ -> ()
          // A Concentration spell whose duration is up ends, with what it held (#24).
          match character.Concentration with
          | Some { Until = Some(GameTime endsAt) } when endsAt <= now ->
              yield! Spellcasting.endConcentration world character "its duration ended"
          | _ -> () ]

let advanceTime (world: World) (minutes: int) =
    TimeAdvanced minutes :: expiries world (World.minutes world.Clock + minutes)

/// `amount` XP for every living party member, and any level-ups it brings.
let private grantXp (world: World) (amount: int) =
    [ for character in world.Party |> List.choose world.Characters.TryFind do
          if character.Life <> Dead then
              XpGained(character.Id, amount)
              let newLevel = min 20 (Srd.levelForXp (character.Xp + amount))
              let gain = Sheet.hpPerLevel character

              // Only a character who is up feels the new strength now; a downed one gains the maximum.
              let grow (hp: Hp) =
                  { hp with
                      Max = hp.Max + gain
                      Current = (if character.Life = Alive then hp.Current + gain else hp.Current) }

              yield!
                  [ character.Level + 1 .. newLevel ]
                  |> List.scan (fun (_, hp) level -> level, grow hp) (character.Level, character.Hp)
                  |> List.tail
                  |> List.map (fun (level, hp) -> LevelGained(character.Id, level, hp))

              if newLevel > character.Level then
                  yield! Spellcasting.levelUp character newLevel ]

/// XP for every living party member, and any level-ups it brings.
let awardXp (world: World) (size: XpAward) = grantXp world (Srd.xpAward size (partyLevel world))

/// The SRD XP of a defeated foe, from its stat block (a NonPlayer with none recorded counts as a commoner;
/// anyone else, or an unknown id, is worth nothing).
let foeXp (world: World) (foe: CharacterId) =
    world.Characters.TryFind foe
    |> Option.filter (fun character -> character.Kind = NonPlayer)
    |> Option.map (fun character ->
        character.StatBlock
        |> Option.bind Srd.tryStatBlock
        |> Option.defaultValue Srd.commoner
        |> _.Xp)
    |> Option.defaultValue 0

/// What each living party member earns for a fight (SRD 5.2.1): the stat-block XP of every foe defeated (Dead, Down,
/// Yielded or Fled), shared among the party members who are not Dead, rounded down.
let fightXpEach (world: World) (defeated: CharacterId list) =
    let sharers =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.filter (fun character -> character.Life <> Dead)
        |> List.length

    if sharers = 0 then
        0
    else
        (defeated |> List.distinct |> List.sumBy (foeXp world)) / sharers

/// Code's XP for a fight that has ended, with any level-ups it brings (replaces the Resolver's `AwardXp` there).
let awardFightXp (world: World) (defeated: CharacterId list) =
    match fightXpEach world defeated with
    | 0 -> []
    | amount -> grantXp world amount

/// Spend Hit Dice one at a time (rolled, plus Con) while at least half a die's worth of HP is missing.
/// Returns the HP and Hit Dice left.
[<TailCall>]
let rec private spendHitDice (rng: Rng) (character: Character) hp dice =
    if dice > 0 && character.Hp.Max - hp >= character.HitDie / 2 + 1 then
        let _, rolled = Rng.roll rng (Dice.d 1 character.HitDie |> Dice.plus (Sheet.modifier character Constitution))
        // SRD 5.2.1 Short Rest: "You regain Hit Points equal to the total (minimum of 1 Hit Point)" (#88).
        spendHitDice rng character (min character.Hp.Max (hp + max 1 rolled)) (dice - 1)
    else
        hp, dice

/// Rests for the whole party (SRD). Short rest: one hour; spend Hit Dice (rolled, plus Con) while at least
/// half a die's worth of HP is missing; short-rest pools refill. Long rest: eight hours; full HP, all Hit Dice,
/// every pool, one level of Exhaustion removed.
/// Phase 1 rule (docs/rules-cuts.md): with no death saves yet, a character who is Down is stable and wakes on a
/// rest: on a short rest with 1 HP (the SRD's "a stable creature regains 1 HP after 1d4 hours") and may then
/// spend Hit Dice; on a long rest, fully healed. The dead stay dead.
let rest (rng: Rng) (world: World) (kind: RestKind) =
    let members = world.Party |> List.choose world.Characters.TryFind |> List.filter (fun character -> character.Life <> Dead)

    let refill (character: Character) recharges =
        [ for KeyValue(name, resource) in character.Resources do
              if recharges |> List.contains resource.Recharge && resource.Current < resource.Max then
                  ResourceSet(character.Id, name, resource.Max) ]

    // An hour or more of rest ends lying down: a Prone member who is awake gets up (a downed one wakes first; a
    // knocked-out one stays down). The SRD leaves a woken creature Prone; standing costs only movement (#88).
    let standUp (character: Character) =
        [ if character.Conditions.ContainsKey Prone
             && not (character.Life = Alive && character.Conditions.ContainsKey Unconscious) then
              ConditionRemoved(character.Id, Prone) ]

    // The clock moves after the recovery, against the world it leaves, so a condition the recovery already
    // ended (a downed PC's Unconscious) is not removed a second time by expiry (#82).
    let thenTime minutes recovery =
        recovery @ advanceTime (Evolve.fold world recovery) minutes

    match kind with
    | ShortRest ->
        [ for character in members do
              let hp, dice =
                  spendHitDice rng character (if character.Life = Down then 1 else character.Hp.Current) character.HitDice.Current

              if dice <> character.HitDice.Current then
                  HitDiceSet(character.Id, dice)

              if hp <> character.Hp.Current then
                  yield! heal character (hp - character.Hp.Current)

              yield! refill character [ OnShortRest ]
              yield! standUp character ]
        |> thenTime 60
    | LongRest ->
        [ for character in members do
              if character.Hp.Current < character.Hp.Max then
                  yield! heal character (character.Hp.Max - character.Hp.Current)

              if character.HitDice.Current < character.HitDice.Max then
                  HitDiceSet(character.Id, character.HitDice.Max)

              yield! refill character [ OnShortRest; OnLongRest ]
              yield! standUp character

              if character.Exhaustion > 0 then
                  ExhaustionSet(character.Id, character.Exhaustion - 1) ]
        |> thenTime 480

/// Breadth-first search over exits: `seen` holds every place queued so far, `frontier` the queue.
[<TailCall>]
let rec private search (world: World) (toward: LocationId) (seen: Set<LocationId>) (frontier: LocationId list) =
    match frontier with
    | [] -> false
    | here :: _ when here = toward -> true
    | here :: rest ->
        let next =
            world.Locations.TryFind here
            |> Option.map (fun location ->
                location.Exits |> List.map _.To |> List.filter (fun neighbour -> not (Set.contains neighbour seen)))
            |> Option.defaultValue []

        search world toward (Set.union seen (Set.ofList next)) (rest @ next)

let private reachable (world: World) (from: LocationId) (toward: LocationId) =
    search world toward (Set.singleton from) [ from ]

/// Recompute a PC's AC after a change of equipment (NPCs keep their stat block's AC, which may include
/// natural armour).
let private acAfter (world: World) (character: Character) (events: Event list) =
    if character.Kind = NonPlayer then
        events
    else
        let after = events |> List.fold Evolve.evolve world

        match after.Characters.TryFind character.Id with
        | Some updated when Sheet.armorClass after updated <> character.ArmorClass ->
            events @ [ ArmorClassSet(character.Id, Sheet.armorClass after updated) ]
        | _ -> events

// ---------- new things ----------

let private gearItem (world: World) (taken: string -> bool) (owner: CharacterId) (name: string) (kind: ItemKind) =
    let id = Slug.unique (fun slug -> World.idTaken world slug || taken slug) (Slug.ofName name)

    { Id = ItemId id
      Name = name
      Kind = kind
      Description = ""
      Holder = HeldBy owner
      Quantity = 1
      Tags = Set.empty }

/// A new NPC from an SRD stat block (or a commoner), with the stat block's gear equipped and their own extras.
let newNpc (world: World) (spec: NewCharacter) (home: LocationId) (id: CharacterId) =
    let statBlock =
        spec.StatBlock
        |> Option.bind Srd.tryStatBlock
        |> Option.defaultValue Srd.commoner

    let hp = Srd.average statBlock.Hp

    let character =
        { Id = id
          Name = spec.Name
          Kind = NonPlayer
          Concept = spec.Concept
          Visual = spec.Visual
          Description = spec.Description
          Class = None
          Level = 1
          Xp = 0
          Abilities = statBlock.Abilities
          SkillProficiencies = Set.ofList statBlock.Skills
          Expertise = Set.ofList statBlock.Expertise
          SaveProficiencies = Set.ofList statBlock.Saves
          Hp = { Current = hp; Max = hp; Temp = 0 }
          HitDie = statBlock.Hp.Sides
          HitDice = { Current = statBlock.Hp.Count; Max = statBlock.Hp.Count; Recharge = OnLongRest }
          Attacks = statBlock.Attacks
          StatBlock = Some statBlock.Key // the block actually used (a commoner when none or an unknown key was asked for)
          ArmorClass = statBlock.Ac
          Conditions = Map.empty
          Exhaustion = 0
          Life = Alive
          Attitude = spec.Attitude
          Location = home
          Resources = Map.empty
          Equipped = Set.empty
          Gold = 0
          Tags = Set.empty
          Spells = None // no SRD stat block here casts spells
          Concentration = None }

    let wanted =
        [ for key in statBlock.Gear do
              match Srd.tryWeapon key, Srd.tryArmor key with
              | Some weaponData, _ -> weaponData.Name, Weapon key, true
              | None, Some armorData -> armorData.Name, Armor key, true
              | None, None -> ()
          for name in spec.Carrying do
              name, Gear, false ]

    // Each item's id must differ from the character's own (not in the world yet) and from the ids already given
    // to this character's earlier items.
    let kit =
        wanted
        |> List.fold
            (fun (made, taken: Set<string>) (name, kind, equip) ->
                let item = gearItem world taken.Contains id name kind
                (item, equip) :: made, taken.Add(Id.item item.Id))
            ([], Set.singleton (Id.character id))
        |> fst
        |> List.rev

    [ CharacterCreated character
      for item, equip in kit do
          ItemCreated item
          if equip then Equipped(id, item.Id) ]

// ---------- decide one op ----------

let decide (ctx: Ctx) (world: World) (op: Op) : V<Event list> =
    match op with
    | CreateCharacter spec ->
        validation {
            let! id = newId world spec.Name
            and! locationId = place world spec.Place

            and! () =
                require
                    [ notBlank "Name" spec.Name
                      notBlank "Visual" spec.Visual
                      (spec.StatBlock |> Option.forall (Srd.tryStatBlock >> Option.isSome)),
                      $"""unknown stat block; use one of: {Srd.statBlocks |> List.map _.Key |> String.concat ", "}, or null"""
                      // Each carried thing becomes an item with an id from its name.
                      for name in spec.Carrying do
                          Slug.ofName name <> "", $"Carrying: '{name}' is not a name (it gives an empty id)" ]

            return newNpc world spec locationId (CharacterId id)
        }

    | CreateItem spec ->
        validation {
            let! id = newId world spec.Name
            and! newHolder = holder world None spec.Destination

            and! kind =
                let key = spec.SrdKey |> Option.map Slug.ofName

                match spec.Category with
                | ItemCategory.Gear -> Ok Gear
                | ItemCategory.Treasure -> Ok(Treasure(max 0 (defaultArg spec.ValueCp 0)))
                | ItemCategory.Weapon ->
                    key
                    |> Option.bind Srd.tryWeapon
                    |> Option.map (fun weapon -> Weapon weapon.Key)
                    |> Result.requireSome [ $"""a weapon needs an SRD key; use one of: {Srd.weapons |> List.map _.Key |> String.concat ", "}""" ]
                | ItemCategory.Armor ->
                    key
                    |> Option.bind Srd.tryArmor
                    |> Option.map (fun armor -> Armor armor.Key)
                    |> Result.requireSome [ $"""armour needs an SRD key; use one of: {Srd.armor |> List.map _.Key |> String.concat ", "}""" ]

            and! () = require [ notBlank "Name" spec.Name; spec.Quantity >= 1, "Quantity must be at least 1" ]

            return
                [ ItemCreated
                      { Id = ItemId id
                        Name = spec.Name
                        Kind = kind
                        Description = spec.Description
                        Holder = newHolder
                        Quantity = spec.Quantity
                        Tags = Set.empty } ]
        }

    | CreateLocation spec ->
        validation {
            let! id = newId world spec.Name

            and! connect =
                spec.ConnectTo |> Option.traverseResult (place world)

            and! () = require [ notBlank "Name" spec.Name; notBlank "Visual" spec.Visual ]

            let here = LocationId id

            // Entering needs a route from the party's place (#83): the new place must join one the party can reach
            // by exits, here included. That is MoveParty's rule, so it allows exactly what CreateLocation (not
            // entering) followed by MoveParty already allows; joining only "here" would make the one op stricter
            // than the two.
            let! () =
                require
                    [ not spec.PartyEntersNow || connect.IsSome, "the party can only enter a new place connected to a known one"
                      not spec.PartyEntersNow
                      || connect |> Option.forall (reachable world world.PartyLocation),
                      "the party can only enter a new place joined to here or to a place it can reach from here" ]

            return
                [ LocationCreated
                      { Id = here
                        Name = spec.Name
                        Description = spec.Description
                        Visual = spec.Visual
                        Exits = []
                        Tags = Set.empty }
                  match connect with
                  | Some from ->
                      ExitAdded(from, { To = here; Label = spec.WayThere; Tags = Set.empty })
                      ExitAdded(here, { To = from; Label = spec.WayBack; Tags = Set.empty })
                  | None -> ()
                  if spec.PartyEntersNow then
                      PartyMoved(here, world.Party) ]
        }

    | AddExit(from, toward, label) ->
        validation {
            let! origin = findLocation world from
            and! endpoint = findLocation world toward
            and! () = require [ notBlank "label" label ]

            do!
                require
                    [ origin.Id <> endpoint.Id, "an exit cannot lead to the same place"
                      not (origin.Exits |> List.exists (fun exit -> exit.To = endpoint.Id)),
                      $"{origin.Name} already has an exit to {endpoint.Name}" ]

            return [ ExitAdded(origin.Id, { To = endpoint.Id; Label = label; Tags = Set.empty }) ]
        }

    | MoveCharacter(who, toward) ->
        validation {
            let! character = findCharacter world who
            and! destination = place world toward

            do!
                require
                    [ character.Kind = NonPlayer, $"{character.Name} is in the party; the party moves together (MoveParty)"
                      alive character ]

            return [ CharacterMoved(character.Id, destination) ]
        }

    | MoveParty toward ->
        validation {
            let! destination = findLocation world toward

            do!
                require
                    [ destination.Id <> world.PartyLocation, "the party is already there"
                      reachable world world.PartyLocation destination.Id,
                      $"no route from here to {destination.Name}; create or connect it first" ]

            return [ PartyMoved(destination.Id, world.Party) ]
        }

    | TransferItem(id, toward) ->
        validation {
            let! item = findItem world id
            let! newHolder = holder world (Some id) toward

            // An item changes hands only within one place (#54): a reward is not handed over by someone elsewhere.
            do!
                match placeOf world Set.empty item.Holder, placeOf world Set.empty newHolder with
                | Some from, Some into when from <> into ->
                    let (Destination target) = toward

                    Error
                        [ $"{item.Name} is at {placeName world from} but '{target}' is at {placeName world into}; "
                          + "an item changes hands only within one place (move someone there first)" ]
                | _ -> Ok()

            let unequip =
                [ for character in world.Characters.Values do
                      if character.Equipped.Contains item.Id && newHolder <> HeldBy character.Id then
                          Unequipped(character.Id, item.Id) ]

            let events = unequip @ [ ItemTransferred(item.Id, newHolder) ]

            // The one who let go of it may have lost armour: recompute their AC.
            let previousHolder =
                option {
                    let! owner = unequip |> List.tryPick (function Unequipped(owner, _) -> Some owner | _ -> None)
                    return! world.Characters.TryFind owner
                }

            return
                previousHolder
                |> Option.map (fun holder -> acAfter world holder events)
                |> Option.defaultValue events
        }

    | DestroyItem(id, reason) ->
        validation {
            let! item = findItem world id

            let wearers = world.Characters.Values |> Seq.filter _.Equipped.Contains(item.Id) |> Seq.toList
            let unequip = wearers |> List.map (fun character -> Unequipped(character.Id, item.Id))

            // What was inside stays in the world: it falls to whoever or wherever held the container.
            let spilled =
                world.Items.Values
                |> Seq.filter (fun content -> content.Holder = InContainer item.Id && not (content.Tags.Contains "destroyed"))
                |> Seq.map (fun content -> ItemTransferred(content.Id, item.Holder))
                |> Seq.toList

            // Whoever wore it (a shield, armour) may have a new AC.
            return
                wearers
                |> List.fold (fun events wearer -> acAfter world wearer events) (unequip @ spilled @ [ ItemDestroyed(item.Id, reason) ])
        }

    | Damage(who, reason, severity, damageType) ->
        validation {
            let! character = findCharacter world who

            do!
                require
                    [ alive character
                      not (ctx.AttackedThisPage.Contains who),
                      $"{character.Name} was attacked this page and that damage is already applied; Damage is for hazards" ]

            let level = if character.Kind = PlayerCharacter then character.Level else partyLevel world
            let _, amount = Rng.roll ctx.Rng (Srd.hazardDamage severity level)
            return damageRolled ctx.Rng world character amount damageType reason
        }

    | Fall(who, feet, reason) ->
        validation {
            let! character = findCharacter world who
            do! require [ alive character; feet >= 0, "Feet must not be negative" ]

            match Srd.fallDamage feet with
            | None -> return [] // under 10 feet: no damage (SRD)
            | Some dice ->
                let _, amount = Rng.roll ctx.Rng dice
                let hurt = damageRolled ctx.Rng world character amount Bludgeoning reason

                let dead =
                    hurt
                    |> List.exists (function
                        | LifeChanged(_, Dead) -> true
                        | _ -> false)

                // The SRD's fall leaves a creature that took damage Prone (going Down already adds it).
                let proneAlready =
                    hurt
                    |> List.exists (function
                        | ConditionAdded(_, Prone, _) -> true
                        | _ -> false)

                return
                    if dead || proneAlready || character.Conditions.ContainsKey Prone then
                        hurt
                    else
                        hurt @ [ ConditionAdded(character.Id, Prone, None) ]
        }

    | Heal(who, _, size) ->
        validation {
            let! character = findCharacter world who
            do! require [ alive character; character.Hp.Current < character.Hp.Max, $"{character.Name} is not hurt" ]

            let amount =
                match Srd.healDice size with
                | Some dice -> snd (Rng.roll ctx.Rng dice)
                | None -> character.Hp.Max - character.Hp.Current

            return heal character amount
        }

    | AddCondition(who, condition, minutes) ->
        validation {
            let! character = findCharacter world who

            do!
                require
                    [ alive character
                      minutes |> Option.forall (fun duration -> duration > 0),
                      "minutes must be positive (or null for until removed)" ]

            // A downed PC is unconscious until healed (#82): a timed Unconscious on them keeps no expiry, or the
            // clock would wake them at 0 HP. Accepted rather than refused, so no repair round for a harmless op.
            let until =
                if condition = Unconscious && character.Life = Down then
                    None
                else
                    minutes |> Option.map (fun duration -> GameTime(World.minutes world.Clock + duration))

            // In a fight a duration counts rounds, not minutes (docs/combat-rounds.md §8.3, #103): 10 rounds a minute,
            // ending after round `current + 10m`; the condition carries no minute expiry while the timer runs.
            let roundTimer =
                match world.Combat, minutes, until with
                | Some combat, Some duration, Some _ ->
                    Some { Who = character.Id; Condition = condition; EndsAfterRound = combat.Round + 10 * duration }
                | _ -> None

            return
                [ yield ConditionAdded(character.Id, condition, (if roundTimer.IsSome then None else until))
                  yield! roundTimer |> Option.map RoundTimerSet |> Option.toList
                  // SRD 5.2.1 Unconscious: "You have the Incapacitated and Prone conditions"; Prone stays after (#88).
                  if condition = Unconscious && not (character.Conditions.ContainsKey Prone) then
                      yield ConditionAdded(character.Id, Prone, None) ]
        }

    | RemoveCondition(who, condition) ->
        validation {
            let! character = findCharacter world who

            do!
                require
                    [ character.Conditions.ContainsKey condition, $"{character.Name} is not {condition}"
                      not (condition = Unconscious && character.Life = Down),
                      $"{character.Name} is down at 0 HP; heal them instead"
                      // SRD 5.2.1 Unconscious: a downed PC is Prone until they wake (#94).
                      not (condition = Prone && character.Life = Down),
                      $"{character.Name} is down and unconscious, so stays Prone; heal them first" ]

            return [ ConditionRemoved(character.Id, condition) ]
        }

    | AddExhaustion(who, levels) ->
        validation {
            let! character = findCharacter world who
            do! require [ alive character; levels <> 0, "levels must not be zero" ]
            let level = max 0 (min 6 (character.Exhaustion + levels))

            // Removing a level at 0 (or adding one at 6) changes nothing: no event (#88).
            return
                [ if level <> character.Exhaustion then
                      ExhaustionSet(character.Id, level)
                  if level = 6 && character.Exhaustion <> 6 then
                      LifeChanged(character.Id, Dead) ]
        }

    | SetAttitude(who, attitude) ->
        validation {
            let! character = findCharacter world who
            do!
                require
                    [ character.Kind = NonPlayer, "attitude is for NPCs"
                      character.Attitude <> attitude, $"{character.Name} is already {attitude}" ]

            return [ AttitudeChanged(character.Id, attitude) ]
        }

    // Tags and fact keys are normalised to slugs ("climb_path" -> "climb-path") rather than rejected.
    | SetTag(target, tag) ->
        validation {
            let tag = Slug.ofName tag
            let! () = entityExists world target

            and! () =
                require
                    [ Slug.isValid tag, "tag must be a short word or phrase like 'locked'"
                      // On an item, "destroyed" hides it from everything (ItemDestroyed); only DestroyItem sets it.
                      not (target.IsItem && tag = "destroyed"), "to destroy an item use DestroyItem" ]
            return [ TagSet(target, tag) ]
        }

    | RemoveTag(target, tag) ->
        validation {
            let tag = Slug.ofName tag
            let! () = entityExists world target
            return [ TagRemoved(target, tag) ]
        }

    | SetFact(key, value) ->
        validation {
            let key = Slug.ofName key
            do! require [ Slug.isValid key, "fact key must be a short word or phrase"; notBlank "value" value ]
            return [ FactSet(key, value) ]
        }

    | AddLore text ->
        validation {
            do! require [ notBlank "text" text ]
            return [ LoreAdded text ]
        }

    | StartQuest(title, goal) ->
        validation {
            let! id = newId world title
            and! () = require [ notBlank "title" title; notBlank "goal" goal ]

            return
                [ QuestStarted
                      { Id = QuestId id
                        Title = title
                        Goal = goal
                        Notes = []
                        Status = Active } ]
        }

    | UpdateQuest(id, note) ->
        validation {
            let! quest = findQuest world id
            do! require [ quest.Status = Active, $"'{quest.Title}' is over"; notBlank "note" note ]
            return [ QuestNoted(quest.Id, note) ]
        }

    | CompleteQuest(id, outcome)
    | FailQuest(id, outcome) ->
        validation {
            let! quest = findQuest world id
            do! require [ quest.Status = Active, $"'{quest.Title}' is already over"; notBlank "outcome" outcome ]

            let status =
                match op with
                | CompleteQuest _ -> Completed outcome
                | _ -> Failed outcome

            return [ QuestEnded(quest.Id, status) ]
        }

    | AdvanceTime minutes ->
        validation {
            do! require [ minutes > 0 && minutes <= 60 * 24 * 30, "minutes must be between 1 and 43200 (30 days)" ]
            return advanceTime world minutes
        }

    | SetWeather weather ->
        validation {
            do! require [ notBlank "weather" weather ]
            return [ WeatherSet weather ]
        }

    | AwardXp(reason, size) ->
        validation {
            do! require [ notBlank "reason" reason; not world.Party.IsEmpty, "there is no party" ]
            return awardXp world size
        }

    | Equip(who, id) ->
        validation {
            let! character = findCharacter world who
            and! item = findItem world id

            do!
                require
                    [ item.Holder = HeldBy character.Id, $"{character.Name} is not holding {item.Name}"
                      not (character.Equipped.Contains item.Id), $"{item.Name} is already equipped"
                      (match item.Kind with
                       | Weapon _
                       | Armor _ -> true
                       | _ -> false),
                      $"{item.Name} is not a weapon or armour" ]

            // One suit of armour and one shield at a time: equipping replaces.
            let sameSlot (other: Item) =
                match item, other with
                | Sheet.ShieldItem _, Sheet.ShieldItem _
                | Sheet.BodyArmorItem _, Sheet.BodyArmorItem _ -> true
                | _ -> false

            let replaced =
                Sheet.equippedItems world character
                |> List.filter sameSlot
                |> List.map (fun other -> Unequipped(character.Id, other.Id))

            return acAfter world character (replaced @ [ Equipped(character.Id, item.Id) ])
        }

    | Unequip(who, id) ->
        validation {
            let! character = findCharacter world who
            and! item = findItem world id
            do! require [ character.Equipped.Contains item.Id, $"{item.Name} is not equipped" ]
            return acAfter world character [ Unequipped(character.Id, item.Id) ]
        }

    | SpendResource(who, name, amount) ->
        validation {
            let! character = findCharacter world who

            let! resource =
                character.Resources.TryFind name
                |> Result.requireSome [ $"""{character.Name} has no resource '{name}' (has: {character.Resources.Keys |> String.concat ", "})""" ]

            do!
                require
                    [ amount > 0, "amount must be positive"
                      resource.Current >= amount, $"{character.Name} has only {resource.Current} {name}" ]

            return [ ResourceSet(character.Id, name, resource.Current - amount) ]
        }

    | ChangeGold(who, cp) ->
        validation {
            let! character = findCharacter world who
            do!
                require [ cp <> 0, "cp must not be zero"; character.Gold + cp >= 0, $"{character.Name} has only {character.Gold} cp" ]

            return [ GoldChanged(character.Id, cp) ]
        }

    | UpdateDescription(target, text) ->
        validation {
            let! () = entityExists world target

            and! () =
                require
                    [ notBlank "text" text
                      (match target with
                       | Location _ -> false
                       | _ -> true),
                      "a place keeps its description; mark lasting changes with SetTag (e.g. 'flooded', 'burned') or SetFact" ]

            return [ DescriptionUpdated(target, text) ]
        }

/// Apply ops in order, each against the world left by the ones before. Rejected ops change nothing.
let applyOps (ctx: Ctx) (world: World) (ops: Op list) =
    let folder (world, events, rejections) op =
        match decide ctx world op with
        | Ok decided ->
            // Concentration ends for anyone the op left unable to act (#24): a condition, a fall to 0 HP.
            let decided = decided @ Spellcasting.lapses (Evolve.fold world decided)
            Evolve.fold world decided, events @ decided, rejections
        | Error errors -> world, events, rejections @ [ { Op = op; Errors = errors } ]

    ops |> List.fold folder (world, [], [])

// ---------- spellcasting (#24, SRD 5.2.1) ----------

/// A request to cast a spell. Code-side only: the model-facing order that makes one arrives with the wiring ticket.
type Cast =
    { Caster: CharacterId
      Spell: string // SRD key, e.g. "fire-bolt"
      SlotLevel: int option // None: the spell's own level (a Warlock always casts at their pact slot level)
      Targets: CharacterId list }

/// What a cast rolled and did. `SlotLevel` is 0 for a cantrip.
type CastOutcome =
    { Rolls: RollResult list
      Events: Event list
      SlotLevel: int }

/// The cantrip tier at a character level: damage dice (or beams) at levels 1, 5, 11 and 17 (SRD "Cantrip Upgrade").
let cantripTier (level: int) =
    1 + (if level >= 5 then 1 else 0) + (if level >= 11 then 1 else 0) + (if level >= 17 then 1 else 0)

/// Dice grown by `steps` of the spell's scaling.
let private scaled (scaling: Spells.Scaling) (steps: int) (dice: Dice) =
    match scaling with
    | Spells.ExtraDice extra ->
        { dice with
            Count = dice.Count + extra.Count * steps
            Bonus = dice.Bonus + extra.Bonus * steps }
    | _ -> dice

/// The slot a cast spends: its level and pool, or (0, None) for a cantrip.
let private slotFor (character: Character) (entry: Spells.ClassCasting) (spell: Spells.SpellData) (asked: int option) =
    if spell.Level = 0 then
        match asked with
        | None
        | Some 0 -> Ok(0, None)
        | Some _ -> Error [ $"{spell.Name} is a cantrip and needs no spell slot" ]
    else
        let level, pool =
            match entry.Kind with
            | Spells.PactCaster -> Spellcasting.pactSlotLevel character.Level, Spellcasting.pactPool
            | Spells.FullCaster
            | Spells.HalfCaster ->
                let level = defaultArg asked spell.Level
                level, Spellcasting.slotPool level

        let left = character.Resources.TryFind pool |> Option.map _.Current |> Option.defaultValue 0

        require
            [ entry.Kind <> Spells.PactCaster || asked |> Option.forall ((=) level),
              $"{character.Name}'s pact slots are level {level}"
              level >= spell.Level, $"{spell.Name} needs a level {spell.Level} spell slot or higher"
              level <= 9, "spell slots go up to level 9"
              left >= 1, $"{character.Name} has no level {level} spell slot left" ]
        |> Result.map (fun () -> level, Some pool)

/// Conditions a spell imposes on one creature, and those its Concentration holds. Held conditions have no clock of
/// their own: they end with the Concentration. Others last the spell's duration (an instantaneous spell's, such as
/// Color Spray's "until the end of your next turn", one round): round timers in a fight, minutes outside one.
let private impose (world: World) (spell: Spells.SpellData) (bearer: Character) (conditions: Condition list) =
    let fresh = conditions |> List.filter (bearer.Conditions.ContainsKey >> not)

    let span =
        match spell.Duration with
        | Spells.For span -> span
        | Spells.Instantaneous
        | Spells.UntilDispelled -> Spells.Rounds 1

    let events =
        [ for condition in fresh do
              match spell.Concentration, world.Combat with
              | true, _ -> ConditionAdded(bearer.Id, condition, None)
              | false, Some combat ->
                  ConditionAdded(bearer.Id, condition, None)

                  RoundTimerSet
                      { Who = bearer.Id
                        Condition = condition
                        EndsAfterRound = combat.Round + Spellcasting.roundsOf span }
              | false, None ->
                  ConditionAdded(bearer.Id, condition, Some(GameTime(World.minutes world.Clock + Spellcasting.minutesOf span))) ]

    let holds =
        if spell.Concentration then
            fresh |> List.map (fun condition -> { Bearer = bearer.Id; Effect = condition })
        else
            []

    events, holds

/// An NPC hit by a harmful spell turns Hostile, as one attacked does (Mechanics.strike).
let private provoked (target: Character) =
    [ if target.Kind = NonPlayer && target.Attitude <> Hostile then
          AttitudeChanged(target.Id, Hostile) ]

/// The rolls, events and held conditions of a cast so far, and the world they leave.
type private Resolving =
    { World: World
      Rolls: RollResult list
      Events: Event list
      Holds: HeldCondition list }

let private push (state: Resolving) (rolls: RollResult list) (events: Event list) (holds: HeldCondition list) =
    { World = Evolve.fold state.World events
      Rolls = state.Rolls @ rolls
      Events = state.Events @ events
      Holds = state.Holds @ holds }

/// Cast a spell (SRD 5.2.1 Spellcasting). Refused unless the caster can act, knows the spell (cantrips included) and
/// is not in armour they lack training with, a slot of the spell's level or higher is left (a Warlock's pact slot),
/// and the targets suit the spell (present, not dead, no more than it allows). Then the slot is spent, a new
/// Concentration spell ends the old one, and code rolls the effect: spell attacks with the spell attack bonus
/// (`Checks.attackWithLine`), saves against the spell save DC (one damage roll for every target), healing, Magic
/// Missile's darts. A `Narrated` spell rolls nothing. Targets who take damage roll for their own Concentration.
let cast (rng: Rng) (world: World) (request: Cast) : V<CastOutcome> =
    validation {
        let! caster = findCharacter world request.Caster

        let! spell =
            Spells.tryFind request.Spell
            |> Result.requireSome [ $"'{request.Spell}' is not an SRD spell of levels 0 to 3" ]

        let! entry =
            Sheet.casting caster
            |> Result.requireSome [ $"{caster.Name} casts no spells" ]

        do!
            require
                [ Sheet.canAct caster, $"{caster.Name} cannot act right now"
                  caster.Spells |> Option.exists _.Contains(spell.Key),
                  $"""{caster.Name} does not know {spell.Name} (knows: {caster.Spells |> Option.defaultValue Set.empty |> String.concat ", "})"""
                  // SRD 5.2.1 Armor Training: without training, "you can't cast spells" (#85).
                  not (Sheet.wearsUntrainedArmor world caster),
                  $"{caster.Name} cannot cast spells in armour they are not trained with" ]

        let! slotLevel, pool = slotFor caster entry spell request.SlotLevel
        let steps = if spell.Level = 0 then cantripTier caster.Level - 1 else slotLevel - spell.Level

        let rays =
            match spell.Effect, spell.Scaling with
            | Spells.SpellAttack attack, Spells.ExtraRay -> attack.Rays + steps
            | Spells.SpellAttack attack, _ -> attack.Rays
            | Spells.AutoHit(_, darts), Spells.ExtraRay -> darts + steps
            | Spells.AutoHit(_, darts), _ -> darts
            | _ -> 0

        let allowed =
            match spell.Targets, spell.Effect with
            | Spells.SelfOnly, _ -> 1
            | _, (Spells.SpellAttack _ | Spells.AutoHit _) -> rays
            | Spells.Creatures count, _ -> count + (if spell.Scaling = Spells.ExtraTarget then steps else 0)
            | Spells.Area, _ -> System.Int32.MaxValue

        let targets = request.Targets |> List.map (fun id -> id, world.Characters.TryFind id)
        let resolved = spell.Effect <> Spells.Narrated

        do!
            require
                [ List.distinct request.Targets = request.Targets, "a target is named twice"
                  spell.Targets <> Spells.SelfOnly || request.Targets |> List.forall ((=) caster.Id),
                  $"{spell.Name} affects only its caster"
                  request.Targets.Length <= allowed, $"{spell.Name} can affect at most {allowed} here"
                  not resolved || spell.Targets = Spells.SelfOnly || not request.Targets.IsEmpty,
                  $"{spell.Name} needs a target" ]

        do!
            targets
            |> List.collect (fun (id, found) ->
                match found with
                | None -> [ false, $"no character with id '{Id.character id}'" ]
                | Some target ->
                    [ target.Location = caster.Location, $"{target.Name} is not here"
                      not resolved || target.Life <> Dead, $"{target.Name} is dead" ])
            |> require

        // The slot, then the end of an older Concentration (SRD: it ends "the moment you start casting" another).
        let opening =
            [ match pool with
              | Some name -> ResourceSet(caster.Id, name, caster.Resources[name].Current - 1)
              | None -> ()
              if spell.Concentration then
                  yield! Spellcasting.endConcentration world caster $"cast {spell.Name}" ]

        let start =
            { World = Evolve.fold world opening
              Rolls = []
              Events = opening
              Holds = [] }

        let current (state: Resolving) id = state.World.Characters[id]
        let reason = $"{caster.Name}'s {spell.Name}"
        // In the self-only case the caster is the target.
        let aimed = if request.Targets.IsEmpty && spell.Targets = Spells.SelfOnly then [ caster.Id ] else request.Targets

        let hurt (state: Resolving) (target: Character) amount damageType =
            if amount > 0 && target.Life <> Dead then
                damageRolled rng state.World target amount damageType reason
            else
                []

        let resolvedState =
            match spell.Effect with
            | Spells.Narrated -> push start [ Unrolled caster.Id ] [] []
            | Spells.SpellAttack attack ->
                let line =
                    { Name = spell.Name
                      ToHit = Sheet.spellAttackBonus caster |> Option.defaultValue 0
                      Damage =
                        scaled spell.Scaling steps attack.Damage.Dice
                        |> Dice.plus (if attack.Damage.AddModifier then Sheet.modifier caster entry.Ability else 0)
                      DamageType = attack.Damage.Type
                      Ranged = not attack.Melee }

                List.init rays (fun ray -> aimed[ray % aimed.Length])
                |> List.fold
                    (fun state targetId ->
                        let target = current state targetId

                        if target.Life = Dead then
                            state
                        else
                            let roll, damageType = Checks.attackWithLine rng state.World (current state caster.Id) target line []

                            match roll with
                            | Attacked(_, _, _, _, _, true, _, amount) ->
                                let damaged = hurt state target amount damageType
                                let afterHit = Evolve.fold state.World damaged
                                let conditions, holds = impose afterHit spell afterHit.Characters[targetId] attack.OnHit
                                let drained = if attack.Drain then heal afterHit.Characters[caster.Id] (amount / 2) else []
                                push state [ roll ] (damaged @ conditions @ drained @ provoked target) holds
                            | _ -> push state [ roll ] (provoked target) [])
                    start
            | Spells.ForcedSave save ->
                let dc = Sheet.spellSaveDc caster |> Option.defaultValue 10

                // SRD: a spell that damages several targets at once rolls its damage once for all of them.
                let rolled =
                    save.Damage
                    |> Option.map (fun damage -> snd (Rng.roll rng (scaled spell.Scaling steps damage.Dice)), damage.Type)

                aimed
                |> List.fold
                    (fun state targetId ->
                        let target = current state targetId

                        if target.Life = Dead then
                            state
                        else
                            let roll = Checks.checkDc rng state.World target (SavingThrow save.Ability) dc Normal

                            let saved =
                                match roll with
                                | Checked(_, _, _, _, success) -> success
                                | _ -> false

                            let damaged =
                                match rolled with
                                | Some(amount, damageType) when not saved -> hurt state target amount damageType
                                | Some(amount, damageType) when save.Half -> hurt state target (amount / 2) damageType
                                | _ -> []

                            let afterDamage = Evolve.fold state.World damaged
                            let bearer = afterDamage.Characters[targetId]

                            let conditions, holds =
                                if saved || bearer.Life = Dead then [], [] else impose afterDamage spell bearer save.OnFail

                            // Charm alone does not anger (Charm Person); harm does.
                            let angered = if save.Damage.IsSome || save.OnFail <> [ Charmed ] then provoked target else []
                            push state [ roll ] (damaged @ conditions @ angered) holds)
                    start
            | Spells.AutoHit(damage, _) ->
                let dice = scaled spell.Scaling steps damage.Dice

                // Each dart rolls its own damage; a target's darts land together.
                let darts =
                    List.init rays (fun dart -> aimed[dart % aimed.Length], snd (Rng.roll rng dice))
                    |> List.groupBy fst
                    |> List.map (fun (id, hits) -> id, hits |> List.sumBy snd)

                darts
                |> List.fold
                    (fun state (targetId, amount) ->
                        let target = current state targetId
                        push state [] (hurt state target amount damage.Type @ provoked target) [])
                    start
            | Spells.Healing(dice, addModifier) ->
                let bonus = if addModifier then Sheet.modifier caster entry.Ability else 0

                aimed
                |> List.fold
                    (fun state targetId ->
                        let _, amount = Rng.roll rng (scaled spell.Scaling steps dice |> Dice.plus bonus)
                        push state [] (heal (current state targetId) (max 0 amount)) [])
                    start

        // Anyone the spell incapacitated loses their own Concentration; then the new one, if the caster can hold it.
        let lapsed = Spellcasting.lapses resolvedState.World

        let concentration =
            [ yield! lapsed
              if spell.Concentration && Sheet.canAct (current resolvedState caster.Id) then
                  ConcentrationStarted(
                      caster.Id,
                      { Spell = spell.Key
                        Until = Spellcasting.until world spell.Duration
                        Holds = resolvedState.Holds }
                  ) ]

        return
            { CastOutcome.Rolls = resolvedState.Rolls
              Events = resolvedState.Events @ concentration
              SlotLevel = slotLevel }
    }
