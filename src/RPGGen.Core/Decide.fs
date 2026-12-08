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

let private character (w: World) id =
    find "character" w.Characters.TryFind Id.character id

let private item (w: World) id =
    find "item" (fun k -> w.Items.TryFind k |> Option.filter (fun i -> not (i.Tags.Contains "destroyed"))) Id.item id

let private location (w: World) id =
    find "location" w.Locations.TryFind Id.location id

let private quest (w: World) id = find "quest" w.Quests.TryFind Id.quest id

let private require (rules: (bool * string) list) : V<unit> =
    match rules |> List.filter (fst >> not) |> List.map snd with
    | [] -> Ok()
    | errors -> Error errors

let private notBlank field (s: string) = not (System.String.IsNullOrWhiteSpace s), $"{field} must not be empty"

let private alive (c: Character) = c.Life <> Dead, $"{c.Name} is dead"

let private entityExists (w: World) =
    function
    | Character id -> character w id |> Validation.map ignore
    | Item id -> item w id |> Validation.map ignore
    | Location id -> location w id |> Validation.map ignore
    | Quest id -> quest w id |> Validation.map ignore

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
let private containerChain (w: World) (id: ItemId) =
    Some id
    |> List.unfold (
        Option.map (fun i ->
            match w.Items.TryFind i with
            | Some { Holder = InContainer parent } -> i, Some parent
            | _ -> i, None)
    )

/// Resolve a destination string: "here", or a location, character or container-item id.
let private holder (w: World) (itemId: ItemId option) (Destination d) =
    match d with
    | Here -> Ok(InLocation w.PartyLocation)
    | PlaceIn w placeId -> Ok(InLocation placeId)
    | PersonIn w personId -> Ok(HeldBy personId)
    | _ ->
        validation {
            let! box = item w (ItemId d) |> Result.mapError (fun _ -> [ $"no place, person or container with id '{d}'" ])

            do!
                require
                    [ Some box.Id <> itemId, "an item cannot go inside itself"
                      (match itemId with
                       | Some me when me <> box.Id -> not (containerChain w box.Id |> List.contains me)
                       | _ -> true),
                      "that would put a container inside itself" ]

            return InContainer box.Id
        }

let private newId (w: World) (name: string) =
    let slug = Slug.ofName name
    if slug = "" then Error [ $"'{name}' gives an empty id" ] else Ok(Slug.unique (World.idTaken w) slug)

// ---------- shared consequences ----------

let partyLevel (w: World) =
    match w.Party |> List.choose w.Characters.TryFind with
    | [] -> 1
    | members -> members |> List.averageBy (fun c -> float c.Level) |> round |> int

/// HP after damage (temporary HP first), and what that does to life: a PC at 0 HP goes Down (unconscious);
/// damage that leaves at least the HP maximum still to take kills outright; an NPC at 0 HP dies.
let damage (c: Character) (amount: int) (dtype: DamageType) (reason: string) =
    let fromTemp = min c.Hp.Temp amount
    let rest = amount - fromTemp
    let current = max 0 (c.Hp.Current - rest)
    let overflow = rest - c.Hp.Current
    let hp = { c.Hp with Temp = c.Hp.Temp - fromTemp; Current = current }

    [ Damaged(c.Id, amount, dtype, reason, hp)
      if current = 0 && c.Life = Alive then
          if c.Kind = NonPlayer || overflow >= c.Hp.Max then
              LifeChanged(c.Id, Dead)
          else
              LifeChanged(c.Id, Down)
              ConditionAdded(c.Id, Unconscious, None)
      elif current = 0 && c.Life = Down && c.Kind = PlayerCharacter && overflow >= c.Hp.Max then
          LifeChanged(c.Id, Dead) ]

let heal (c: Character) (amount: int) =
    let hp = { c.Hp with Current = min c.Hp.Max (c.Hp.Current + amount) }

    [ Healed(c.Id, amount, hp)
      if c.Life = Down && hp.Current > 0 then
          LifeChanged(c.Id, Alive)
          ConditionRemoved(c.Id, Unconscious) ]

/// Conditions whose time is up when the clock reaches `now`.
let expiries (w: World) (now: int) =
    [ for c in w.Characters.Values do
          for KeyValue(cond, until) in c.Conditions do
              match until with
              | Some(GameTime t) when t <= now -> ConditionRemoved(c.Id, cond)
              | _ -> () ]

let advanceTime (w: World) (minutes: int) =
    TimeAdvanced minutes :: expiries w (World.minutes w.Clock + minutes)

/// XP for every living party member, and any level-ups it brings.
let awardXp (w: World) (size: XpAward) =
    let amount = Srd.xpAward size (partyLevel w)

    [ for c in w.Party |> List.choose w.Characters.TryFind do
          if c.Life <> Dead then
              XpGained(c.Id, amount)
              let newLevel = min 20 (Srd.levelForXp (c.Xp + amount))
              let gain = Sheet.hpPerLevel c

              // Only a character who is up feels the new strength now; a downed one gains the maximum.
              let grow (hp: Hp) =
                  { hp with Max = hp.Max + gain; Current = (if c.Life = Alive then hp.Current + gain else hp.Current) }

              yield!
                  [ c.Level + 1 .. newLevel ]
                  |> List.scan (fun (_, hp) level -> level, grow hp) (c.Level, c.Hp)
                  |> List.tail
                  |> List.map (fun (level, hp) -> LevelGained(c.Id, level, hp)) ]

/// Spend Hit Dice one at a time (rolled, plus Con) while at least half a die's worth of HP is missing.
/// Returns the HP and Hit Dice left.
[<TailCall>]
let rec private spendHitDice (rng: Rng) (c: Character) hp dice =
    if dice > 0 && c.Hp.Max - hp >= c.HitDie / 2 + 1 then
        let _, rolled = Rng.roll rng (Dice.d 1 c.HitDie |> Dice.plus (Sheet.modifier c Constitution))
        spendHitDice rng c (min c.Hp.Max (hp + max 0 rolled)) (dice - 1)
    else
        hp, dice

/// Rests for the whole party (SRD). Short rest: one hour; spend Hit Dice (rolled, plus Con) while at least
/// half a die's worth of HP is missing; short-rest pools refill. Long rest: eight hours; full HP, all Hit Dice,
/// every pool, one level of Exhaustion removed.
/// Phase 1 rule (docs/rules-cuts.md): with no death saves yet, a character who is Down is stable and wakes on a
/// rest: on a short rest with 1 HP (the SRD's "a stable creature regains 1 HP after 1d4 hours") and may then
/// spend Hit Dice; on a long rest, fully healed. The dead stay dead.
let rest (rng: Rng) (w: World) (kind: RestKind) =
    let members = w.Party |> List.choose w.Characters.TryFind |> List.filter (fun c -> c.Life <> Dead)

    let refill (c: Character) recharges =
        [ for KeyValue(name, r) in c.Resources do
              if recharges |> List.contains r.Recharge && r.Current < r.Max then
                  ResourceSet(c.Id, name, r.Max) ]

    match kind with
    | ShortRest ->
        [ for c in members do
              let hp, dice = spendHitDice rng c (if c.Life = Down then 1 else c.Hp.Current) c.HitDice.Current

              if dice <> c.HitDice.Current then
                  HitDiceSet(c.Id, dice)

              if hp <> c.Hp.Current then
                  yield! heal c (hp - c.Hp.Current)

              yield! refill c [ OnShortRest ]
          yield! advanceTime w 60 ]
    | LongRest ->
        [ for c in members do
              if c.Hp.Current < c.Hp.Max then
                  yield! heal c (c.Hp.Max - c.Hp.Current)

              if c.HitDice.Current < c.HitDice.Max then
                  HitDiceSet(c.Id, c.HitDice.Max)

              yield! refill c [ OnShortRest; OnLongRest ]

              if c.Exhaustion > 0 then
                  ExhaustionSet(c.Id, c.Exhaustion - 1)
          yield! advanceTime w 480 ]

/// Breadth-first search over exits: `seen` holds every place queued so far, `frontier` the queue.
[<TailCall>]
let rec private search (w: World) (toward: LocationId) (seen: Set<LocationId>) (frontier: LocationId list) =
    match frontier with
    | [] -> false
    | here :: _ when here = toward -> true
    | here :: rest ->
        let next =
            w.Locations.TryFind here
            |> Option.map (fun l -> l.Exits |> List.map _.To |> List.filter (fun t -> not (Set.contains t seen)))
            |> Option.defaultValue []

        search w toward (Set.union seen (Set.ofList next)) (rest @ next)

let private reachable (w: World) (from: LocationId) (toward: LocationId) =
    search w toward (Set.singleton from) [ from ]

/// Recompute a PC's AC after a change of equipment (NPCs keep their stat block's AC, which may include
/// natural armour).
let private acAfter (w: World) (c: Character) (events: Event list) =
    if c.Kind = NonPlayer then
        events
    else
        let w' = events |> List.fold Evolve.evolve w

        match w'.Characters.TryFind c.Id with
        | Some c' when Sheet.armorClass w' c' <> c.ArmorClass -> events @ [ ArmorClassSet(c.Id, Sheet.armorClass w' c') ]
        | _ -> events

// ---------- new things ----------

let private gearItem (w: World) (taken: string -> bool) (owner: CharacterId) (name: string) (kind: ItemKind) =
    let id = Slug.unique (fun s -> World.idTaken w s || taken s) (Slug.ofName name)

    { Id = ItemId id
      Name = name
      Kind = kind
      Description = ""
      Holder = HeldBy owner
      Quantity = 1
      Tags = Set.empty }

/// A new NPC from an SRD stat block (or a commoner), with the stat block's gear equipped and their own extras.
let newNpc (w: World) (spec: NewCharacter) (location: LocationId) (id: CharacterId) =
    let sb =
        spec.StatBlock
        |> Option.bind Srd.tryStatBlock
        |> Option.defaultValue Srd.commoner

    let hp = Srd.average sb.Hp

    let c =
        { Id = id
          Name = spec.Name
          Kind = NonPlayer
          Concept = spec.Concept
          Visual = spec.Visual
          Description = spec.Description
          Class = None
          Level = 1
          Xp = 0
          Abilities = sb.Abilities
          SkillProficiencies = Set.ofList sb.Skills
          Expertise = Set.ofList sb.Expertise
          SaveProficiencies = Set.ofList sb.Saves
          Hp = { Current = hp; Max = hp; Temp = 0 }
          HitDie = sb.Hp.Sides
          HitDice = { Current = sb.Hp.Count; Max = sb.Hp.Count; Recharge = OnLongRest }
          Attacks = sb.Attacks
          ArmorClass = sb.Ac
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
        [ for key in sb.Gear do
              match Srd.tryWeapon key, Srd.tryArmor key with
              | Some wd, _ -> wd.Name, Weapon key, true
              | None, Some ad -> ad.Name, Armor key, true
              | None, None -> ()
          for name in spec.Carrying do
              name, Gear, false ]

    // Each item's id must differ from the ids already given to this character's earlier items.
    let kit =
        wanted
        |> List.fold
            (fun (made, taken: Set<string>) (name, kind, equip) ->
                let i = gearItem w taken.Contains id name kind
                (i, equip) :: made, taken.Add(Id.item i.Id))
            ([], Set.empty)
        |> fst
        |> List.rev

    [ CharacterCreated c
      for i, equip in kit do
          ItemCreated i
          if equip then Equipped(id, i.Id) ]

// ---------- decide one op ----------

let decide (ctx: Ctx) (w: World) (op: Op) : V<Event list> =
    match op with
    | CreateCharacter spec ->
        validation {
            let! id = newId w spec.Name
            and! loc = place w spec.Place

            and! () =
                require
                    [ notBlank "Name" spec.Name
                      notBlank "Visual" spec.Visual
                      (spec.StatBlock |> Option.forall (Srd.tryStatBlock >> Option.isSome)),
                      $"""unknown stat block; use one of: {Srd.statBlocks |> List.map _.Key |> String.concat ", "}, or null""" ]

            return newNpc w spec loc (CharacterId id)
        }

    | CreateItem spec ->
        validation {
            let! id = newId w spec.Name
            and! h = holder w None spec.Destination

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
                        Holder = h
                        Quantity = spec.Quantity
                        Tags = Set.empty } ]
        }

    | CreateLocation spec ->
        validation {
            let! id = newId w spec.Name

            and! connect =
                spec.ConnectTo |> Option.traverseResult (place w)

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
                      PartyMoved(here, w.Party) ]
        }

    | AddExit(from, toward, label) ->
        validation {
            let! a = location w from
            and! b = location w toward
            and! () = require [ notBlank "label" label ]

            do!
                require
                    [ a.Id <> b.Id, "an exit cannot lead to the same place"
                      not (a.Exits |> List.exists (fun e -> e.To = b.Id)), $"{a.Name} already has an exit to {b.Name}" ]

            return [ ExitAdded(a.Id, { To = b.Id; Label = label; Tags = Set.empty }) ]
        }

    | MoveCharacter(who, toward) ->
        validation {
            let! c = character w who
            and! dest = place w toward

            do!
                require
                    [ c.Kind = NonPlayer, $"{c.Name} is in the party; the party moves together (MoveParty)"
                      alive c ]

            return [ CharacterMoved(c.Id, dest) ]
        }

    | MoveParty toward ->
        validation {
            let! dest = location w toward

            do!
                require
                    [ dest.Id <> w.PartyLocation, "the party is already there"
                      reachable w w.PartyLocation dest.Id,
                      $"no route from here to {dest.Name}; create or connect it first" ]

            return [ PartyMoved(dest.Id, w.Party) ]
        }

    | TransferItem(id, toward) ->
        validation {
            let! i = item w id
            let! h = holder w (Some id) toward

            let unequip =
                [ for c in w.Characters.Values do
                      if c.Equipped.Contains i.Id && h <> HeldBy c.Id then
                          Unequipped(c.Id, i.Id) ]

            let events = unequip @ [ ItemTransferred(i.Id, h) ]

            // The one who let go of it may have lost armour: recompute their AC.
            let previousHolder =
                option {
                    let! owner = unequip |> List.tryPick (function Unequipped(owner, _) -> Some owner | _ -> None)
                    return! w.Characters.TryFind owner
                }

            return previousHolder |> Option.map (fun holder -> acAfter w holder events) |> Option.defaultValue events
        }

    | DestroyItem(id, reason) ->
        validation {
            let! i = item w id

            let unequip =
                [ for c in w.Characters.Values do
                      if c.Equipped.Contains i.Id then
                          Unequipped(c.Id, i.Id) ]

            return unequip @ [ ItemDestroyed(i.Id, reason) ]
        }

    | Damage(who, reason, severity, dtype) ->
        validation {
            let! c = character w who

            do!
                require
                    [ alive c
                      not (ctx.AttackedThisPage.Contains who),
                      $"{c.Name} was attacked this page and that damage is already applied; Damage is for hazards" ]

            let level = if c.Kind = PlayerCharacter then c.Level else partyLevel w
            let _, amount = Rng.roll ctx.Rng (Srd.hazardDamage severity level)
            return damage c amount dtype reason
        }

    | Heal(who, _, size) ->
        validation {
            let! c = character w who
            do! require [ alive c; c.Hp.Current < c.Hp.Max, $"{c.Name} is not hurt" ]

            let amount =
                match Srd.healDice size with
                | Some d -> snd (Rng.roll ctx.Rng d)
                | None -> c.Hp.Max - c.Hp.Current

            return heal c amount
        }

    | AddCondition(who, cond, minutes) ->
        validation {
            let! c = character w who

            do!
                require
                    [ alive c
                      minutes |> Option.forall (fun m -> m > 0), "minutes must be positive (or null for until removed)" ]

            let until = minutes |> Option.map (fun m -> GameTime(World.minutes w.Clock + m))
            return [ ConditionAdded(c.Id, cond, until) ]
        }

    | RemoveCondition(who, cond) ->
        validation {
            let! c = character w who

            do!
                require
                    [ c.Conditions.ContainsKey cond, $"{c.Name} is not {cond}"
                      not (cond = Unconscious && c.Life = Down), $"{c.Name} is down at 0 HP; heal them instead" ]

            return [ ConditionRemoved(c.Id, cond) ]
        }

    | AddExhaustion(who, levels) ->
        validation {
            let! c = character w who
            do! require [ alive c; levels <> 0, "levels must not be zero" ]
            let level = max 0 (min 6 (c.Exhaustion + levels))

            return
                [ ExhaustionSet(c.Id, level)
                  if level = 6 then
                      LifeChanged(c.Id, Dead) ]
        }

    | SetAttitude(who, attitude) ->
        validation {
            let! c = character w who
            do! require [ c.Kind = NonPlayer, "attitude is for NPCs"; c.Attitude <> attitude, $"{c.Name} is already {attitude}" ]
            return [ AttitudeChanged(c.Id, attitude) ]
        }

    // Tags and fact keys are normalised to slugs ("climb_path" -> "climb-path") rather than rejected.
    | SetTag(target, tag) ->
        validation {
            let tag = Slug.ofName tag
            let! () = entityExists w target
            and! () = require [ Slug.isValid tag, "tag must be a short word or phrase like 'locked'" ]
            return [ TagSet(target, tag) ]
        }

    | RemoveTag(target, tag) ->
        validation {
            let tag = Slug.ofName tag
            let! () = entityExists w target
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
            let! id = newId w title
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
            let! q = quest w id
            do! require [ q.Status = Active, $"'{q.Title}' is over"; notBlank "note" note ]
            return [ QuestNoted(q.Id, note) ]
        }

    | CompleteQuest(id, outcome)
    | FailQuest(id, outcome) ->
        validation {
            let! q = quest w id
            do! require [ q.Status = Active, $"'{q.Title}' is already over"; notBlank "outcome" outcome ]

            let status =
                match op with
                | CompleteQuest _ -> Completed outcome
                | _ -> Failed outcome

            return [ QuestEnded(q.Id, status) ]
        }

    | AdvanceTime minutes ->
        validation {
            do! require [ minutes > 0 && minutes <= 60 * 24 * 30, "minutes must be between 1 and 43200 (30 days)" ]
            return advanceTime w minutes
        }

    | SetWeather weather ->
        validation {
            do! require [ notBlank "weather" weather ]
            return [ WeatherSet weather ]
        }

    | AwardXp(reason, size) ->
        validation {
            do! require [ notBlank "reason" reason; not w.Party.IsEmpty, "there is no party" ]
            return awardXp w size
        }

    | Equip(who, id) ->
        validation {
            let! c = character w who
            and! i = item w id

            do!
                require
                    [ i.Holder = HeldBy c.Id, $"{c.Name} is not holding {i.Name}"
                      not (c.Equipped.Contains i.Id), $"{i.Name} is already equipped"
                      (match i.Kind with
                       | Weapon _
                       | Armor _ -> true
                       | _ -> false),
                      $"{i.Name} is not a weapon or armour" ]

            // One suit of armour and one shield at a time: equipping replaces.
            let sameSlot (other: Item) =
                match i, other with
                | Sheet.ShieldItem _, Sheet.ShieldItem _
                | Sheet.BodyArmorItem _, Sheet.BodyArmorItem _ -> true
                | _ -> false

            let replaced =
                Sheet.equippedItems w c
                |> List.filter sameSlot
                |> List.map (fun other -> Unequipped(c.Id, other.Id))

            return acAfter w c (replaced @ [ Equipped(c.Id, i.Id) ])
        }

    | Unequip(who, id) ->
        validation {
            let! c = character w who
            and! i = item w id
            do! require [ c.Equipped.Contains i.Id, $"{i.Name} is not equipped" ]
            return acAfter w c [ Unequipped(c.Id, i.Id) ]
        }

    | SpendResource(who, name, amount) ->
        validation {
            let! c = character w who

            let! resource =
                c.Resources.TryFind name
                |> Result.requireSome [ $"""{c.Name} has no resource '{name}' (has: {c.Resources.Keys |> String.concat ", "})""" ]

            do!
                require
                    [ amount > 0, "amount must be positive"
                      resource.Current >= amount, $"{c.Name} has only {resource.Current} {name}" ]

            return [ ResourceSet(c.Id, name, resource.Current - amount) ]
        }

    | ChangeGold(who, cp) ->
        validation {
            let! c = character w who
            do! require [ cp <> 0, "cp must not be zero"; c.Gold + cp >= 0, $"{c.Name} has only {c.Gold} cp" ]
            return [ GoldChanged(c.Id, cp) ]
        }

    | UpdateDescription(target, text) ->
        validation {
            let! () = entityExists w target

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
let applyOps (ctx: Ctx) (w: World) (ops: Op list) =
    let folder (w, events, rejections) op =
        match decide ctx w op with
        | Ok evs -> Evolve.fold w evs, events @ evs, rejections
        | Error errors -> w, events, rejections @ [ { Op = op; Errors = errors } ]

    ops |> List.fold folder (w, [], [])
