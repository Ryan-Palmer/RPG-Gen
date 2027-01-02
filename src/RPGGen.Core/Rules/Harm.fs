/// Damage, healing and the death saves (SRD 5.2.1): hit points, life, and what harm does to a character.
module RPGGen.Core.Harm


/// The heroes who are not dead (the downed count).
let livingHeroes (world: World) = World.heroes world |> List.filter (fun hero -> hero.Life <> Dead)

/// The average level of the living heroes (the downed count, the dead do not), rounded down: the SRD has no
/// party-level rule, and its general "Round Down" rule applies to any division (SRD 5.2.1, #88).
let partyLevel (world: World) =
    match livingHeroes world with
    | [] -> 1
    | members -> (members |> List.sumBy _.Level) / members.Length

/// HP after damage (temporary HP first), and what that does to life: a PC at 0 HP goes Down (unconscious);
/// damage that leaves at least the HP maximum still to take kills outright; an NPC at 0 HP dies. Damage to a PC who
/// is already Down is a death-save failure, two from a Critical Hit (`critical`); a third failure kills (#26).
/// What changes harm of one type on its way to somebody (#666: the page says which).
type Sways =
    {
        /// Why it is halved, in plain words; empty when it is not. Resistance halves, rounded down, and once only however
        /// many of these give it (SRD 5.2.1): a creature's own (#367), Petrified's to all damage (#360) and Rage's to
        /// Bludgeoning, Piercing and Slashing (#27).
        Halved: string list
        /// A creature's Vulnerability (#346).
        Doubled: bool
        /// A creature's Immunity (#346): it takes all of it away.
        Immune: bool
    }

let sways (character: Character) (damageType: DamageType) : Sways =
    let suffers kind = character.StatBlock |> Srd.hasTrait (kind damageType)

    let isPhysical =
        match damageType with
        | Bludgeoning
        | Piercing
        | Slashing -> true
        | _ -> false

    { Halved =
        [ if suffers Srd.Resists then
              $"resists {(string damageType).ToLowerInvariant()} damage"
          if character.Conditions.ContainsKey Petrified then
              "is petrified"
          if isPhysical && Sheet.raging character then
              "is raging" ]
      Doubled = suffers Srd.Vulnerable
      Immune = suffers Srd.Immune }

let hurt (critical: bool) (character: Character) (amount: int) (damageType: DamageType) (reason: string) =
    let swayed = sways character damageType
    let ownResistance = character.StatBlock |> Srd.hasTrait (Srd.Resists damageType)
    let amount = if swayed.Halved.IsEmpty then amount else amount / 2

    // After Resistance, a creature's Vulnerability doubles; its Immunity takes all of it away (#346).
    let amount, reason =
        match swayed with
        | { Doubled = true } -> amount * 2, reason + ", which does it double harm"
        | { Immune = true } -> 0, reason
        | _ when ownResistance && amount > 0 -> amount, reason + ", which does it half harm"
        | _ -> amount, reason

    let fromTemp = min character.Hp.Temp amount
    let rest = amount - fromTemp
    let current = max 0 (character.Hp.Current - rest)
    let overflow = rest - character.Hp.Current

    let hp =
        { character.Hp with
            Temp = character.Hp.Temp - fromTemp
            Current = current }

    [ Damaged(character.Id, amount, damageType, reason, hp)
      if current = 0 && character.Life = Alive then
          if character.Kind = NonPlayer || overflow >= character.Hp.Max then
              LifeChanged(character.Id, Dead)
          else
              LifeChanged(character.Id, Down)
              ConditionAdded(character.Id, Unconscious, None)
              // SRD 5.2.1 Unconscious: "You have the Incapacitated and Prone conditions" (#88).
              // A timed Prone (a shove, a fall) becomes untimed: it must not run out while they are down.
              if character.Conditions.TryFind Prone <> Some None then
                  ConditionAdded(character.Id, Prone, None)
      elif current = 0 && character.Life = Down && character.Kind = PlayerCharacter && amount > 0 then
          let tally = DeathSaves.afterDamage critical (DeathSaves.ofCharacter character)

          if overflow >= character.Hp.Max || DeathSaves.isDead tally then
              LifeChanged(character.Id, Dead)
          else
              DeathSaveRolled(character.Id, tally) ]

/// The event that keeps a roll's damage dice, to stand after its wounds: none when it did none. A blow with no die
/// keeps its event too, so that the page matches each hit with its own.
let diceKept (source: DamageSource) (dice: RolledDice list) (wounds: Event list) =
    if wounds.IsEmpty then [] else [ DamageRolled(source, dice) ]

/// `hurt` by anything but a Critical Hit.
let damage (character: Character) (amount: int) (damageType: DamageType) (reason: string) =
    hurt false character amount damageType reason

/// The harm these events did to `target`: what Resistance, Vulnerability and Immunity left of the dice.
let dealtTo (target: CharacterId) (events: Event list) =
    events
    |> List.sumBy (function
        | Damaged(who, dealt, _, _, _) when who = target -> dealt
        | _ -> 0)

/// Gentle's mercy (#402): when these wounds of one blow would fell a hero (not an animal, #319) and the fight still has its mercy, the
/// wound that did it leaves them at 1 hit point instead, however big it was.
let private spared (world: World) (character: Character) (wounds: Event list) =
    let isFall =
        function
        | LifeChanged(who, life) -> who = character.Id && life <> Alive
        | _ -> false

    if
        world.Mercy
        && character.Life = Alive
        && List.contains character.Id world.Party
        && not (World.isAnimal character)
        && List.exists isFall wounds
    then
        (wounds
         |> List.takeWhile (not << isFall)
         |> List.map (function
             | Damaged(who, amount, damageType, reason, hp) when hp.Current = 0 ->
                 Damaged(who, amount, damageType, reason, { hp with Current = 1 })
             | other -> other))
        @ [ HeroSpared character.Id ]
    else
        wounds

/// The wounds of one hit (its damage, and what a creature's line adds to it, #367), then Concentration (#24): one
/// Constitution save for the hit, at a DC from all it did. A wound is left out once one before it felled the target, so
/// a fall is not also a failed death save. At Gentle the first fall of a fight is `spared`. `world` is the
/// world before the hit.
let woundsRolled
    (rng: Rng)
    (world: World)
    (critical: bool)
    (character: Character)
    (wounds: (int * DamageType) list)
    (reason: string)
    =
    let _, hurt =
        wounds
        |> List.fold
            (fun (struck: Character, events) (amount, damageType) ->
                if not (List.isEmpty events) && struck.Life <> Alive then
                    struck, events
                else
                    let events = events @ hurt critical struck amount damageType reason
                    (Evolve.fold world events).Characters[character.Id], events)
            (character, [])

    let hurt = spared world character hurt

    // The save's DC is half the damage taken: what the Damaged events record, after resistance (Rage halves B/P/S).
    let taken =
        hurt
        |> List.sumBy (function
            | Damaged(_, dealt, _, _, _) -> dealt
            | _ -> 0)

    // "This effect ends early on the creature if it takes any damage" (Turn Undead, #610).
    let hurt =
        if Active.has Turned character && taken > 0 then
            hurt
            @ [ for condition in [ Frightened; Incapacitated ] do
                    if character.Conditions.ContainsKey condition then
                        ConditionRemoved(character.Id, condition)
                FeatureEnded(character.Id, Turned, "it was hurt") ]
        else
            hurt

    let saved = hurt @ Spellcasting.concentrationSave rng (Evolve.fold world hurt) character.Id taken
    // A Rage ends when its bearer falls (#27).
    saved @ ClassFeatures.lapses (Evolve.fold world saved)

/// `damage`, then Concentration (#24): a concentrating character who took damage makes the Constitution save, and one
/// who went down or died loses it. `world` is the world before the damage. Dice are drawn only for a concentrating
/// character, so no other roll moves.
let damageRolled
    (rng: Rng)
    (world: World)
    (critical: bool)
    (character: Character)
    (amount: int)
    (damageType: DamageType)
    (reason: string)
    =
    woundsRolled rng world critical character [ amount, damageType ] reason

/// Undead Fortitude (#346, SRD 5.2.1), for what one order in a fight did: a wound that killed a creature with the trait
/// leaves it at 1 HP when it makes the save. Not from a Critical Hit or Radiant damage. As with Concentration, the save
/// has no roll of its own on the page; the wound's reason tells that it held. Dice are drawn only for such a wound.
let fortitude (rng: Rng) (world: World) (rolls: RollResult list) (events: Event list) =
    // It died of the last blow that hit it.
    let critical who =
        rolls
        |> List.choose (function
            | Attacked(_, target, _, _, _, true, critical, _) when target = who -> Some critical
            | _ -> None)
        |> List.tryLast
        |> Option.defaultValue false

    let holds (character: Character) amount =
        match Checks.checkDc rng world character (SavingThrow Constitution) (5 + amount) Normal with
        | Checked(_, _, _, _, held) -> held
        | _ -> false

    let rec told events =
        match events with
        | Damaged(who, amount, damageType, reason, hp) :: LifeChanged(_, Dead) :: rest when
            world.Characters[who].StatBlock |> Srd.hasTrait Srd.UndeadFortitude
            && damageType <> Radiant
            && not (critical who)
            && holds world.Characters[who] amount
            ->
            Damaged(who, amount, damageType, reason + ", which should have felled it", { hp with Current = 1 })
            :: told rest
        | event :: rest -> event :: told rest
        | [] -> []

    told events

/// Healing up to the HP maximum; Healed records what was restored, not the roll (#88). Waking from Down ends
/// Unconscious but leaves the character Prone (SRD 5.2.1 Unconscious: "When this condition ends, you remain Prone").
/// Healing also wakes one who was knocked out at 1 hit point (#546).
let heal (character: Character) (amount: int) =
    let isKnockedOut =
        character.Kind = NonPlayer
        && character.Life = Alive
        && character.Hp.Current = 1
        && character.Conditions.ContainsKey Unconscious

    let hp =
        { character.Hp with
            Current = min character.Hp.Max (character.Hp.Current + amount) }

    [ Healed(character.Id, hp.Current - character.Hp.Current, hp)
      if character.Life = Down && hp.Current > 0 then
          LifeChanged(character.Id, Alive)
          ConditionRemoved(character.Id, Unconscious)
      elif isKnockedOut && hp.Current > 1 then
          ConditionRemoved(character.Id, Unconscious) ]

/// `heal` by dice already rolled (`Rng.roll dice`), which are kept after it.
let healRolled (character: Character) (dice: Dice) (faces: int list, total: int) =
    heal character (max 0 total) @ [ HealingRolled(character.Id, dice.Sides, faces, dice.Bonus) ]

/// One death saving throw (SRD 5.2.1, #26): a d20 with no ability modifier. It is a D20 Test, so the Exhaustion
/// penalty applies ("the roll is reduced by 2 times your Exhaustion level", #150). A total of 10 or more is a
/// success, under 10 a failure, a 1 on the die two failures; three successes make the character stable, three
/// failures kill; a 20 on the die wakes them with 1 HP. The roll carries the tally after it (0/0 on a 20). No tally
/// event on death or waking: those end it (Evolve).
let deathSave (rng: Rng) (character: Character) =
    let die = Checks.rollD20 rng Normal (Checks.exhaustionPenalty character)

    match DeathSaves.afterRoll die.Kept die.Total (DeathSaves.ofCharacter character) with
    | None -> DeathSave(character.Id, die, DeathSaves.none), heal character 1
    | Some tally when DeathSaves.isDead tally ->
        DeathSave(character.Id, die, tally), [ LifeChanged(character.Id, Dead) ]
    | Some tally -> DeathSave(character.Id, die, tally), [ DeathSaveRolled(character.Id, tally) ]

/// A successful Medicine check stabilises a dying party member here (SRD 5.2.1: DC 10 Wisdom (Medicine)): the one the
/// check's words name, else the only one dying. A check has no target in its schema, so code picks (#26).
/// The party members the actor could stabilise: dying, here, and not the actor.
let dyingNear (world: World) (actor: Character) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.filter (fun character ->
        character.Id <> actor.Id && character.Location = actor.Location && DeathSaves.rolling character)

/// `answer` is the tend question's answer (#181, asked when two or more are dying here): the one it names, or nobody
/// for no single one. Without it, the one the words name.
let stabiliseWith (answer: RulingAnswer option) (world: World) (actor: Character) (words: string) (roll: RollResult) =
    match roll with
    | Checked(_, SkillCheck Medicine, _, _, true) ->
        let dying = dyingNear world actor

        let named =
            match answer with
            | Some(TendAnswer tended) -> dying |> List.filter (fun character -> Some character.Id = tended)
            | _ ->
                dying
                |> List.filter (fun character -> Cues.namesSomeone character.Name (Id.character character.Id) words)

        match answer, named, dying with
        | _, [ one ], _
        | None, [], [ one ] -> [ DeathSaveRolled(one.Id, DeathSaves.stable) ]
        | _ -> []
    | _ -> []

/// Gentle difficulty (#154): every party member dying in `world` (Down, not Stable) becomes Stable, with no die. A
/// Stable member wakes as the rules allow (healing, a rest); damage while Down still counts as for anyone Stable.
let stabiliseDying (world: World) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.filter DeathSaves.rolling
    |> List.map (fun character -> DeathSaveRolled(character.Id, DeathSaves.stable))

/// The death saves of a page that is not a round page (#110, Ryan's call: one per page, as the rules ask each turn):
/// every party member dying both at the page's start (`before`) and after its events (`after`), each from its own
/// stream (`Rng.forKey ... "death-save:<id>"`, so no other die moves). One who fell on this page saves from the next.
/// Returns the rolls and the events, in party order.
let pageDeathSaves (storySeed: uint64) (page: int) (before: World) (after: World) =
    let dying (world: World) id = world.Characters.TryFind id |> Option.filter DeathSaves.rolling

    after.Party
    |> List.choose (fun id ->
        match dying before id, dying after id with
        | Some _, Some character ->
            Some(deathSave (Rng.forKey storySeed page ("death-save:" + Id.character id)) character)
        | _ -> None)
    |> List.unzip
    |> fun (rolls, events) -> rolls, List.concat events
