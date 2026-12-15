/// Ops -> events. Every rule lives here: validation (all errors collected, so one repair prompt can fix
/// them all), dice for hazards and healing, HP and life after damage, level-ups, condition expiry, AC.
module RPGGen.Core.Decide

open FsToolkit.ErrorHandling

/// Per-page context: the page's dice, and who was attacked by the mechanics step (their damage is already
/// applied, so a Resolver Damage op on them would apply it twice).
/// The encounter budget for Hostile arrivals (#134, Encounter.fs).
[<RequireQualifiedAccess>]
type Budget =
    /// Not checked: scenario setup, fixtures, table answers.
    | Unchecked
    /// Checked, and one foe over it may still come (the chapter has had none), if the foes already there fit it and
    /// with that foe they fit 1.5 times it (`Encounter.ceiling`; Ryan, 10 Dec).
    /// `applyOps` spends it: a later op on the same page is Strict. The tier is the SRD difficulty the budget uses
    /// (`Encounter.tierFor` the story's difficulty, #154).
    | OneOver of tier: XpAward
    /// Checked at a tier; no foe over it may come.
    | Strict of tier: XpAward
    /// Strict, but the page may begin a new chapter (#171): an op that brings the party to a place not in `visited`
    /// (Chapters rule 1) restores the allowance, so later ops on the page are OneOver.
    | StrictUntilNewPlace of tier: XpAward * visited: Set<LocationId>

type Ctx =
    {
        Rng: Rng
        AttackedThisPage: Set<CharacterId>
        /// Foes with a cause to stop fighting this round (§3.2, `Combat.stopCauses`); empty off round pages.
        MayStopFighting: Set<CharacterId>
        Budget: Budget
    }

type V<'a> = Validation<'a, string>

/// The budget for the page after `pages` (the story so far; #134, #171): OneOver unless the current chapter has had
/// its one foe over the budget, and OneOver again if this page begins a new chapter (after a fight or a completed
/// quest), or once it brings the party to a new place.
let budgetFor (tier: XpAward) (pages: Page list) =
    if not (Encounter.allowanceUsed tier pages) then
        Budget.OneOver tier
    else
        match Chapters.next pages with
        | Chapters.Next.Begins -> Budget.OneOver tier
        | Chapters.Next.OnNewPlace visited -> Budget.StrictUntilNewPlace(tier, visited)
        | Chapters.Next.Continues -> Budget.Strict tier

// ---------- lookups ----------

let private find name (tryFind: 'k -> 'v option) (show: 'k -> string) (key: 'k) : V<'v> =
    tryFind key |> Result.requireSome [ $"no {name} with id '{show key}'" ]

let private findCharacter (world: World) id = find "character" world.Characters.TryFind Id.character id

let private findItem (world: World) id =
    find
        "item"
        (fun key -> world.Items.TryFind key |> Option.filter (fun item -> not (item.Tags.Contains "destroyed")))
        Id.item
        id

let private findLocation (world: World) id = find "location" world.Locations.TryFind Id.location id

let private findQuest (world: World) id = find "quest" world.Quests.TryFind Id.quest id

let private require (rules: (bool * string) list) : V<unit> =
    match rules |> List.filter (fst >> not) |> List.map snd with
    | [] -> Ok()
    | errors -> Error errors

/// Whether a character is a combatant in the fight now running (code moves combatants on round pages, #99).
let private inFight (world: World) id =
    world.Combat
    |> Option.exists (fun fight -> fight.Order |> List.exists (fun combatant -> combatant.Id = id))

let private notBlank field (text: string) = not (System.String.IsNullOrWhiteSpace text), $"{field} must not be empty"

let private alive (character: Character) = character.Life <> Dead, $"{character.Name} is dead"

/// Whether a character is a foe in the fight now running.
let private foeInFight (world: World) id =
    world.Combat
    |> Option.exists (fun fight ->
        fight.Order |> List.exists (fun combatant -> combatant.Id = id && combatant.Side = FoeSide))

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

    if slug = "" then
        Error [ $"'{name}' gives an empty id" ]
    else
        Ok(Slug.unique (World.idTaken world) slug)

// ---------- shared consequences ----------

/// The average level of the living party (the downed count, the dead do not), rounded down: the SRD has no
/// party-level rule, and its general "Round Down" rule applies to any division (SRD 5.2.1, #88).
let partyLevel (world: World) =
    match
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.filter (fun character -> character.Life <> Dead)
    with
    | [] -> 1
    | members -> (members |> List.sumBy _.Level) / members.Length

/// HP after damage (temporary HP first), and what that does to life: a PC at 0 HP goes Down (unconscious);
/// damage that leaves at least the HP maximum still to take kills outright; an NPC at 0 HP dies. Damage to a PC who
/// is already Down is a death-save failure, two from a Critical Hit (`critical`); a third failure kills (#26).
let hurt (critical: bool) (character: Character) (amount: int) (damageType: DamageType) (reason: string) =
    // SRD 5.2.1 Rage: "Resistance to Bludgeoning, Piercing, and Slashing damage" (Resistance halves, rounded down; #27).
    let amount =
        match damageType with
        | Bludgeoning
        | Piercing
        | Slashing when Sheet.raging character -> amount / 2
        | _ -> amount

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

/// `hurt` by anything but a Critical Hit.
let damage (character: Character) (amount: int) (damageType: DamageType) (reason: string) =
    hurt false character amount damageType reason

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
    let hurt = hurt critical character amount damageType reason

    // The save's DC is half the damage taken: what the Damaged event records, after resistance (Rage halves B/P/S).
    let taken =
        hurt
        |> List.sumBy (function
            | Damaged(_, dealt, _, _, _) -> dealt
            | _ -> 0)

    let saved = hurt @ snd (Spellcasting.concentrationSave rng (Evolve.fold world hurt) character.Id taken)
    // A Rage ends when its bearer falls (#27).
    saved @ ClassFeatures.lapses (Evolve.fold world saved)

/// Healing up to the HP maximum; Healed records what was restored, not the roll (#88). Waking from Down ends
/// Unconscious but leaves the character Prone (SRD 5.2.1 Unconscious: "When this condition ends, you remain Prone").
let heal (character: Character) (amount: int) =
    let hp =
        { character.Hp with
            Current = min character.Hp.Max (character.Hp.Current + amount) }

    [ Healed(character.Id, hp.Current - character.Hp.Current, hp)
      if character.Life = Down && hp.Current > 0 then
          LifeChanged(character.Id, Alive)
          ConditionRemoved(character.Id, Unconscious) ]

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

/// Conditions whose time is up when the clock reaches `now`. A downed character's Unconscious and Prone never expire:
/// only healing ends them (#82, #94), even if a timed Prone was there before the fall.
let expiries (world: World) (now: int) =
    [ for character in world.Characters.Values do
          for KeyValue(condition, until) in character.Conditions do
              match until with
              | Some _ when (condition = Unconscious || condition = Prone) && character.Life = Down -> ()
              | Some(GameTime expiresAt) when expiresAt <= now -> ConditionRemoved(character.Id, condition)
              | _ -> ()
          // A Concentration spell whose duration is up ends, with what it held (#24).
          match character.Concentration with
          | Some { Until = Some(GameTime endsAt) } when endsAt <= now ->
              yield! Spellcasting.endConcentration world character "its duration ended"
          | _ -> ()
      // Class features in effect whose time is up (#27).
      yield! ClassFeatures.expiries world now ]

/// Move the clock on by `seconds`: whole minutes as TimeAdvanced, the rest as SecondsPassed, then the conditions
/// whose time is up at the minute the clock reaches.
let passTime (world: World) (seconds: int) =
    let minutes, rest = seconds / 60, seconds % 60

    [ if minutes > 0 then
          TimeAdvanced minutes
      if rest > 0 then
          SecondsPassed rest ]
    @ expiries world (World.minutes world.Clock + (world.Seconds + seconds) / 60)

let advanceTime (world: World) (minutes: int) = passTime world (minutes * 60)

/// The events that end a fight (#142, docs/design/conditions.md §3). The rounds played reach the clock, 6 seconds
/// each (minute expiries that are due end); a round timer due at this round's end ends its condition; every other
/// timer becomes a minute expiry, counted from the minute the clock has reached (rounded up, so never early) with
/// the rounds left rounded up to minutes (`ConditionTimed`: the condition is not new). A downed character's
/// Unconscious and Prone stay as they are (healing ends them, as in `expiries`). Then `FightEnded`.
let endFight (world: World) (ending: FightEnd) =
    match world.Combat with
    | None -> [ FightEnded ending ]
    | Some combat ->
        let time = passTime world (World.secondsPerRound * combat.Round)
        let after = Evolve.fold world time
        let reached = World.minutes after.Clock + (if after.Seconds > 0 then 1 else 0)

        let carried =
            [ for timer in combat.Timers do
                  let held =
                      after.Characters.TryFind timer.Who
                      |> Option.exists (fun character ->
                          character.Conditions.ContainsKey timer.Condition
                          && not ((timer.Condition = Unconscious || timer.Condition = Prone) && character.Life = Down))

                  let left = timer.EndsAfterRound - combat.Round

                  if held && left <= 0 then
                      ConditionRemoved(timer.Who, timer.Condition)
                  elif held then
                      ConditionTimed(timer.Who, timer.Condition, GameTime(reached + (left + 9) / 10)) ]

        time @ carried @ [ FightEnded ending ]

/// How long a condition lasts when the model gives no minutes (#138, docs/design/conditions.md §2): the SRD 5.2.1's
/// most common figure for it. None: no clock (Petrified lasts until magic removes it; Prone ends on the next act,
/// #87).
let conditionSpan (condition: Condition) =
    match condition with
    | Prone
    | Petrified -> None
    // "until the end of its next turn" (Sleep's first save, Stunning Strike): momentary.
    | Incapacitated
    | Stunned -> Some(Spells.Rounds 1)
    // Charm Person and Invisibility last an hour; "the Poisoned condition for 1 hour" (Potion of Poison, poisons).
    | Charmed
    | Invisible
    | Poisoned -> Some(Spells.Hours 1)
    // "for 1 minute" (Blindness/Deafness, Fear, Hold Person, Sleep, Entangle). For Grappled and Restrained the minute
    // is the backstop behind the escape check (`breakFree`): ten tries, one a round.
    | Blinded
    | Deafened
    | Frightened
    | Grappled
    | Paralyzed
    | Restrained
    | Unconscious -> Some(Spells.Minutes 1)

/// The events of the Resolver's AddCondition (#138, docs/design/conditions.md §2): every condition gets an end that
/// code owns. Positive minutes are kept; with none (null, 0 or less) the condition lasts its `conditionSpan`. In a
/// fight the duration is a round timer (§8.3, #103: 10 rounds a minute, ending after round `current + rounds`, with
/// no minute expiry while it runs; `endFight` carries it to the clock); outside one a minute expiry, rounded up part
/// way through a minute so it never ends early (#1). A re-add keeps the later end: it never shortens a condition
/// or removes its expiry, and one a Concentration spell holds stays the spell's. Without a clock: Prone (it ends on
/// the next act, #87; its minutes are ignored, #5), Petrified, and a downed character's Unconscious and Prone (#82,
/// #94: healing ends those, so a timed one is accepted with no expiry rather than refused).
let addCondition (world: World) (character: Character) (condition: Condition) (minutes: int option) =
    let id = character.Id
    let downed = (condition = Unconscious || condition = Prone) && character.Life = Down
    let running = character.Conditions.TryFind condition

    let span =
        match minutes with
        | Some given when given > 0 && condition <> Prone -> Some(Spells.Minutes given)
        | _ -> conditionSpan condition

    let timer =
        world.Combat
        |> Option.bind (fun combat ->
            combat.Timers |> List.tryFind (fun timer -> timer.Who = id && timer.Condition = condition))

    let spellHeld =
        running = Some None
        && timer.IsNone
        && world.Characters.Values
           |> Seq.exists (fun caster ->
               caster.Concentration
               |> Option.exists (fun held -> held.Holds |> List.contains { Bearer = id; Effect = condition }))

    let events =
        match span, world.Combat with
        | _ when downed -> [ ConditionAdded(id, condition, None) ]
        | None, _ -> [ ConditionAdded(id, condition, None) ]
        | Some _, _ when spellHeld -> []
        | Some span, Some combat ->
            let ends = combat.Round + Spellcasting.roundsOf span

            match running, timer with
            | Some _, Some current when current.EndsAfterRound >= ends -> []
            // A minute expiry from before the fight that is the later end stays.
            | Some(Some(GameTime at)), None when at >= World.startMinute world + Spellcasting.minutesOf span -> []
            | _ ->
                [ ConditionAdded(id, condition, None)
                  RoundTimerSet
                      { Who = id
                        Condition = condition
                        EndsAfterRound = ends } ]
        | Some span, None ->
            let ends = World.startMinute world + Spellcasting.minutesOf span

            match running with
            | Some(Some(GameTime at)) when at >= ends -> []
            | _ -> [ ConditionAdded(id, condition, Some(GameTime ends)) ]

    events
    // SRD 5.2.1 Unconscious: "You have the Incapacitated and Prone conditions"; Prone stays after (#88).
    @ [ if condition = Unconscious && character.Conditions.TryFind Prone <> Some None then
            ConditionAdded(id, Prone, None) ]

/// The escape check (#138, docs/design/conditions.md §4). SRD 5.2.1 "Ending a Grapple": "A Grappled creature can use
/// its action to make a Strength (Athletics) or Dexterity (Acrobatics) check against the grapple's escape DC, ending
/// the condition on itself on a success"; nets and the spells that restrain say the same of Restrained. A Grappled
/// or Restrained character who succeeds on their own Strength or Dexterity check is free of both. The DC is the
/// check's own (the Interpreter's pick): code does not know what holds them.
let breakFree (actor: Character) (roll: RollResult) =
    match roll with
    | Checked(who,
              (SkillCheck Athletics | SkillCheck Acrobatics | AbilityCheck Strength | AbilityCheck Dexterity),
              _,
              _,
              true) when who = actor.Id ->
        [ for condition in [ Grappled; Restrained ] do
              if actor.Conditions.ContainsKey condition then
                  ConditionRemoved(actor.Id, condition) ]
    | _ -> []

/// The longest a page may take: 30 days (as AdvanceTime).
let longestPageMinutes = 60 * 24 * 30

/// The shortest: one 6-second round, so every page moves the clock a little (#1).
let shortestPageSeconds = 6

/// A page's time in seconds, clamped rather than refused: Moments 6 to 59 seconds, Minutes and Hours at least one
/// and at most 30 days, Travel worked out from the miles, pace and terrain (`Srd.travelMinutes`), at least 6 seconds.
let secondsOf (time: TimePassed) =
    let minutes count = max 1 (min longestPageMinutes count) * 60

    match time with
    | Moments seconds -> max shortestPageSeconds (min 59 seconds)
    | Minutes count -> minutes count
    | Hours count -> minutes (max 1 (min (longestPageMinutes / 60) count) * 60)
    | Travel(miles, pace, terrain) ->
        let journey = Srd.travelMinutes (min 1000 miles) pace terrain
        max shortestPageSeconds (min longestPageMinutes journey * 60)

/// The time a page takes (#1, like a tabletop DM): the Resolver's pick, in seconds by `secondsOf`. Nothing on a page
/// with a rest (the rest already moved the clock) or in a fight (rounds keep the time there, docs/combat-rounds.md
/// §8.3).
let pageTime (world: World) (rested: bool) (time: TimePassed) =
    if rested || world.Combat.IsSome then [] else passTime world (secondsOf time)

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
                  yield! Spellcasting.levelUp character newLevel
                  yield! ClassFeatures.levelUp character newLevel ]

/// XP for every living party member, and any level-ups it brings.
let awardXp (world: World) (size: XpAward) = grantXp world (Srd.xpAward size (partyLevel world))

/// The SRD XP of a defeated foe, from its stat block (a NonPlayer with none recorded counts as a commoner;
/// anyone else, or an unknown id, is worth nothing).
let foeXp (world: World) (foe: CharacterId) =
    world.Characters.TryFind foe
    |> Option.filter (fun character -> character.Kind = NonPlayer)
    |> Option.map (fun character ->
        character.StatBlock |> Option.bind Srd.tryStatBlock |> Option.defaultValue Srd.commoner |> _.Xp)
    |> Option.defaultValue 0

/// What each living party member earns for a fight (SRD 5.2.1): the stat-block XP of every foe defeated (Dead, Down,
/// Yielded or Fled), shared among the party members who are not Dead, rounded down.
let fightXpEach (world: World) (defeated: CharacterId list) =
    let sharers =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.filter (fun character -> character.Life <> Dead)
        |> List.length

    if sharers = 0 then 0 else (defeated |> List.distinct |> List.sumBy (foeXp world)) / sharers

/// Code's XP for a fight that has ended, with any level-ups it brings (replaces the Resolver's `AwardXp` there).
let awardFightXp (world: World) (defeated: CharacterId list) =
    match fightXpEach world defeated with
    | 0 -> []
    | amount -> grantXp world amount

/// The XP a completed quest pays each living party member (#133): a High award for the party's level (SRD "XP Budget
/// per Character"), as the design's move 6 says.
let questXp (world: World) = awardXp world High

/// Spend Hit Dice one at a time (rolled, plus Con) while at least half a die's worth of HP is missing.
/// Returns the HP and Hit Dice left.
[<TailCall>]
let rec private spendHitDice (rng: Rng) (character: Character) hp dice =
    if dice > 0 && character.Hp.Max - hp >= character.HitDie / 2 + 1 then
        let _, rolled =
            Rng.roll rng (Dice.d 1 character.HitDie |> Dice.plus (Sheet.modifier character Constitution))
        // SRD 5.2.1 Short Rest: "You regain Hit Points equal to the total (minimum of 1 Hit Point)" (#88).
        spendHitDice rng character (min character.Hp.Max (hp + max 1 rolled)) (dice - 1)
    else
        hp, dice

/// Arcane Recovery (Wizard 1, #27): "When you finish a Short Rest, you can choose expended spell slots to recover",
/// of "a combined level equal to no more than half your Wizard level (round up), and none of the slots can be level 6
/// or higher", once per Long Rest. Code chooses: the highest expended slots that fit, on the first Short Rest with a
/// slot spent (docs/rules-cuts.md). Nothing happens, and the use is kept, when no slot is spent.
let arcaneRecovery (character: Character) =
    let pool = Features.Pools.arcaneRecovery

    match character.Resources.TryFind pool with
    | Some recovery when recovery.Current > 0 && Sheet.hasFeature character Features.ArcaneRecovery ->
        let recovered, _ =
            [ 5..-1..1 ]
            |> List.mapFold
                (fun budget level ->
                    match character.Resources.TryFind(Spellcasting.slotPool level) with
                    | Some slots when slots.Current < slots.Max && level <= budget ->
                        let taken = min (slots.Max - slots.Current) (budget / level)

                        Some(ResourceSet(character.Id, Spellcasting.slotPool level, slots.Current + taken)),
                        budget - taken * level
                    | _ -> None, budget)
                ((character.Level + 1) / 2)

        match List.choose id recovered with
        | [] -> []
        | slots -> slots @ [ ResourceSet(character.Id, pool, recovery.Current - 1) ]
    | _ -> []

/// Rests for the whole party (SRD). Short rest: one hour; spend Hit Dice (rolled, plus Con) while at least
/// half a die's worth of HP is missing; short-rest pools refill. Long rest: eight hours; full HP, all Hit Dice,
/// every pool, one level of Exhaustion removed.
/// A stable character who is Down wakes on a rest (docs/rules-cuts.md): on a short rest with 1 HP (the SRD's "a stable
/// creature regains 1 HP after 1d4 hours") and may then spend Hit Dice; on a long rest, fully healed. One still
/// making death saves gains nothing from it (#26); the page's death save still comes. The dead stay dead.
let rest (rng: Rng) (world: World) (kind: RestKind) =
    let members =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.filter (fun character -> character.Life <> Dead && not (DeathSaves.rolling character))

    // Short rest: pools that refill on one, and one use of those that regain one (Rage, Second Wind, Channel
    // Divinity, Wild Shape; #27). Long rest: every pool.
    let refill (character: Character) (kind: RestKind) =
        [ for KeyValue(name, resource) in character.Resources do
              if resource.Current < resource.Max then
                  match kind, resource.Recharge with
                  | ShortRest, OnShortRest
                  | LongRest, (OnShortRest | OnLongRest | OneOnShortRest) ->
                      ResourceSet(character.Id, name, resource.Max)
                  | ShortRest, OneOnShortRest -> ResourceSet(character.Id, name, resource.Current + 1)
                  | _ -> () ]

    // An hour or more of rest ends lying down: a Prone member who is awake gets up (a downed one wakes first; a
    // knocked-out one stays down). The SRD leaves a woken creature Prone; standing costs only movement (#88).
    let standUp (character: Character) =
        [ if
              character.Conditions.ContainsKey Prone
              && not (character.Life = Alive && character.Conditions.ContainsKey Unconscious)
          then
              ConditionRemoved(character.Id, Prone) ]

    // The clock moves after the recovery, against the world it leaves, so a condition the recovery already
    // ended (a downed PC's Unconscious) is not removed a second time by expiry (#82).
    let thenTime minutes recovery = recovery @ advanceTime (Evolve.fold world recovery) minutes

    match kind with
    | ShortRest ->
        [ for character in members do
              let hp, dice =
                  spendHitDice
                      rng
                      character
                      (if character.Life = Down then 1 else character.Hp.Current)
                      character.HitDice.Current

              if dice <> character.HitDice.Current then
                  HitDiceSet(character.Id, dice)

              if hp <> character.Hp.Current then
                  yield! heal character (hp - character.Hp.Current)

              yield! refill character ShortRest
              yield! arcaneRecovery character
              yield! standUp character ]
        |> thenTime 60
    | LongRest ->
        [ for character in members do
              if character.Hp.Current < character.Hp.Max then
                  yield! heal character (character.Hp.Max - character.Hp.Current)

              if character.HitDice.Current < character.HitDice.Max then
                  HitDiceSet(character.Id, character.HitDice.Max)

              yield! refill character LongRest
              yield! standUp character

              if character.Exhaustion > 0 then
                  ExhaustionSet(character.Id, character.Exhaustion - 1) ]
        |> thenTime 480
        |> fun events -> events @ [ LongRestEnded (Evolve.fold world events).Clock ]

/// Minutes that must pass after a long rest ends before another may start (SRD 5.2.1: 16 hours).
let longRestGap = 16 * 60

/// "11 hours", "1 hour 30 minutes", "1 minute".
let private duration (minutes: int) =
    let part count unit = if count = 1 then $"1 {unit}" else $"{count} {unit}s"

    [ if minutes / 60 > 0 then
          part (minutes / 60) "hour"
      if minutes % 60 > 0 then
          part (minutes % 60) "minute" ]
    |> String.concat " "

/// Why a rest of this kind cannot start now: a long rest less than 16 hours after the last one ended (#158, SRD).
/// A short rest is always allowed.
let restRefusal (world: World) (kind: RestKind) =
    match kind, world.LastLongRest with
    | LongRest, Some(GameTime ended) ->
        let left = ended + longRestGap - World.minutes world.Clock

        if left > 0 then
            Some
                $"the party cannot take another long rest yet: 16 hours must pass after the last one ended ({duration left} left)"
        else
            None
    | _ -> None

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

// ---------- the encounter budget (#134) ----------

/// Whether a Hostile arrival (`arrival` as it would stand, Hostile, at its place) fits the encounter budget. A refusal
/// is `Encounter.refusal`: its first line's wording stays fixed (Eval's rejection kinds), the rest names what fits (#169).
let private withinBudget (ctx: Ctx) (world: World) (arrival: Character) (refused: Encounter.Refused) : V<unit> =
    let checkedAt, oneOver =
        match ctx.Budget with
        | Budget.Unchecked -> None, false
        | Budget.OneOver tier -> Some tier, true
        | Budget.Strict tier -> Some tier, false
        | Budget.StrictUntilNewPlace(tier, _) -> Some tier, false

    match checkedAt |> Option.bind (fun tier -> Encounter.over tier world arrival) with
    | None -> Ok()
    // The chapter's one foe over the budget, if the foes already there fit it and with it they fit the ceiling.
    | Some over when oneOver && over.WithinCeiling -> Ok()
    | Some over -> Error(Encounter.refusal oneOver refused over)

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
        Srd.chosen spec.StatBlock |> Option.bind Srd.tryStatBlock |> Option.defaultValue Srd.commoner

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
          HitDice =
            { Current = statBlock.Hp.Count
              Max = statBlock.Hp.Count
              Recharge = OnLongRest }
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
          Concentration = None
          Active = None
          DeathSaves = None }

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

          if equip then
              Equipped(id, item.Id) ]

/// The events for a condition on a living character, once its checks have passed: the AddCondition op's, and code's
/// own for a won shove or grapple (Rulings, #133). The duration rules are `addCondition`'s (#138).
let conditionAdded (world: World) (character: Character) (condition: Condition) (minutes: int option) =
    addCondition world character condition minutes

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
                      (Srd.chosen spec.StatBlock |> Option.forall (Srd.tryStatBlock >> Option.isSome)),
                      $"""unknown stat block; use one of: {Srd.statBlockKeys |> String.concat ", "}, or {Srd.noKey}"""
                      // Each carried thing becomes an item with an id from its name.
                      for name in spec.Carrying do
                          Slug.ofName name <> "", $"Carrying: '{name}' is not a name (it gives an empty id)" ]

            // A named person who is already here is not made again (#55): the Resolver is told their id, and the
            // metric of the same name (Eval Recreations) counts what slips by. Kinds and roles ("Wolf", "Hooded
            // Figure") are crowds and may repeat; so may the dead.
            do!
                world.Characters.Values
                |> Seq.tryFind (fun earlier ->
                    Names.isNamedPerson spec.Name
                    && Names.nameKey earlier.Name = Names.nameKey spec.Name
                    && earlier.Life <> Dead
                    && (earlier.Location = world.PartyLocation || earlier.Location = locationId))
                |> function
                    | Some existing ->
                        Error
                            [ $"{existing.Name} is already here, with the id '{Id.character existing.Id}': refer to that id, do not create them again" ]
                    | None -> Ok()

            let events = newNpc world spec locationId (CharacterId id)

            do!
                events
                |> List.tryPick (fun event ->
                    match event with
                    | CharacterCreated character when character.Attitude = Hostile -> Some character
                    | _ -> None)
                |> Option.map (fun character ->
                    withinBudget
                        ctx
                        world
                        character
                        (Encounter.Created(character.Name, defaultArg character.StatBlock Srd.commoner.Key)))
                |> Option.defaultValue (Ok())

            return events
        }

    | CreateItem spec ->
        validation {
            let! id = newId world spec.Name
            and! newHolder = holder world None spec.Destination

            and! kind =
                let key = Srd.chosen spec.SrdKey |> Option.map Slug.ofName

                match spec.Category with
                | ItemCategory.Gear -> Ok Gear
                | ItemCategory.Treasure -> Ok(Treasure(max 0 (defaultArg spec.ValueCp 0)))
                | ItemCategory.Weapon ->
                    key
                    |> Option.bind Srd.tryWeapon
                    |> Option.map (fun weapon -> Weapon weapon.Key)
                    |> Result.requireSome
                        [ $"""a weapon needs an SRD key; use one of: {Srd.weapons |> List.map _.Key |> String.concat ", "}""" ]
                | ItemCategory.Armor ->
                    key
                    |> Option.bind Srd.tryArmor
                    |> Option.map (fun armor -> Armor armor.Key)
                    |> Result.requireSome
                        [ $"""armour needs an SRD key; use one of: {Srd.armor |> List.map _.Key |> String.concat ", "}""" ]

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

            and! connect = spec.ConnectTo |> Option.traverseResult (place world)

            and! () = require [ notBlank "Name" spec.Name; notBlank "Visual" spec.Visual ]

            let here = LocationId id

            // Entering needs a route from the party's place (#83): the new place must join one the party can reach
            // by exits, here included. That is MoveParty's rule, so it allows exactly what CreateLocation (not
            // entering) followed by MoveParty already allows; joining only "here" would make the one op stricter
            // than the two.
            let! () =
                require
                    [ not spec.PartyEntersNow || world.Combat.IsNone,
                      "the party is in a fight; it leaves only by a Flee order (#99)"
                      not spec.PartyEntersNow || connect.IsSome,
                      "the party can only enter a new place connected to a known one"
                      not spec.PartyEntersNow || connect |> Option.forall (reachable world world.PartyLocation),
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
                      ExitAdded(
                          from,
                          { To = here
                            Label = spec.WayThere
                            Tags = Set.empty }
                      )

                      ExitAdded(
                          here,
                          { To = from
                            Label = spec.WayBack
                            Tags = Set.empty }
                      )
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

            return
                [ ExitAdded(
                      origin.Id,
                      { To = endpoint.Id
                        Label = label
                        Tags = Set.empty }
                  ) ]
        }

    | MoveCharacter(who, toward) ->
        validation {
            let! character = findCharacter world who
            and! destination = place world toward

            do!
                require
                    [ character.Kind = NonPlayer,
                      $"{character.Name} is in the party; the party moves together (MoveParty)"
                      alive character
                      not (inFight world character.Id), $"{character.Name} is in the fight; code moves combatants (#99)" ]

            // A Hostile foe moved in is an arrival at its new place (#171).
            do!
                if character.Attitude = Hostile && character.Life = Alive && character.Location <> destination then
                    withinBudget
                        ctx
                        world
                        { character with
                            Location = destination }
                        (Encounter.Moved(character.Name, placeName world destination))
                else
                    Ok()

            return [ CharacterMoved(character.Id, destination) ]
        }

    | MoveParty toward ->
        validation {
            let! destination = findLocation world toward

            do!
                require
                    [ world.Combat.IsNone, "the party is in a fight; it leaves only by a Flee order (#99)"
                      destination.Id <> world.PartyLocation, "the party is already there"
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
                    let! owner =
                        unequip
                        |> List.tryPick (function
                            | Unequipped(owner, _) -> Some owner
                            | _ -> None)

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
                |> Seq.filter (fun content ->
                    content.Holder = InContainer item.Id && not (content.Tags.Contains "destroyed"))
                |> Seq.map (fun content -> ItemTransferred(content.Id, item.Holder))
                |> Seq.toList

            // Whoever wore it (a shield, armour) may have a new AC.
            return
                wearers
                |> List.fold
                    (fun events wearer -> acAfter world wearer events)
                    (unequip @ spilled @ [ ItemDestroyed(item.Id, reason) ])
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
            return damageRolled ctx.Rng world false character amount damageType reason
        }

    | Fall(who, feet, reason) ->
        validation {
            let! character = findCharacter world who
            do! require [ alive character; feet >= 0, "Feet must not be negative" ]

            match Srd.fallDamage feet with
            | None -> return [] // under 10 feet: no damage (SRD)
            | Some dice ->
                let _, amount = Rng.roll ctx.Rng dice
                let hurt = damageRolled ctx.Rng world false character amount Bludgeoning reason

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
            // No minutes (null, 0 or less) is never refused: code picks the duration (#138, `addCondition`).
            do! require [ alive character ]
            return addCondition world character condition minutes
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
                      character.Attitude <> attitude, $"{character.Name} is already {attitude}"
                      // A foe stops fighting only with a cause this round (§3.2), not because the fight is dull.
                      not (
                          foeInFight world character.Id
                          && character.Attitude = Hostile
                          && not (ctx.MayStopFighting.Contains character.Id)
                      ),
                      $"{character.Name} has no cause to stop fighting" ]

            // Turning on the party is a Hostile arrival (#134); an attack still turns anyone Hostile (Mechanics).
            do!
                if attitude = Hostile && character.Kind = NonPlayer && character.Life = Alive then
                    withinBudget
                        ctx
                        world
                        { character with Attitude = Hostile }
                        (Encounter.Turned(character.Name, character.Attitude))
                else
                    Ok()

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

            // A completed quest pays High XP by rule (#133, move 6 of the #130 audit); a failed one pays nothing.
            return
                match op with
                | CompleteQuest _ -> QuestEnded(quest.Id, Completed outcome) :: questXp world
                | _ -> [ QuestEnded(quest.Id, Failed outcome) ]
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

    // Code pays quests and foes by rule (#133); the Resolver's own award is a small bonus for clever play, so
    // any size it asks for pays Low.
    | AwardXp(reason, _) ->
        validation {
            do! require [ notBlank "reason" reason; not world.Party.IsEmpty, "there is no party" ]
            return awardXp world Low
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
                |> Result.requireSome
                    [ $"""{character.Name} has no resource '{name}' (has: {character.Resources.Keys |> String.concat ", "})""" ]

            do!
                require
                    [ amount > 0, "amount must be positive"
                      resource.Current >= amount, $"{character.Name} has only {resource.Current} {name}"
                      // A slot is spent by the cast itself (#119), never by an op.
                      not (name = Spellcasting.pactPool || name.StartsWith "spell-slots-"),
                      "spell slots are spent by casting, not by an op"
                      // A feature's uses are spent by the feature itself (#27, `useFeature`), never by an op.
                      not (Features.isPool name), "a class feature's uses are spent by using it, not by an op" ]

            return [ ResourceSet(character.Id, name, resource.Current - amount) ]
        }

    | ChangeGold(who, cp) ->
        validation {
            let! character = findCharacter world who

            do!
                require
                    [ cp <> 0, "cp must not be zero"
                      character.Gold + cp >= 0, $"{character.Name} has only {character.Gold} cp" ]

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

    // No events here: initiative is rolled at commit (`Combat.ambush`), against the page's final world.
    | StartFight(foes, _, _) ->
        validation {
            let! characters = foes |> List.distinct |> List.traverseValidationA (findCharacter world)

            do!
                require
                    [ world.Combat.IsNone, "a fight is already on"
                      not foes.IsEmpty, "name the foes"
                      yield!
                          characters
                          |> List.collect (fun foe ->
                              [ foe.Kind = NonPlayer, $"{foe.Name} is in the party"
                                foe.Location = world.PartyLocation, $"{foe.Name} is not here"
                                foe.Life = Alive, $"{foe.Name} cannot fight"
                                foe.Attitude = Hostile, $"{foe.Name} is not hostile" ]) ]

            return []
        }

/// Apply ops in order, each against the world left by the ones before. Rejected ops change nothing.
let applyOps (ctx: Ctx) (world: World) (ops: Op list) =
    // An op that brings on the chapter's one foe over the encounter budget spends it (#134): later ops are Strict.
    let spends tier (world: World) (decided: Event list) =
        decided
        |> List.exists (fun event ->
            match event with
            | CharacterCreated character when character.Attitude = Hostile ->
                (Encounter.over tier world character).IsSome
            | AttitudeChanged(who, Hostile) ->
                world.Characters.TryFind who
                |> Option.exists (fun character ->
                    (Encounter.over tier world { character with Attitude = Hostile }).IsSome)
            | CharacterMoved(who, toward) ->
                world.Characters.TryFind who
                |> Option.exists (fun character ->
                    character.Attitude = Hostile
                    && character.Life = Alive
                    && character.Location <> toward
                    && (Encounter.over tier world { character with Location = toward }).IsSome)
            | _ -> false)

    // An op that brings the party to a new place begins a new chapter: the allowance is back (#171).
    let newPlace (visited: Set<LocationId>) (decided: Event list) =
        decided
        |> List.exists (fun event ->
            match event with
            | PartyMoved(toward, _) -> not (visited.Contains toward)
            | _ -> false)

    let folder (ctx: Ctx, world, events, rejections) op =
        match decide ctx world op with
        | Ok decided ->
            let ctx =
                match ctx.Budget with
                | Budget.OneOver tier when spends tier world decided -> { ctx with Budget = Budget.Strict tier }
                | Budget.StrictUntilNewPlace(tier, visited) when newPlace visited decided ->
                    { ctx with
                        Budget = Budget.OneOver tier }
                | _ -> ctx

            // Concentration ends for anyone the op left unable to act (#24): a condition, a fall to 0 HP.
            let decided = decided @ Spellcasting.lapses (Evolve.fold world decided)
            // So does a Rage, or one whose bearer put on Heavy armour (#27).
            let decided = decided @ ClassFeatures.lapses (Evolve.fold world decided)
            ctx, Evolve.fold world decided, events @ decided, rejections
        | Error errors -> ctx, world, events, rejections @ [ { Op = op; Errors = errors } ]

    let _, after, events, rejections = ops |> List.fold folder (ctx, world, [], [])
    after, events, rejections

// ---------- spellcasting (#24, SRD 5.2.1) ----------

/// A request to cast a spell. Code-side only: the model-facing order that makes one arrives with the wiring ticket.
type Cast =
    { Caster: CharacterId
      Spell: string // SRD key, e.g. "fire-bolt"
      SlotLevel: int option // None: the lowest slot left of the spell's level or higher (a Warlock: their pact slot)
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
                // SRD 5.2.1: a spell can use a slot of its level or higher. Unasked, the lowest one left (#160).
                let left level =
                    character.Resources.TryFind(Spellcasting.slotPool level)
                    |> Option.exists (fun slots -> slots.Current >= 1)

                let level =
                    asked
                    |> Option.orElse ([ spell.Level .. 9 ] |> List.tryFind left)
                    |> Option.defaultValue spell.Level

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
                  ConditionAdded(
                      bearer.Id,
                      condition,
                      Some(GameTime(World.startMinute world + Spellcasting.minutesOf span))
                  ) ]

    let holds =
        if spell.Concentration then
            fresh
            |> List.map (fun condition ->
                { Bearer = bearer.Id
                  Effect = condition })
        else
            []

    events, holds

/// An NPC hit by a harmful spell turns Hostile, as one attacked does (Mechanics.strike); a dead one does not. Pass the
/// target as the hit left it.
let private provoked (target: Character) =
    [ if target.Kind = NonPlayer && target.Life <> Dead && target.Attitude <> Hostile then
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
/// `free`: a class feature's pool that pays for the cast instead of a slot, for a spell the feature always has
/// `atThing`: aimed at no creature (`castAtThing`), so no target is needed and nothing is rolled.
/// prepared (Favored Enemy's Hunter's Mark, Paladin's Smite's Divine Smite; #27), cast at its own level.
let private castPaid (atThing: bool) (free: string option) (rng: Rng) (world: World) (request: Cast) : V<CastOutcome> =
    validation {
        let! caster = findCharacter world request.Caster

        let! spell =
            Spells.tryFind request.Spell
            |> Result.requireSome [ $"'{request.Spell}' is not an SRD spell of levels 0 to 3" ]

        let! entry = Sheet.casting caster |> Result.requireSome [ $"{caster.Name} casts no spells" ]

        do!
            require
                [ Sheet.canAct caster, $"{caster.Name} cannot act right now"
                  free.IsSome || caster.Spells |> Option.exists _.Contains(spell.Key),
                  $"""{caster.Name} does not know {spell.Name} (knows: {caster.Spells |> Option.defaultValue Set.empty |> String.concat ", "})"""
                  // SRD 5.2.1 Armor Training: without training, "you can't cast spells" (#85).
                  not (Sheet.wearsUntrainedArmor world caster),
                  $"{caster.Name} cannot cast spells in armour they are not trained with"
                  // SRD 5.2.1 Rage: "you can't cast spells" (#27).
                  not (Sheet.raging caster), $"{caster.Name} cannot cast spells while raging" ]

        let! slotLevel, pool =
            match free with
            | Some name when request.SlotLevel |> Option.forall ((=) spell.Level) -> Ok(spell.Level, Some name)
            | Some _ -> Error [ $"a free {spell.Name} is cast at level {spell.Level}" ]
            | None -> slotFor caster entry spell request.SlotLevel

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
                  atThing || not resolved || spell.Targets = Spells.SelfOnly || not request.Targets.IsEmpty,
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
        let aimed =
            if request.Targets.IsEmpty && spell.Targets = Spells.SelfOnly then
                [ caster.Id ]
            else
                request.Targets

        let hurt (state: Resolving) (target: Character) amount damageType =
            if amount > 0 && target.Life <> Dead then
                damageRolled rng state.World false target amount damageType reason
            else
                []

        let resolvedState =
            match spell.Effect with
            | _ when atThing && request.Targets.IsEmpty -> push start [ Unrolled caster.Id ] [] []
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
                            // Innate Sorcery: "Advantage on the attack rolls of Sorcerer spells you cast" (#27).
                            let sorcery = if Active.has InnateSorcery caster then [ Advantage ] else []

                            let roll, damageType =
                                Checks.attackWithLine rng state.World (current state caster.Id) target line sorcery

                            match roll with
                            | Attacked(_, _, _, _, _, true, _, amount) ->
                                let damaged = hurt state target amount damageType
                                let afterHit = Evolve.fold state.World damaged

                                // A target the hit killed takes no conditions and is not angered.
                                let bearer = afterHit.Characters[targetId]

                                let conditions, holds =
                                    if bearer.Life = Dead then [], [] else impose afterHit spell bearer attack.OnHit

                                let drained =
                                    if attack.Drain then heal afterHit.Characters[caster.Id] (amount / 2) else []

                                push state [ roll ] (damaged @ conditions @ drained @ provoked bearer) holds
                            | _ -> push state [ roll ] (provoked target) [])
                    start
            | Spells.ForcedSave save ->
                let dc = Sheet.spellSaveDc caster |> Option.defaultValue 10

                // SRD: a spell that damages several targets at once rolls its damage once for all of them.
                let rolled =
                    save.Damage
                    |> Option.map (fun damage ->
                        snd (Rng.roll rng (scaled spell.Scaling steps damage.Dice)), damage.Type)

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
                                if saved || bearer.Life = Dead then
                                    [], []
                                else
                                    impose afterDamage spell bearer save.OnFail

                            // Charm alone does not anger (Charm Person); harm does.
                            let angered =
                                if save.Damage.IsSome || save.OnFail <> [ Charmed ] then provoked bearer else []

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
                        let damaged = hurt state target amount damage.Type
                        let bearer = (Evolve.fold state.World damaged).Characters[targetId]
                        push state [] (damaged @ provoked bearer) [])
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
        // A Rage ends too for anyone the spell incapacitated (#27).
        let lapsed = Spellcasting.lapses resolvedState.World @ ClassFeatures.lapses resolvedState.World

        let concentration =
            [ yield! lapsed
              if spell.Concentration && Sheet.canAct (current resolvedState caster.Id) then
                  ConcentrationStarted(
                      caster.Id,
                      { Spell = spell.Key
                        Until = Spellcasting.until world spell.Duration
                        EndsAfterRound = Spellcasting.untilRound world spell.Duration
                        Holds = resolvedState.Holds }
                  ) ]

        return
            { CastOutcome.Rolls = resolvedState.Rolls
              Events = resolvedState.Events @ concentration
              SlotLevel = slotLevel }
    }

/// Cast a spell, paying with a slot (see `castPaid`).
let cast (rng: Rng) (world: World) (request: Cast) : V<CastOutcome> = castPaid false None rng world request

/// Cast a harmful spell at a thing or a place, with no creature for a target (#119: "Fenn casts burning hands at the
/// crate"): every check of `cast` but the target, and the slot is spent; nothing is rolled, the story tells the rest.
let castAtThing (rng: Rng) (world: World) (request: Cast) : V<CastOutcome> = castPaid true None rng world request

// ---------- class features (#27, SRD 5.2.1) ----------

/// Which class feature to use, and on whom. Code-side only, like `Cast`: the model-facing order that makes one
/// arrives with the wiring ticket. Features that add to a strike or a round (an extra action, extra Unarmed Strikes,
/// a Dodge) spend their use here; the round runner plays the rest (see the hooks below).
[<RequireQualifiedAccess>]
type FeatureUse =
    /// Fighter 1: regain 1d10 + Fighter level Hit Points.
    | SecondWind
    /// Fighter 2: one more action this turn (the round runner plays it).
    | ActionSurge
    /// Barbarian 1: Rage, for up to 10 minutes.
    | Rage
    /// Bard 1: give another creature a Bardic Inspiration die, for an hour.
    | BardicInspiration of target: CharacterId
    /// Paladin 1: restore Hit Points from the pool (only what heals is spent).
    | LayOnHands of target: CharacterId * amount: int
    /// Paladin 1: spend 5 from the pool to end the Poisoned condition.
    | LayOnHandsCure of target: CharacterId
    /// Cleric 2, Channel Divinity: Divine Spark heals, or harms (a Constitution save against the spell save DC).
    | DivineSpark of target: CharacterId * harm: bool
    /// Cleric 2, Channel Divinity: Turn Undead, told by the story (creature types are not on the sheet).
    | TurnUndead
    /// Paladin 3, Channel Divinity: Divine Sense, told by the story.
    | DivineSense
    /// Druid 2: Wild Shape. Temporary Hit Points equal to the Druid level; the beast form is the story's.
    | WildShape
    /// Monk 2, a Focus Point: two Unarmed Strikes (the round runner plays them).
    | FlurryOfBlows
    /// Monk 2, a Focus Point: Disengage and Dodge (the round runner plays the Dodge).
    | PatientDefense
    /// Monk 2, a Focus Point: Disengage and Dash, told by the story (no grid).
    | StepOfTheWind
    /// Sorcerer 1: Innate Sorcery, for 1 minute.
    | InnateSorcery
    /// Warlock 2: regain expended Pact Magic slots, up to half the maximum (round up).
    | MagicalCunning
    /// Ranger 1: Hunter's Mark without a spell slot.
    | FavoredEnemy of target: CharacterId
    /// Paladin 2: Divine Smite without a spell slot.
    | PaladinsSmite

type UseFeature = { User: CharacterId; Use: FeatureUse }

/// What a feature use rolled and did.
type FeatureOutcome =
    { Rolls: RollResult list
      Events: Event list }

/// The feature behind a use, and its cost from the pool.
let private featureOf (use': FeatureUse) =
    match use' with
    | FeatureUse.SecondWind -> Features.SecondWind, 1
    | FeatureUse.ActionSurge -> Features.ActionSurge, 1
    | FeatureUse.Rage -> Features.Rage, 1
    | FeatureUse.BardicInspiration _ -> Features.BardicInspiration, 1
    | FeatureUse.LayOnHands(_, amount) -> Features.LayOnHands, amount
    | FeatureUse.LayOnHandsCure _ -> Features.LayOnHands, 5
    | FeatureUse.DivineSpark _
    | FeatureUse.TurnUndead
    | FeatureUse.DivineSense -> Features.ChannelDivinity, 1
    | FeatureUse.WildShape -> Features.WildShape, 1
    | FeatureUse.FlurryOfBlows
    | FeatureUse.PatientDefense
    | FeatureUse.StepOfTheWind -> Features.MonksFocus, 1
    | FeatureUse.InnateSorcery -> Features.InnateSorcery, 1
    | FeatureUse.MagicalCunning -> Features.MagicalCunning, 1
    | FeatureUse.FavoredEnemy _ -> Features.FavoredEnemy, 1
    | FeatureUse.PaladinsSmite -> Features.PaladinsSmite, 1

/// The Channel Divinity effects each class has at levels 1 to 3 (SRD 5.2.1).
let private channelFor (classKey: string option) (use': FeatureUse) =
    match use', classKey with
    | (FeatureUse.DivineSpark _ | FeatureUse.TurnUndead), Some "cleric"
    | FeatureUse.DivineSense, Some "paladin" -> true
    | (FeatureUse.DivineSpark _ | FeatureUse.TurnUndead | FeatureUse.DivineSense), _ -> false
    | _ -> true

/// Use a class feature (SRD 5.2.1, levels 1 to 3). Refused unless the user can act, their class has the feature at
/// their level, its pool has the uses (or Hit Points, for Lay on Hands) left, and the target suits it (present, not
/// dead; another creature for Bardic Inspiration and Divine Spark). Then the use is spent and code rolls the effect.
/// A refused use draws no dice and changes nothing.
let useFeature (rng: Rng) (world: World) (request: UseFeature) : V<FeatureOutcome> =
    validation {
        let! user = findCharacter world request.User
        let feature, asked = featureOf request.Use
        let pool = Features.poolName feature |> Option.defaultValue ""
        let left = user.Resources.TryFind pool |> Option.map _.Current |> Option.defaultValue 0

        let target =
            match request.Use with
            | FeatureUse.BardicInspiration id
            | FeatureUse.LayOnHands(id, _)
            | FeatureUse.LayOnHandsCure id
            | FeatureUse.DivineSpark(id, _)
            | FeatureUse.FavoredEnemy id -> Some id
            | _ -> None

        do!
            require
                [ Sheet.canAct user, $"{user.Name} cannot act right now"
                  Sheet.hasFeature user feature && channelFor user.Class request.Use,
                  $"""{user.Name} has no {request.Use} (a level {user.Level} {defaultArg user.Class "character"})""" ]

        let! targetCharacter =
            match target with
            | None -> Ok None
            | Some id ->
                match world.Characters.TryFind id with
                | None -> Error [ $"no character with id '{Id.character id}'" ]
                | Some found when found.Location <> user.Location -> Error [ $"{found.Name} is not here" ]
                | Some found when found.Life = Dead -> Error [ $"{found.Name} is dead" ]
                | Some found -> Ok(Some found)

        let other = targetCharacter |> Option.forall (fun found -> found.Id <> user.Id)

        // Lay on Hands spends only what it heals.
        let cost =
            match request.Use, targetCharacter with
            | FeatureUse.LayOnHands(_, amount), Some found -> min amount (found.Hp.Max - found.Hp.Current)
            | _ -> asked

        let pactSlots = user.Resources.TryFind Spellcasting.pactPool

        do!
            require
                [ asked > 0, "the amount must be positive"
                  cost > 0, $"""{targetCharacter |> Option.map _.Name |> Option.defaultValue user.Name} is not hurt"""
                  left >= cost, $"{user.Name} has only {left} {pool} left"
                  (match request.Use with
                   | FeatureUse.BardicInspiration _
                   | FeatureUse.DivineSpark _ -> other
                   | _ -> true),
                  "it must be given to another creature"
                  (match request.Use, targetCharacter with
                   | FeatureUse.BardicInspiration _, Some found -> not (Active.has (Inspired(0, user.Id)) found)
                   | _ -> true),
                  "a creature can have only one Bardic Inspiration die at a time"
                  (match request.Use, targetCharacter with
                   | FeatureUse.LayOnHandsCure _, Some found -> found.Conditions.ContainsKey Poisoned
                   | _ -> true),
                  "only the Poisoned condition is cured"
                  (match request.Use with
                   | FeatureUse.Rage ->
                       not (Sheet.raging user)
                       && not (
                           Sheet.bodyArmor world user
                           |> Option.exists (fun armor -> armor.Category = Srd.ArmorCategory.Heavy)
                       )
                   | FeatureUse.InnateSorcery -> not (Active.has InnateSorcery user)
                   | _ -> true),
                  $"{user.Name} cannot use {request.Use} now (already in effect, or in heavy armour)"
                  (match request.Use with
                   | FeatureUse.MagicalCunning -> pactSlots |> Option.exists (fun slots -> slots.Current < slots.Max)
                   | _ -> true),
                  $"{user.Name} has no expended pact slot" ]

        let spend = ResourceSet(user.Id, pool, left - cost)

        let unrolled events =
            { FeatureOutcome.Rolls = [ Unrolled user.Id ]
              Events = spend :: events }

        let only events =
            { FeatureOutcome.Rolls = []
              Events = spend :: events }

        let freeCast spell targets =
            castPaid
                false
                (Some pool)
                rng
                world
                { Caster = user.Id
                  Spell = spell
                  SlotLevel = None
                  Targets = targets }
            |> Result.map (fun outcome ->
                { FeatureOutcome.Rolls = outcome.Rolls
                  Events = outcome.Events })

        let! outcome =
            match request.Use, targetCharacter with
            | FeatureUse.SecondWind, _ ->
                let _, rolled = Rng.roll rng (Dice.d 1 10 |> Dice.plus user.Level)
                Ok(only (heal user (max 0 rolled)))
            | FeatureUse.Rage, _ ->
                // "You can't maintain Concentration": raging ends it.
                Ok(
                    only (
                        Spellcasting.endConcentration world user "raged"
                        @ [ FeatureStarted(user.Id, ClassFeatures.lasting world Raging 10) ]
                    )
                )
            | FeatureUse.BardicInspiration _, Some found ->
                Ok(
                    only
                        [ FeatureStarted(
                              found.Id,
                              ClassFeatures.lasting world (Inspired(Features.bardicDieAt user.Level, user.Id)) 60
                          ) ]
                )
            | FeatureUse.LayOnHands _, Some found -> Ok(only (heal found cost))
            | FeatureUse.LayOnHandsCure _, Some found -> Ok(only [ ConditionRemoved(found.Id, Poisoned) ])
            | FeatureUse.DivineSpark(_, harm), Some found ->
                // "Roll 1d8 and add your Wisdom modifier" (2d8 at Cleric 7, 3d8 at 13, 4d8 at 18).
                let dice =
                    1
                    + (if user.Level >= 7 then 1 else 0)
                    + (if user.Level >= 13 then 1 else 0)
                    + (if user.Level >= 18 then 1 else 0)

                let _, rolled = Rng.roll rng (Dice.d dice 8 |> Dice.plus (Sheet.modifier user Wisdom))
                let amount = max 0 rolled

                if harm then
                    let dc = Sheet.spellSaveDc user |> Option.defaultValue 10
                    let save = Checks.checkDc rng world found (SavingThrow Constitution) dc Normal

                    let taken =
                        match save with
                        | Checked(_, _, _, _, true) -> amount / 2
                        | _ -> amount

                    let hurt =
                        if taken > 0 then
                            damageRolled rng world false found taken Radiant $"{user.Name}'s Divine Spark"
                        else
                            []

                    Ok
                        { FeatureOutcome.Rolls = [ save ]
                          Events = spend :: hurt @ provoked found }
                else
                    Ok(only (heal found amount))
            | FeatureUse.WildShape, _ ->
                // "Temporary Hit Points equal to your Druid level"; Temporary Hit Points never stack (the higher stays).
                let temp = max user.Hp.Temp user.Level
                Ok(only [ TemporaryHpGained(user.Id, temp - user.Hp.Temp, { user.Hp with Temp = temp }) ])
            | FeatureUse.InnateSorcery, _ ->
                Ok(only [ FeatureStarted(user.Id, ClassFeatures.lasting world InnateSorcery 1) ])
            | FeatureUse.MagicalCunning, _ ->
                match pactSlots with
                | Some slots ->
                    let regained = min (slots.Max - slots.Current) ((slots.Max + 1) / 2)
                    Ok(only [ ResourceSet(user.Id, Spellcasting.pactPool, slots.Current + regained) ])
                | None -> Error [ $"{user.Name} has no pact slots" ]
            | FeatureUse.FavoredEnemy _, Some found -> freeCast "hunters-mark" [ found.Id ]
            | FeatureUse.PaladinsSmite, _ -> freeCast "divine-smite" []
            // The Dodge lasts until the monk's next turn, which is on the next round page: kept as a feature in effect
            // (the round ends it when that turn begins; the round after next and a minute are backstops). Outside a
            // fight there is nobody to dodge.
            | FeatureUse.PatientDefense, _ ->
                match world.Combat with
                | Some combat ->
                    Ok(
                        unrolled
                            [ FeatureStarted(
                                  user.Id,
                                  { Feature = Dodging
                                    Ends = Some(GameTime(World.minutes world.Clock + 1))
                                    EndsAfterRound = Some(combat.Round + 1) }
                              ) ]
                    )
                | None -> Ok(unrolled [])
            | (FeatureUse.ActionSurge | FeatureUse.TurnUndead | FeatureUse.DivineSense | FeatureUse.FlurryOfBlows | FeatureUse.StepOfTheWind),
              _ -> Ok(unrolled [])
            | _, None -> Error [ $"{request.Use} needs a target" ]

        return outcome
    }

// ---------- feature hooks: strike, check, initiative (#27, #190; called by `Mechanics` and `Combat`) ----------

/// Sneak Attack (Rogue 1) after an attack roll: on a hit that qualifies (`ClassFeatures.sneakAttackApplies`, with the
/// roll's own Advantage), the extra d6s, doubled on a Critical Hit. `world` is the world before the hit's damage.
/// Returns the extra damage; 0, and no dice drawn, when it does not apply. `Mechanics.strikeWith` adds it to the
/// hit's own damage (one damage of the weapon's type, one Resistance). Once per turn: the caller asks for one attack
/// a turn.
let sneakAttack (rng: Rng) (world: World) (attacker: Character) (weapon: ItemId option) (roll: RollResult) =
    let weaponData =
        weapon
        |> Option.bind world.Items.TryFind
        |> Option.filter (fun item -> not (item.Tags.Contains "destroyed"))
        |> Option.bind (fun item ->
            match item.Kind with
            | Weapon key -> Srd.tryWeapon key
            | _ -> None)

    match roll with
    | Attacked(_, targetId, _, d20, _, true, critical, _) ->
        match world.Characters.TryFind targetId with
        | Some target when
            target.Life <> Dead
            && ClassFeatures.sneakAttackApplies world attacker target weaponData d20.Advantage
            ->
            snd (Rng.roll rng (ClassFeatures.sneakAttackDice attacker critical))
        | _ -> 0
    | _ -> 0

/// The d20 of a failed check with `bonus` added, and whether it now succeeds (an automatic failure stays failed).
let private boosted (world: World) (roll: RollResult) (bonus: int) =
    match roll with
    | Checked(actor, kind, dc, d20, false) ->
        let raised =
            { d20 with
                Modifier = d20.Modifier + bonus
                Total = d20.Total + bonus }

        let success =
            raised.Total >= dc
            && world.Characters.TryFind actor
               |> Option.exists (fun character -> not (Checks.autoFail character kind))

        Some(Checked(actor, kind, dc, raised, success))
    | _ -> None

/// Bardic Inspiration spent: "when the creature fails a D20 Test, the creature can roll the Bardic Inspiration die and
/// add the number rolled to the d20". Code spends a held die on the first failed check or save (docs/rules-cuts.md).
/// Returns the new roll and the die's end; None, with no dice drawn, for a success or a roller holding no die.
let inspire (rng: Rng) (world: World) (roll: RollResult) =
    match roll with
    | Checked(actor, _, _, _, false) ->
        world.Characters.TryFind actor
        |> Option.bind (Active.tryFind (Inspired(0, actor)))
        |> Option.bind (fun held ->
            match held.Feature with
            | Inspired(sides, _) ->
                let _, rolled = Rng.roll rng (Dice.d 1 sides)

                boosted world roll rolled
                |> Option.map (fun raised -> raised, [ FeatureEnded(actor, held.Feature, "spent on a failed roll") ])
            | _ -> None)
    | _ -> None

/// Tactical Mind (Fighter 2): "When you fail an ability check, you can expend a use of your Second Wind ... roll 1d10
/// and add the number rolled to the ability check ... If the check still fails, this use of Second Wind isn't
/// expended." Code uses it on any failed ability check while a use is left (`Mechanics.rollCheck`). None, with no
/// dice drawn, otherwise.
let tacticalMind (rng: Rng) (world: World) (roll: RollResult) =
    match roll with
    | Checked(actor, (SkillCheck _ | AbilityCheck _), _, _, false) ->
        world.Characters.TryFind actor
        |> Option.filter (fun fighter -> Sheet.hasFeature fighter Features.TacticalMind)
        |> Option.bind (fun fighter ->
            match fighter.Resources.TryFind Features.Pools.secondWind with
            | Some uses when uses.Current > 0 ->
                let _, rolled = Rng.roll rng (Dice.d 1 10)

                boosted world roll rolled
                |> Option.map (fun raised ->
                    match raised with
                    | Checked(_, _, _, _, true) ->
                        raised, [ ResourceSet(actor, Features.Pools.secondWind, uses.Current - 1) ]
                    // Still failing: the use is not expended, and the roll stays as it was (no boosted total shown).
                    | _ -> roll, [])
            | _ -> None)
    | _ -> None

/// Tactical Mind in a contest (a shove, a grapple): the actor's side is an ability check, so a lost contest can add
/// 1d10 to the actor's d20. A win by the new total (the actor must beat the opponent) spends the Second Wind use, and
/// the contest is shown with the boosted roll; a loss keeps the original contest and the use. None, with no dice drawn,
/// when the contest was won, the actor lacks the feature or a use, or the actor fails automatically.
let tacticalMindContest (rng: Rng) (world: World) (kind: CheckKind) (contest: RollResult) =
    match kind, contest with
    | (SkillCheck _ | AbilityCheck _), Contested(actor, actorRoll, opponent, opposingRoll, false) ->
        world.Characters.TryFind actor
        |> Option.filter (fun fighter ->
            Sheet.hasFeature fighter Features.TacticalMind && not (Checks.autoFail fighter kind))
        |> Option.bind (fun fighter ->
            match fighter.Resources.TryFind Features.Pools.secondWind with
            | Some uses when uses.Current > 0 && actorRoll.Total <= opposingRoll.Total ->
                let _, rolled = Rng.roll rng (Dice.d 1 10)

                let raised =
                    { actorRoll with
                        Modifier = actorRoll.Modifier + rolled
                        Total = actorRoll.Total + rolled }

                if raised.Total > opposingRoll.Total then
                    Some(
                        Contested(actor, raised, opponent, opposingRoll, true),
                        [ ResourceSet(actor, Features.Pools.secondWind, uses.Current - 1) ]
                    )
                else
                    Some(contest, [])
            | _ -> None)
    | _ -> None

/// Uncanny Metabolism (Monk 2), when the Monk rolls Initiative: "regain all expended Focus Points ... roll your Martial
/// Arts die, and regain a number of Hit Points equal to your Monk level plus the number rolled", once per Long Rest.
/// Code uses it when a Focus Point is spent (`Combat.atInitiative`). No events, and no dice drawn, otherwise.
let uncannyMetabolism (rng: Rng) (world: World) (who: CharacterId) =
    match world.Characters.TryFind who with
    | Some monk when Sheet.hasFeature monk Features.UncannyMetabolism && Sheet.canAct monk ->
        match
            monk.Resources.TryFind Features.Pools.uncannyMetabolism, monk.Resources.TryFind Features.Pools.focusPoints
        with
        | Some uses, Some focus when uses.Current > 0 && focus.Current < focus.Max ->
            let _, rolled = Rng.roll rng (Dice.d 1 (Features.martialArtsDie monk.Level) |> Dice.plus monk.Level)

            [ ResourceSet(who, Features.Pools.uncannyMetabolism, uses.Current - 1)
              ResourceSet(who, Features.Pools.focusPoints, focus.Max)
              // The use is spent either way; at full HP nothing heals, so no Healed event tells of it.
              if monk.Hp.Current < monk.Hp.Max then
                  yield! heal monk rolled ]
        | _ -> []
    | _ -> []
