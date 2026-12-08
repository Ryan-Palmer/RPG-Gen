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

let private character (world: World) id =
    find "character" world.Characters.TryFind Id.character id

let private item (world: World) id =
    find
        "item"
        (fun key -> world.Items.TryFind key |> Option.filter (fun thing -> not (thing.Tags.Contains "destroyed")))
        Id.item
        id

let private location (world: World) id =
    find "location" world.Locations.TryFind Id.location id

let private quest (world: World) id = find "quest" world.Quests.TryFind Id.quest id

let private require (rules: (bool * string) list) : V<unit> =
    match rules |> List.filter (fst >> not) |> List.map snd with
    | [] -> Ok()
    | errors -> Error errors

let private notBlank field (text: string) = not (System.String.IsNullOrWhiteSpace text), $"{field} must not be empty"

let private alive (person: Character) = person.Life <> Dead, $"{person.Name} is dead"

let private entityExists (world: World) =
    function
    | Character id -> character world id |> Validation.map ignore
    | Item id -> item world id |> Validation.map ignore
    | Location id -> location world id |> Validation.map ignore
    | Quest id -> quest world id |> Validation.map ignore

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
    | _ -> location world (LocationId text) |> Validation.map _.Id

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
                item world (ItemId text)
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

let private newId (world: World) (name: string) =
    let slug = Slug.ofName name
    if slug = "" then Error [ $"'{name}' gives an empty id" ] else Ok(Slug.unique (World.idTaken world) slug)

// ---------- shared consequences ----------

let partyLevel (world: World) =
    match world.Party |> List.choose world.Characters.TryFind with
    | [] -> 1
    | members -> members |> List.averageBy (fun person -> float person.Level) |> round |> int

/// HP after damage (temporary HP first), and what that does to life: a PC at 0 HP goes Down (unconscious);
/// damage that leaves at least the HP maximum still to take kills outright; an NPC at 0 HP dies.
let damage (person: Character) (amount: int) (damageType: DamageType) (reason: string) =
    let fromTemp = min person.Hp.Temp amount
    let rest = amount - fromTemp
    let current = max 0 (person.Hp.Current - rest)
    let overflow = rest - person.Hp.Current
    let hp = { person.Hp with Temp = person.Hp.Temp - fromTemp; Current = current }

    [ Damaged(person.Id, amount, damageType, reason, hp)
      if current = 0 && person.Life = Alive then
          if person.Kind = NonPlayer || overflow >= person.Hp.Max then
              LifeChanged(person.Id, Dead)
          else
              LifeChanged(person.Id, Down)
              ConditionAdded(person.Id, Unconscious, None)
      elif current = 0 && person.Life = Down && person.Kind = PlayerCharacter && overflow >= person.Hp.Max then
          LifeChanged(person.Id, Dead) ]

let heal (person: Character) (amount: int) =
    let hp = { person.Hp with Current = min person.Hp.Max (person.Hp.Current + amount) }

    [ Healed(person.Id, amount, hp)
      if person.Life = Down && hp.Current > 0 then
          LifeChanged(person.Id, Alive)
          ConditionRemoved(person.Id, Unconscious) ]

/// Conditions whose time is up when the clock reaches `now`.
let expiries (world: World) (now: int) =
    [ for person in world.Characters.Values do
          for KeyValue(condition, until) in person.Conditions do
              match until with
              | Some(GameTime expiresAt) when expiresAt <= now -> ConditionRemoved(person.Id, condition)
              | _ -> () ]

let advanceTime (world: World) (minutes: int) =
    TimeAdvanced minutes :: expiries world (World.minutes world.Clock + minutes)

/// XP for every living party member, and any level-ups it brings.
let awardXp (world: World) (size: XpAward) =
    let amount = Srd.xpAward size (partyLevel world)

    [ for person in world.Party |> List.choose world.Characters.TryFind do
          if person.Life <> Dead then
              XpGained(person.Id, amount)
              let newLevel = min 20 (Srd.levelForXp (person.Xp + amount))
              let gain = Sheet.hpPerLevel person

              // Only a character who is up feels the new strength now; a downed one gains the maximum.
              let grow (hp: Hp) =
                  { hp with
                      Max = hp.Max + gain
                      Current = (if person.Life = Alive then hp.Current + gain else hp.Current) }

              yield!
                  [ person.Level + 1 .. newLevel ]
                  |> List.scan (fun (_, hp) level -> level, grow hp) (person.Level, person.Hp)
                  |> List.tail
                  |> List.map (fun (level, hp) -> LevelGained(person.Id, level, hp)) ]

/// Spend Hit Dice one at a time (rolled, plus Con) while at least half a die's worth of HP is missing.
/// Returns the HP and Hit Dice left.
[<TailCall>]
let rec private spendHitDice (rng: Rng) (person: Character) hp dice =
    if dice > 0 && person.Hp.Max - hp >= person.HitDie / 2 + 1 then
        let _, rolled = Rng.roll rng (Dice.d 1 person.HitDie |> Dice.plus (Sheet.modifier person Constitution))
        spendHitDice rng person (min person.Hp.Max (hp + max 0 rolled)) (dice - 1)
    else
        hp, dice

/// Rests for the whole party (SRD). Short rest: one hour; spend Hit Dice (rolled, plus Con) while at least
/// half a die's worth of HP is missing; short-rest pools refill. Long rest: eight hours; full HP, all Hit Dice,
/// every pool, one level of Exhaustion removed.
/// Phase 1 rule (docs/rules-cuts.md): with no death saves yet, a character who is Down is stable and wakes on a
/// rest: on a short rest with 1 HP (the SRD's "a stable creature regains 1 HP after 1d4 hours") and may then
/// spend Hit Dice; on a long rest, fully healed. The dead stay dead.
let rest (rng: Rng) (world: World) (kind: RestKind) =
    let members = world.Party |> List.choose world.Characters.TryFind |> List.filter (fun person -> person.Life <> Dead)

    let refill (person: Character) recharges =
        [ for KeyValue(name, resource) in person.Resources do
              if recharges |> List.contains resource.Recharge && resource.Current < resource.Max then
                  ResourceSet(person.Id, name, resource.Max) ]

    match kind with
    | ShortRest ->
        [ for person in members do
              let hp, dice =
                  spendHitDice rng person (if person.Life = Down then 1 else person.Hp.Current) person.HitDice.Current

              if dice <> person.HitDice.Current then
                  HitDiceSet(person.Id, dice)

              if hp <> person.Hp.Current then
                  yield! heal person (hp - person.Hp.Current)

              yield! refill person [ OnShortRest ]
          yield! advanceTime world 60 ]
    | LongRest ->
        [ for person in members do
              if person.Hp.Current < person.Hp.Max then
                  yield! heal person (person.Hp.Max - person.Hp.Current)

              if person.HitDice.Current < person.HitDice.Max then
                  HitDiceSet(person.Id, person.HitDice.Max)

              yield! refill person [ OnShortRest; OnLongRest ]

              if person.Exhaustion > 0 then
                  ExhaustionSet(person.Id, person.Exhaustion - 1)
          yield! advanceTime world 480 ]

/// Breadth-first search over exits: `seen` holds every place queued so far, `frontier` the queue.
[<TailCall>]
let rec private search (world: World) (toward: LocationId) (seen: Set<LocationId>) (frontier: LocationId list) =
    match frontier with
    | [] -> false
    | here :: _ when here = toward -> true
    | here :: rest ->
        let next =
            world.Locations.TryFind here
            |> Option.map (fun site ->
                site.Exits |> List.map _.To |> List.filter (fun neighbour -> not (Set.contains neighbour seen)))
            |> Option.defaultValue []

        search world toward (Set.union seen (Set.ofList next)) (rest @ next)

let private reachable (world: World) (from: LocationId) (toward: LocationId) =
    search world toward (Set.singleton from) [ from ]

/// Recompute a PC's AC after a change of equipment (NPCs keep their stat block's AC, which may include
/// natural armour).
let private acAfter (world: World) (person: Character) (events: Event list) =
    if person.Kind = NonPlayer then
        events
    else
        let after = events |> List.fold Evolve.evolve world

        match after.Characters.TryFind person.Id with
        | Some updated when Sheet.armorClass after updated <> person.ArmorClass ->
            events @ [ ArmorClassSet(person.Id, Sheet.armorClass after updated) ]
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
let newNpc (world: World) (spec: NewCharacter) (location: LocationId) (id: CharacterId) =
    let statBlock =
        spec.StatBlock
        |> Option.bind Srd.tryStatBlock
        |> Option.defaultValue Srd.commoner

    let hp = Srd.average statBlock.Hp

    let person =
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
          ArmorClass = statBlock.Ac
          Conditions = Map.empty
          Exhaustion = 0
          Life = Alive
          Attitude = spec.Attitude
          Location = location
          Resources = Map.empty
          Equipped = Set.empty
          Gold = 0
          Tags = Set.empty }

    let wanted =
        [ for key in statBlock.Gear do
              match Srd.tryWeapon key, Srd.tryArmor key with
              | Some weaponData, _ -> weaponData.Name, Weapon key, true
              | None, Some armorData -> armorData.Name, Armor key, true
              | None, None -> ()
          for name in spec.Carrying do
              name, Gear, false ]

    // Each item's id must differ from the ids already given to this character's earlier items.
    let kit =
        wanted
        |> List.fold
            (fun (made, taken: Set<string>) (name, kind, equip) ->
                let thing = gearItem world taken.Contains id name kind
                (thing, equip) :: made, taken.Add(Id.item thing.Id))
            ([], Set.empty)
        |> fst
        |> List.rev

    [ CharacterCreated person
      for thing, equip in kit do
          ItemCreated thing
          if equip then Equipped(id, thing.Id) ]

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
                      $"""unknown stat block; use one of: {Srd.statBlocks |> List.map _.Key |> String.concat ", "}, or null""" ]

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

            let! () =
                require [ not spec.PartyEntersNow || connect.IsSome, "the party can only enter a new place connected to a known one" ]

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
            let! origin = location world from
            and! endpoint = location world toward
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
            let! person = character world who
            and! destination = place world toward

            do!
                require
                    [ person.Kind = NonPlayer, $"{person.Name} is in the party; the party moves together (MoveParty)"
                      alive person ]

            return [ CharacterMoved(person.Id, destination) ]
        }

    | MoveParty toward ->
        validation {
            let! destination = location world toward

            do!
                require
                    [ destination.Id <> world.PartyLocation, "the party is already there"
                      reachable world world.PartyLocation destination.Id,
                      $"no route from here to {destination.Name}; create or connect it first" ]

            return [ PartyMoved(destination.Id, world.Party) ]
        }

    | TransferItem(id, toward) ->
        validation {
            let! thing = item world id
            let! newHolder = holder world (Some id) toward

            let unequip =
                [ for person in world.Characters.Values do
                      if person.Equipped.Contains thing.Id && newHolder <> HeldBy person.Id then
                          Unequipped(person.Id, thing.Id) ]

            let events = unequip @ [ ItemTransferred(thing.Id, newHolder) ]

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
            let! thing = item world id

            let unequip =
                [ for person in world.Characters.Values do
                      if person.Equipped.Contains thing.Id then
                          Unequipped(person.Id, thing.Id) ]

            return unequip @ [ ItemDestroyed(thing.Id, reason) ]
        }

    | Damage(who, reason, severity, damageType) ->
        validation {
            let! person = character world who

            do!
                require
                    [ alive person
                      not (ctx.AttackedThisPage.Contains who),
                      $"{person.Name} was attacked this page and that damage is already applied; Damage is for hazards" ]

            let level = if person.Kind = PlayerCharacter then person.Level else partyLevel world
            let _, amount = Rng.roll ctx.Rng (Srd.hazardDamage severity level)
            return damage person amount damageType reason
        }

    | Heal(who, _, size) ->
        validation {
            let! person = character world who
            do! require [ alive person; person.Hp.Current < person.Hp.Max, $"{person.Name} is not hurt" ]

            let amount =
                match Srd.healDice size with
                | Some dice -> snd (Rng.roll ctx.Rng dice)
                | None -> person.Hp.Max - person.Hp.Current

            return heal person amount
        }

    | AddCondition(who, condition, minutes) ->
        validation {
            let! person = character world who

            do!
                require
                    [ alive person
                      minutes |> Option.forall (fun duration -> duration > 0),
                      "minutes must be positive (or null for until removed)" ]

            let until = minutes |> Option.map (fun duration -> GameTime(World.minutes world.Clock + duration))
            return [ ConditionAdded(person.Id, condition, until) ]
        }

    | RemoveCondition(who, condition) ->
        validation {
            let! person = character world who

            do!
                require
                    [ person.Conditions.ContainsKey condition, $"{person.Name} is not {condition}"
                      not (condition = Unconscious && person.Life = Down),
                      $"{person.Name} is down at 0 HP; heal them instead" ]

            return [ ConditionRemoved(person.Id, condition) ]
        }

    | AddExhaustion(who, levels) ->
        validation {
            let! person = character world who
            do! require [ alive person; levels <> 0, "levels must not be zero" ]
            let level = max 0 (min 6 (person.Exhaustion + levels))

            return
                [ ExhaustionSet(person.Id, level)
                  if level = 6 then
                      LifeChanged(person.Id, Dead) ]
        }

    | SetAttitude(who, attitude) ->
        validation {
            let! person = character world who
            do!
                require
                    [ person.Kind = NonPlayer, "attitude is for NPCs"
                      person.Attitude <> attitude, $"{person.Name} is already {attitude}" ]

            return [ AttitudeChanged(person.Id, attitude) ]
        }

    // Tags and fact keys are normalised to slugs ("climb_path" -> "climb-path") rather than rejected.
    | SetTag(target, tag) ->
        validation {
            let tag = Slug.ofName tag
            let! () = entityExists world target
            and! () = require [ Slug.isValid tag, "tag must be a short word or phrase like 'locked'" ]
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
            let! mission = quest world id
            do! require [ mission.Status = Active, $"'{mission.Title}' is over"; notBlank "note" note ]
            return [ QuestNoted(mission.Id, note) ]
        }

    | CompleteQuest(id, outcome)
    | FailQuest(id, outcome) ->
        validation {
            let! mission = quest world id
            do! require [ mission.Status = Active, $"'{mission.Title}' is already over"; notBlank "outcome" outcome ]

            let status =
                match op with
                | CompleteQuest _ -> Completed outcome
                | _ -> Failed outcome

            return [ QuestEnded(mission.Id, status) ]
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
            let! person = character world who
            and! thing = item world id

            do!
                require
                    [ thing.Holder = HeldBy person.Id, $"{person.Name} is not holding {thing.Name}"
                      not (person.Equipped.Contains thing.Id), $"{thing.Name} is already equipped"
                      (match thing.Kind with
                       | Weapon _
                       | Armor _ -> true
                       | _ -> false),
                      $"{thing.Name} is not a weapon or armour" ]

            // One suit of armour and one shield at a time: equipping replaces.
            let sameSlot (other: Item) =
                match thing, other with
                | Sheet.ShieldItem _, Sheet.ShieldItem _
                | Sheet.BodyArmorItem _, Sheet.BodyArmorItem _ -> true
                | _ -> false

            let replaced =
                Sheet.equippedItems world person
                |> List.filter sameSlot
                |> List.map (fun other -> Unequipped(person.Id, other.Id))

            return acAfter world person (replaced @ [ Equipped(person.Id, thing.Id) ])
        }

    | Unequip(who, id) ->
        validation {
            let! person = character world who
            and! thing = item world id
            do! require [ person.Equipped.Contains thing.Id, $"{thing.Name} is not equipped" ]
            return acAfter world person [ Unequipped(person.Id, thing.Id) ]
        }

    | SpendResource(who, name, amount) ->
        validation {
            let! person = character world who

            let! resource =
                person.Resources.TryFind name
                |> Result.requireSome [ $"""{person.Name} has no resource '{name}' (has: {person.Resources.Keys |> String.concat ", "})""" ]

            do!
                require
                    [ amount > 0, "amount must be positive"
                      resource.Current >= amount, $"{person.Name} has only {resource.Current} {name}" ]

            return [ ResourceSet(person.Id, name, resource.Current - amount) ]
        }

    | ChangeGold(who, cp) ->
        validation {
            let! person = character world who
            do!
                require [ cp <> 0, "cp must not be zero"; person.Gold + cp >= 0, $"{person.Name} has only {person.Gold} cp" ]

            return [ GoldChanged(person.Id, cp) ]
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
        | Ok decided -> Evolve.fold world decided, events @ decided, rejections
        | Error errors -> world, events, rejections @ [ { Op = op; Errors = errors } ]

    ops |> List.fold folder (world, [], [])
