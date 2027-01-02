/// Spellcasting (#24, SRD 5.2.1): the slot, the rolls and the events of one cast.
module RPGGen.Core.CastSpell

open FsToolkit.ErrorHandling
open RPGGen.Core.Lookup
open RPGGen.Core.Harm
open RPGGen.Core.Clock
open RPGGen.Core.Rest

/// A request to cast a spell (`Mechanics.castSpell` makes one from an order).
type Cast =
    { Caster: CharacterId
      Spell: string // SRD key, e.g. "fire-bolt"
      SlotLevel: int option // None: the lowest slot left of the spell's level or higher (a Warlock: their pact slot)
      Targets: CharacterId list }

/// What a cast rolled and did.
type CastOutcome =
    { Rolls: RollResult list
      Events: Event list }

/// The cantrip tier at a character level: damage dice (or beams) at levels 1, 5, 11 and 17 (SRD "Cantrip Upgrade").
let private cantripTier (level: int) =
    1 + (if level >= 5 then 1 else 0) + (if level >= 11 then 1 else 0) + (if level >= 17 then 1 else 0)

/// Dice grown by `steps` of the spell's scaling.
let private scaled (scaling: Spells.Scaling) (steps: int) (dice: Dice) =
    match scaling with
    | Spells.ExtraDice extra ->
        { dice with
            Count = dice.Count + extra.Count * steps
            Bonus = dice.Bonus + extra.Bonus * steps }
    | _ -> dice

/// What a cantrip does in the hands of a caster of this level; any other spell as it is from its lowest slot.
let effectAt (level: int) (spell: Spells.SpellData) =
    let steps = if spell.Level = 0 then cantripTier level - 1 else 0

    let grown (damage: Spells.SpellDamage) =
        { damage with
            Dice = scaled spell.Scaling steps damage.Dice }

    match spell.Effect with
    | Spells.SpellAttack attack ->
        Spells.SpellAttack
            { attack with
                Damage = grown attack.Damage
                Rays = attack.Rays + (if spell.Scaling = Spells.ExtraRay then steps else 0) }
    | Spells.ForcedSave save ->
        Spells.ForcedSave
            { save with
                Damage = save.Damage |> Option.map grown }
    | other -> other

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

/// Why the caster has no slot for a spell of their own; None when they have one, or the spell is not theirs.
let slotRefusal (character: Character) (spell: Spells.SpellData) =
    if (Spellcasting.unknownReason character spell).IsSome then
        None
    else
        character.Class
        |> Option.bind (fun key -> Spells.casting |> List.tryFind (fun entry -> entry.Class = key))
        |> Option.bind (fun entry ->
            match slotFor character entry spell None with
            | Error reasons -> List.tryLast reasons
            | Ok _ -> None)

/// Conditions a spell imposes on one creature, and those its Concentration holds. A Concentration spell holds its
/// conditions, also those that are there already for a time: another spell's, or one with a clock (#344). One that is
/// there with no end (a downed character's Prone) needs no holder. Other spells give theirs a clock: the spell's
/// duration (an instantaneous spell's, such as Color Spray's "until the end of your next turn", one round), as a round
/// timer in a fight and a minute outside one. A condition with a clock keeps the one it has.
let private impose (world: World) (spell: Spells.SpellData) (bearer: Character) (conditions: Condition list) =
    let span =
        match spell.Duration with
        | Spells.For span -> span
        | Spells.Instantaneous
        | Spells.UntilDispelled -> Spells.Rounds 1

    let minute = GameTime(World.startMinute world + Spellcasting.minutesOf span)

    let events, holds =
        [ for condition in conditions do
              let hold =
                  { Bearer = bearer.Id
                    Effect = condition }

              let there = bearer.Conditions.ContainsKey condition
              let clocked = Spellcasting.hasOwnClock world hold
              let held = Spellcasting.heldBySpell world hold

              if spell.Concentration then
                  [ if not there then
                        ConditionAdded(bearer.Id, condition, None) ],
                  [ if not there || clocked || held then
                        hold ]
              else
                  [ match world.Combat with
                    | _ when there && (clocked || not held) -> ()
                    | Some combat ->
                        if not there then
                            ConditionAdded(bearer.Id, condition, None)

                        RoundTimerSet
                            { Who = bearer.Id
                              Condition = condition
                              EndsAfterRound = combat.Round + Spellcasting.roundsOf span }
                    | None when there -> ConditionTimed(bearer.Id, condition, minute)
                    | None -> ConditionAdded(bearer.Id, condition, Some minute) ],
                  [] ]
        |> List.unzip

    List.concat events, List.concat holds

/// Why the attack about to be rolled has two dice, for the reader of the page's dice.
let swayed world (attacker: Character) target line extra =
    Checks.whyTwoDice world attacker target line extra
    |> Option.map (fun why -> TwoDice(attacker.Id, why))
    |> Option.toList

/// An NPC hit by a harmful spell turns Hostile, as one attacked does (Mechanics.strike); a dead one does not. Pass the
/// target as the hit left it. The party's prisoner turns on nobody (docs/design/bound.md).
let provoked (world: World) (target: Character) =
    [ if
          target.Kind = NonPlayer
          && target.Life <> Dead
          && target.Attitude <> Hostile
          && not (World.isBound world target)
      then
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

/// What one cast works with, once its guards have passed: the dice, the caster, the spell and who it is aimed at.
type private Casting =
    {
        Rng: Rng
        Caster: Character
        Spell: Spells.SpellData
        Entry: Spells.ClassCasting
        Steps: int
        Rays: int
        Aimed: CharacterId list
        /// Who is dodging now: a spell attack at them has Disadvantage, their Dexterity saves Advantage (#360).
        Dodging: Set<CharacterId>
        /// The blow that carries the spell was a Critical Hit (#405).
        Critical: bool
        Reason: string
    }

let private current (state: Resolving) id = state.World.Characters[id]

let private damageTarget (cast: Casting) (state: Resolving) (target: Character) amount damageType =
    if amount > 0 && target.Life <> Dead then
        damageRolled cast.Rng state.World cast.Critical target amount damageType cast.Reason
    else
        []

/// A spell attack roll for each ray, with its damage, conditions and the caster's draining heal.
let private resolveSpellAttack (cast: Casting) (attack: Spells.AttackSpell) (start: Resolving) =
    let line =
        { Name = cast.Spell.Name
          ToHit = Sheet.spellAttackBonus cast.Caster |> Option.defaultValue 0
          Damage =
            scaled cast.Spell.Scaling cast.Steps attack.Damage.Dice
            |> Dice.plus (if attack.Damage.AddModifier then Sheet.modifier cast.Caster cast.Entry.Ability else 0)
          DamageType = attack.Damage.Type
          Ranged = not attack.Melee }

    // The caster's Unbalanced or Hidden counts for the first ray only (#398). Only the rays' own world forgets it here: the
    // round tells its end with the first roll (`Edges.spent`).
    let unedged (state: Resolving) =
        { state with
            World =
                Evolve.fold
                    state.World
                    [ EdgeEnded(cast.Caster.Id, EdgeKind.Unbalanced); EdgeEnded(cast.Caster.Id, EdgeKind.Hidden) ] }

    List.init cast.Rays (fun ray -> cast.Aimed[ray % cast.Aimed.Length])
    |> List.fold
        (fun state targetId ->
            let target = current state targetId

            if target.Life = Dead then
                state
            else
                // Innate Sorcery: "Advantage on the attack rolls of Sorcerer spells you cast" (#27).
                let sources =
                    [ if Active.has InnateSorcery cast.Caster then
                          Advantage, "Innate Sorcery"
                      if
                          cast.Dodging.Contains targetId && Checks.seesAttacker target (current state cast.Caster.Id)
                      then
                          Disadvantage, $"{target.Name} dodges" ]

                let two = swayed state.World (current state cast.Caster.Id) target line sources

                let roll, damageType, rolled =
                    Checks.attackRolled cast.Rng state.World (current state cast.Caster.Id) target line sources

                match roll with
                | Attacked(attacker, struck, name, d20, armorClass, true, critical, amount) ->
                    let caster = current state cast.Caster.Id

                    let damaged, marks =
                        match Spellcasting.marked cast.Rng state.World caster target critical with
                        | [], _, _ -> damageTarget cast state target amount damageType, []
                        | more, moved, marks ->
                            moved
                            @ woundsRolled
                                cast.Rng
                                state.World
                                cast.Critical
                                target
                                ((amount, damageType) :: more)
                                cast.Reason,
                            marks

                    let afterHit = Evolve.fold state.World damaged

                    // A target the hit killed takes no conditions and is not angered.
                    let bearer = afterHit.Characters[targetId]

                    let conditions, holds =
                        if bearer.Life = Dead then [], [] else impose afterHit cast.Spell bearer attack.OnHit

                    // Half the damage dealt: what Resistance or Immunity took gives nothing back.
                    let dealt = Harm.dealtTo targetId damaged
                    let told = Attacked(attacker, struck, name, d20, armorClass, true, critical, dealt)
                    let drained = if attack.Drain then heal afterHit.Characters[cast.Caster.Id] (dealt / 2) else []

                    let diced = diceKept (OfAttack(attacker, struck)) (Option.toList rolled @ marks) damaged

                    push
                        state
                        [ told ]
                        (two @ damaged @ conditions @ drained @ provoked state.World bearer @ diced)
                        holds
                    |> unedged
                | _ -> push state [ roll ] (two @ provoked state.World target) [] |> unedged)
        start

/// A saving throw for each target, against one shared damage roll.
let private resolveForcedSave (cast: Casting) (save: Spells.SaveSpell) (start: Resolving) =
    let dc = Sheet.spellSaveDc cast.Caster |> Option.defaultValue 10

    // SRD: a spell that damages several targets at once rolls its damage once for all of them.
    let rolled =
        save.Damage
        |> Option.map (fun damage ->
            let dice = scaled cast.Spell.Scaling cast.Steps damage.Dice
            let faces, total = Rng.roll cast.Rng dice
            total, damage.Type, Dice.kept dice faces)

    cast.Aimed
    |> List.fold
        (fun state targetId ->
            let target = current state targetId

            if target.Life = Dead then
                state
            else
                let asked = if save.Ability = Dexterity && cast.Dodging.Contains targetId then Advantage else Normal

                let roll = Checks.checkDc cast.Rng state.World target (SavingThrow save.Ability) dc asked

                let saved =
                    match roll with
                    | Checked(_, _, _, _, success) -> success
                    | _ -> false

                let damaged =
                    match rolled with
                    | Some(amount, damageType, _) when not saved -> damageTarget cast state target amount damageType
                    | Some(amount, damageType, _) when save.Half ->
                        damageTarget cast state target (amount / 2) damageType
                    | _ -> []

                let afterDamage = Evolve.fold state.World damaged
                let bearer = afterDamage.Characters[targetId]

                let conditions, holds =
                    if saved || bearer.Life = Dead then [], [] else impose afterDamage cast.Spell bearer save.OnFail

                // Charm alone does not anger (Charm Person); harm does.
                let angered =
                    if save.Damage.IsSome || save.OnFail <> [ Charmed ] then provoked state.World bearer else []

                // The one roll is told once, at the first it hurts.
                let told =
                    match rolled with
                    | Some(_, _, dice) when not (state.Events |> List.exists _.IsDamageRolled) ->
                        diceKept (OfArea(cast.Caster.Id, cast.Spell.Name)) [ dice ] damaged
                    | _ -> []

                push state [ roll ] (damaged @ conditions @ angered @ told) holds)
        start

/// Each dart rolls its own damage, and lands with the others on its target.
let private resolveAutoHit (cast: Casting) (damage: Spells.SpellDamage) (start: Resolving) =
    let dice = scaled cast.Spell.Scaling cast.Steps damage.Dice

    let darts =
        List.init cast.Rays (fun dart -> cast.Aimed[dart % cast.Aimed.Length], Rng.roll cast.Rng dice)
        |> List.groupBy fst
        |> List.map (fun (id, hits) ->
            let kept =
                { Dice.kept dice (hits |> List.collect (snd >> fst)) with
                    Modifier = dice.Bonus * hits.Length }

            id, hits |> List.sumBy (snd >> snd), kept)

    darts
    |> List.fold
        (fun state (targetId, amount, kept) ->
            let target = current state targetId
            let damaged = damageTarget cast state target amount damage.Type
            let bearer = (Evolve.fold state.World damaged).Characters[targetId]
            let told = diceKept (OfDarts(cast.Caster.Id, targetId)) [ kept ] damaged
            push state [] (damaged @ provoked state.World bearer @ told) [])
        start

/// A spell that lands with a weapon's hit (#405): its dice, doubled on a Critical Hit, then the save of one it would
/// hold. "A Large or larger creature has Advantage on this save" (Ensnaring Strike).
let private resolveOnHit (cast: Casting) (hit: Spells.HitSpell) (start: Resolving) =
    let struck (state: Resolving) = current state cast.Aimed.Head

    let wounded =
        match hit.Extra with
        | None -> start
        | Some extra ->
            let dice = scaled cast.Spell.Scaling cast.Steps extra.Dice
            let bane = if Srd.isUndead (struck start).StatBlock then hit.Bane else 0
            let count = (dice.Count + bane) * (if cast.Critical then 2 else 1)
            let thrown = { dice with Count = count }
            let faces, amount = Rng.roll cast.Rng thrown
            let damaged = damageTarget cast start (struck start) amount extra.Type
            let source = OfSpellOnHit(cast.Caster.Id, cast.Aimed.Head)
            push start [] (damaged @ diceKept source [ Dice.keptFrom cast.Spell.Name thrown faces ] damaged) []

    match hit.Hold with
    | Some(ability, conditions) when (struck wounded).Life <> Dead ->
        let target = struck wounded
        let dc = Sheet.spellSaveDc cast.Caster |> Option.defaultValue 10
        let asked = if Srd.isLarge target.StatBlock then Advantage else Normal
        let roll = Checks.checkDc cast.Rng wounded.World target (SavingThrow ability) dc asked

        let events, holds =
            match roll with
            | Checked(_, _, _, _, true) -> [], []
            | _ -> impose wounded.World cast.Spell target conditions

        push wounded [ roll ] events holds
    | _ -> wounded

/// Healing dice for each target.
let private resolveHealing (cast: Casting) (dice: Dice) (addModifier: bool) (start: Resolving) =
    let bonus = if addModifier then Sheet.modifier cast.Caster cast.Entry.Ability else 0

    cast.Aimed
    |> List.fold
        (fun state targetId ->
            let rolled = scaled cast.Spell.Scaling cast.Steps dice |> Dice.plus bonus
            push state [] (healRolled (current state targetId) rolled (Rng.roll cast.Rng rolled)) [])
        start

/// Temporary Hit Points for one who is up, when they are more than those there. They wake nobody.
let braced (character: Character) (amount: int) =
    if character.Life = Alive && amount > character.Hp.Temp then
        [ TemporaryHpGained(character.Id, amount, { character.Hp with Temp = amount }) ]
    else
        []

/// How long a boon holds (`Spellcasting.readied`). A spell against somebody holds its own minute.
let private boonMinutes (world: World) (spell: Spells.SpellData) (span: Spells.Span) =
    let minutes = Spellcasting.minutesOf span
    if Spells.isBoon spell then Spellcasting.readied world minutes else minutes

/// What a spell that only changes numbers does (#610, docs/rules-cuts.md): it stays at work on whoever it is cast on, for
/// `Checks`, `Spellcasting.marked` and the round to read, or it does its one thing now. With nobody named, a boon is
/// for the caster first and then for the party.
let private laid (cast: Casting) (state: Resolving) =
    let spell = cast.Spell

    let minutes =
        match Spells.durationAt spell (spell.Level + cast.Steps) with
        | Spells.For span -> boonMinutes state.World spell span
        | _ -> 1

    let under (character: Character) =
        FeatureStarted(character.Id, ClassFeatures.lasting state.World (Spelled(spell.Key, cast.Caster.Id)) minutes)

    let here = List.map (current state) >> List.filter (fun character -> character.Life <> Dead)

    let party =
        cast.Caster.Id :: (state.World.Party |> List.filter ((<>) cast.Caster.Id))
        |> List.filter (fun id -> state.World.Characters[id].Location = cast.Caster.Location)
        |> here

    // With nobody named, those in need come first.
    let friendsFirst (inNeed: Character -> bool) count =
        (if cast.Aimed.IsEmpty then
             party |> List.sortBy (fun character -> if inNeed character then 0 else 1)
         else
             here cast.Aimed)
        |> List.truncate count

    let friends = friendsFirst (fun _ -> false)

    let illness (character: Character) =
        [ Blinded; Paralyzed; Poisoned; Deafened ] |> List.tryFind character.Conditions.ContainsKey

    match spell.Key with
    | "pass-without-trace" -> party |> List.map under
    | "bless" -> friends (3 + cast.Steps) |> List.map under
    | "guidance"
    | "mage-armor"
    | "shield-of-faith"
    | "barkskin"
    | "sanctuary"
    | "haste" -> friends 1 |> List.map under
    // "The spell ends early if you cast it again."
    | "magic-weapon" ->
        let effect = Spelled(spell.Key, cast.Caster.Id)

        [ for one in state.World.Characters.Values do
              if Active.has effect one then
                  FeatureEnded(one.Id, effect, "it was cast again") ]
        @ (friends 1 |> List.map under)
    | "invisibility" -> friends (1 + cast.Steps) |> List.map (fun friend -> ConditionAdded(friend.Id, Invisible, None))
    | "hex"
    | "hunters-mark" -> here cast.Aimed |> List.truncate 1 |> List.map under
    // The SRD raises the hit point maximum by as much for 8 hours: here they are temporary.
    | "aid" ->
        let amount = 5 * (cast.Steps + 1)
        let isDown (friend: Character) = friend.Life = Down

        friendsFirst isDown 3
        |> List.collect (fun friend -> if isDown friend then heal friend amount else braced friend amount)
    | "heroism" ->
        friends (1 + cast.Steps)
        |> List.collect (fun friend -> under friend :: braced friend (Sheet.modifier cast.Caster cast.Entry.Ability))
    | "lesser-restoration" ->
        friendsFirst (illness >> Option.isSome) 1
        |> List.collect (fun friend ->
            illness friend
            |> Option.map (fun condition -> ConditionRemoved(friend.Id, condition))
            |> Option.toList)
    | "faerie-fire" ->
        state.Rolls
        |> List.choose (function
            | Checked(who, _, _, _, false) -> Some(under (current state who))
            | _ -> None)
    | _ -> []

/// Cast a spell (SRD 5.2.1 Spellcasting). Refused unless the caster can act, knows the spell (cantrips included) and
/// is not in armour they lack training with, a slot of the spell's level or higher is left (a Warlock's pact slot),
/// and the targets suit the spell (present, not dead, no more than it allows). Then the slot is spent, a new
/// Concentration spell ends the old one, and code rolls the effect: spell attacks with the spell attack bonus
/// (`Checks.attackWithLine`), saves against the spell save DC (one damage roll for every target), healing, Magic
/// Missile's darts. A `Narrated` spell rolls nothing. Targets who take damage roll for their own Concentration.
/// `free`: a class feature's pool that pays for the cast instead of a slot, for a spell the feature always has
/// prepared (Favored Enemy's Hunter's Mark, Paladin's Smite's Divine Smite; #27), cast at its own level.
/// `atThing`: a harmful spell aimed at a thing or a place, with no creature for a target (#119: "Fenn casts burning
/// hands at the crate"): every other check holds and the slot is spent; nothing is rolled, the story tells the rest.
/// `dodging`: who dodges on a round page.
/// A spell that lands with a weapon's hit (`Spells.OnHit`) is cast here once the blow has hit (`Mechanics.landSpell`);
/// `critical`: that hit was a Critical Hit. Flame Blade, while its caster holds it, strikes again with no slot.
let castLanding
    (critical: bool)
    (dodging: Set<CharacterId>)
    (atThing: bool)
    (free: string option)
    (rng: Rng)
    (world: World)
    (request: Cast)
    : Checked<CastOutcome> =
    validation {
        let! caster = findCharacter world request.Caster

        and! spell =
            Spells.tryFind request.Spell
            |> Result.requireSome [ $"'{request.Spell}' is not an SRD spell of levels 0 to 3" ]

        let! entry = Sheet.casting caster |> Result.requireSome [ $"{caster.Name} casts no spells" ]

        do!
            require
                [ Sheet.canAct caster, $"{caster.Name} cannot act right now"
                  free.IsSome || caster.Spells |> Option.exists _.Contains(spell.Key),
                  $"{caster.Name} does not know {spell.Name}"
                  // SRD 5.2.1 Armor Training: without training, "you can't cast spells" (#85).
                  not (Sheet.wearsUntrainedArmor world caster),
                  $"{caster.Name} cannot cast spells in armour they are not trained with"
                  // SRD 5.2.1 Rage: "you can't cast spells" (#27).
                  not (Sheet.raging caster), $"{caster.Name} cannot cast spells while raging"
                  // A casting time of a minute or more is a Magic action on every one of its rounds (#360).
                  world.Combat.IsNone || not spell.CastingTime.IsLonger,
                  $"{spell.Name} takes too long to cast in a fight"
                  // Nothing in code or in the story's ops brings back the dead, so it would cost the slot for
                  // nothing (#360).
                  spell.Key <> "revivify", "the dead cannot be called back" ]

        // "it lasts for the duration ... As a Magic action, you can make a melee spell attack" (Flame Blade).
        let isHeld =
            spell.Key = "flame-blade"
            && caster.Concentration |> Option.exists (fun held -> held.Spell = spell.Key)

        // SRD 5.2.1 Ritual: "10 minutes longer to cast than normal ... doesn't expend a spell slot". There is no time in a fight.
        let isRitual = Spells.rituals.Contains spell.Key && world.Combat.IsNone && request.SlotLevel.IsNone

        let! slotLevel, pool =
            match free with
            | _ when isHeld || isRitual -> Ok(spell.Level, None)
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

        // Spare the Dying: "Choose a creature within range that has 0 Hit Points and isn't dead. The creature becomes Stable"
        // (#600). With nobody named, the one who is dying here.
        let! spared =
            if spell.Key <> "spare-the-dying" then
                Ok None
            else
                let near =
                    if targets.IsEmpty then
                        dyingNear world caster
                    else
                        targets |> List.choose snd |> List.filter DeathSaves.rolling

                match near with
                | one :: _ -> Ok(Some one.Id)
                | [] -> Error [ "nobody it could save is dying" ]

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
              if spell.Concentration && not isHeld then
                  yield! Spellcasting.endConcentration world caster $"cast {spell.Name}" ]

        // Any spell shows the unseen and ends Sanctuary on the caster: one that may attack does so once it is cast.
        let isNarrated = spell.Effect = Spells.Narrated

        let opening =
            if isNarrated then
                opening @ Spellcasting.unwarded (Evolve.fold world opening) caster.Id
            else
                opening

        let opening = if isRitual then opening @ Clock.advanceTime (Evolve.fold world opening) 10 else opening

        let start =
            { World = Evolve.fold world opening
              Rolls = []
              Events = opening
              Holds = [] }

        let reason = $"{caster.Name}'s {spell.Name}"
        // In the self-only case the caster is the target.
        let aimed =
            if request.Targets.IsEmpty && spell.Targets = Spells.SelfOnly then
                [ caster.Id ]
            else
                request.Targets

        let cast =
            { Rng = rng
              Caster = caster
              Spell = spell
              Entry = entry
              Steps = steps
              Rays = rays
              Aimed = aimed
              Dodging = dodging
              Critical = critical
              Reason = reason }

        let resolvedState =
            match spell.Effect with
            | _ when atThing && request.Targets.IsEmpty -> push start [ Unrolled caster.Id ] [] []
            | Spells.Narrated ->
                let stable = spared |> Option.map (fun id -> DeathSaveRolled(id, DeathSaves.stable))
                let boons = laid cast start

                let holds =
                    boons
                    |> List.choose (function
                        | ConditionAdded(who, condition, _) -> Some { Bearer = who; Effect = condition }
                        | _ -> None)

                push start [ Unrolled caster.Id ] (Option.toList stable @ boons) holds
            | Spells.SpellAttack attack -> resolveSpellAttack cast attack start
            | Spells.ForcedSave save ->
                let saves = resolveForcedSave cast save start
                push saves [] (laid cast saves) []
            | Spells.OnHit hit -> resolveOnHit cast hit start
            | Spells.AutoHit(damage, _) -> resolveAutoHit cast damage start
            | Spells.Healing(dice, addModifier) -> resolveHealing cast dice addModifier start

        // The new Concentration first: what it holds stays when another caster's ends (#344). Then anyone the spell
        // left unable to act loses their own (the caster too, caught in their own spell), and a Rage (#27).
        // "On a successful save, the vines shrivel away, and the spell ends" (Ensnaring Strike).
        let isOver =
            match spell.Effect, List.tryLast resolvedState.Rolls with
            | Spells.OnHit { Hold = Some _ }, Some(Checked(_, _, _, _, true)) -> true
            | _ -> false

        // Nothing in code lets a foe break free, so Ensnaring Strike's hold ends in a fight after the target's next turn
        // (docs/rules-cuts.md): this round if that turn is still to come, else the next.
        let lastRound duration =
            match world.Combat, spell.Effect, aimed with
            | Some combat, Spells.OnHit { Hold = Some _ }, target :: _ ->
                let turnOf id = combat.Order |> List.tryFindIndex (fun other -> other.Id = id)
                Some(if turnOf target > turnOf caster.Id then combat.Round else combat.Round + 1)
            | _ -> Spellcasting.untilRound world duration

        let started =
            [ if spell.Concentration && not isHeld && not isOver then
                  let duration =
                      match Spells.durationAt spell slotLevel with
                      | Spells.For span when world.Combat.IsNone ->
                          Spells.For(Spells.Minutes(boonMinutes world spell span))
                      | duration -> duration

                  ConcentrationStarted(
                      caster.Id,
                      { Spell = spell.Key
                        // From the end of a ritual's ten minutes.
                        Until = Spellcasting.until start.World duration
                        EndsAfterRound = lastRound duration
                        Holds = resolvedState.Holds }
                  ) ]

        let after = Evolve.fold resolvedState.World started

        let concentration = started @ Spellcasting.lapses after @ ClassFeatures.lapses after

        let shown = if isNarrated then [] else Spellcasting.unwarded (Evolve.fold after concentration) caster.Id

        return
            { CastOutcome.Rolls = resolvedState.Rolls
              Events = resolvedState.Events @ concentration @ shown }
    }

/// `castLanding` with no weapon's blow before it.
let castPaid dodging atThing free rng world request = castLanding false dodging atThing free rng world request

/// Cast a spell, paying with a slot (see `castLanding`).
let cast (rng: Rng) (world: World) (request: Cast) : Checked<CastOutcome> =
    castPaid Set.empty false None rng world request
