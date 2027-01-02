/// The mechanics step of a turn: code rolls for each planned action. Attack damage and rests become events
/// here (their single path); everything else the roll implies is left to the Resolver, which sees the results.
module RPGGen.Core.Mechanics

open FsToolkit.ErrorHandling

type Outcome =
    {
        World: World // after this step's events
        Rolls: RollResult list
        Events: Event list
        Attacked: Set<CharacterId>
        Rested: bool
        /// Each action with the rolls it made, in order (#244: a refusal belongs to the act that drew it). Empty on a
        /// round page, which code plays elsewhere.
        Played: (PlannedAction * RollResult list) list
    }

let private refuse (outcome: Outcome) actor reason =
    { outcome with
        Rolls = outcome.Rolls @ [ Refused(actor, reason) ] }

let private commit (outcome: Outcome) roll events =
    { outcome with
        World = Evolve.fold outcome.World events
        Rolls = outcome.Rolls @ [ roll ]
        Events = outcome.Events @ events }

/// Does the text name this character (Cues.namesSomeone: the id, or a whole name word of 3+ letters)?
let names (character: Character) (text: string) = Cues.namesSomeone character.Name (Id.character character.Id) text

/// How a hit that carried Sneak Attack is named in its damage's reason (the Resolver and Narrator read it).
let private sneakMark = ", a Sneak Attack"

/// Whether these events hold a Sneak Attack of theirs: "once per turn".
let hasSneaked (actor: Character) (events: Event list) =
    events
    |> List.exists (function
        | Damaged(_, _, _, reason, _) -> reason.StartsWith $"{actor.Name}'s " && reason.Contains sneakMark
        | _ -> false)

/// What a weapon too heavy for them does to a blow.
let tooHeavy (world: World) (actor: Character) (weapon: ItemId option) =
    if Sheet.heavyHampers world actor weapon then
        Some(Disadvantage, "the weapon is too heavy to handle well")
    else
        None

/// The roll with `line`, the damage on a hit with the attacker's trait that knocks the target down (#346), and an NPC
/// target turned Hostile. `extraOn`: more damage for a roll that hit (Sneak Attack).
let private land rng (world: World) (actor: Character) (target: Character) (line: AttackProfile) sources extraOn =
    let roll, damageType, rolled = Checks.attackRolled rng world actor target line sources

    let after =
        CastSpell.swayed world actor target line sources
        @ CastSpell.provoked world target
        @ Spellcasting.unwarded world actor.Id

    match roll with
    | Attacked(attacker, struck, name, d20, armorClass, true, critical, amount) ->
        let extra, sneakDice = extraOn roll
        let reason = $"{actor.Name}'s {name}" + (if extra > 0 then sneakMark else "")

        // "plus 7 (2d6) Poison damage" (#367), its dice doubled on a Critical Hit as the line's own are.
        let added =
            Srd.addedDamage name actor.StatBlock
            |> List.map (fun (dice, damageType) ->
                let thrown = if critical then { dice with Count = dice.Count * 2 } else dice
                let faces, total = Rng.roll rng thrown
                (total, damageType), Dice.keptFrom (string damageType) thrown faces)

        let more, moved, marks = Spellcasting.marked rng world actor target critical

        let wounds, reacted =
            UseFeature.reaction rng world actor target ((amount + extra, damageType) :: List.map fst added @ more)

        let hurt = moved @ reacted @ Harm.woundsRolled rng world critical target wounds reason

        let struckDown = (Evolve.fold world hurt).Characters[target.Id]

        let knocked =
            if
                actor.StatBlock |> Srd.hasTrait (Srd.KnocksProne name)
                && struckDown.Life = Alive
                && not (struckDown.Conditions.ContainsKey Prone)
            then
                [ ConditionAdded(target.Id, Prone, None) ]
            else
                []

        // The roll tells the harm done, not the dice: they differ for a target that resists it (#582).
        let thrown = Option.toList rolled @ Option.toList sneakDice @ List.map snd added @ marks

        Attacked(attacker, struck, name, d20, armorClass, true, critical, Harm.dealtTo target.Id hurt),
        hurt @ knocked @ after @ Harm.diceKept (OfAttack(attacker, struck)) thrown hurt
    | _ -> roll, after

/// A foe's attack with a line of its stat block (`Sheet.turnAttacks`).
let strikeLine rng world actor target line sources = land rng world actor target line sources (fun _ -> 0, None)

/// An attack whose target has passed its guards: the weapon (if any) must be held and not destroyed; then the attack
/// (`land`). Shared by the party's turn and a round page's turns, with `sources` for advantage from outside both sheets (a Dodge, a zone). Error is the refusal reason.
/// `sneak`: whether this attack may carry Sneak Attack (#27, SRD 5.2.1: once per turn). On a hit that qualifies
/// (`UseFeature.sneakAttack`) the Rogue's extra d6s, doubled on a Critical Hit, are rolled and added to the hit: one
/// damage of the weapon's type, and the roll shows the total.
/// `ability`: the ability of the attack and damage rolls in place of the weapon's (True Strike, #405).
let private strikeBy
    (ability: Ability option)
    (sneak: bool)
    (rng: Rng)
    (world: World)
    (actor: Character)
    (target: Character)
    (blow: Throws.Blow)
    (sources: (Advantage * string) list)
    =
    // A weapon, or any other held object as an improvised weapon (SRD); none means unarmed.
    let weaponHeld =
        result {
            match blow.Weapon with
            | None -> return ()
            | Some weaponId ->
                let! held = world.Items.TryFind weaponId |> Result.requireSome "no such weapon"
                // Destroyed things stay held as remains (ItemDestroyed only tags them, #84).
                do! held.Tags.Contains "destroyed" |> Result.requireFalse $"{held.Name} is destroyed"
                do! held.Holder = HeldBy actor.Id |> Result.requireTrue $"{actor.Name} is not holding {held.Name}"
        }

    weaponHeld
    |> Result.map (fun () ->
        let sources = sources @ (tooHeavy world actor blow.Weapon |> Option.toList)

        let wielder =
            match ability |> Option.map (Sheet.score actor.Abilities) with
            | Some score ->
                { actor with
                    Abilities =
                        { actor.Abilities with
                            Str = score
                            Dex = score } }
            | None -> actor

        let line = Throws.lineOf world wielder blow

        // Magic Weapon: "+1 bonus to attack rolls and damage rolls".
        let line =
            if blow.Weapon.IsSome && Active.isUnder "magic-weapon" actor then
                { line with
                    ToHit = line.ToHit + 1
                    Damage = Dice.plus 1 line.Damage }
            else
                line

        land rng world actor target line sources (fun roll ->
            if sneak then UseFeature.sneakAttackRolled rng world actor blow.Weapon roll else 0, None))

/// `strikeBy` with the weapon's own ability.
let private strikeWith sneak rng world actor target blow sources =
    strikeBy None sneak rng world actor target blow sources

/// `strikeWith` for a turn's one attack: Sneak Attack applies if it qualifies (a round's turn has one attack roll with
/// a weapon; Flurry of Blows' Unarmed Strikes never qualify).
let strike (rng: Rng) (world: World) (actor: Character) (target: Character) (weapon: ItemId option) sources =
    strikeWith true rng world actor target (Throws.inHand weapon) sources

/// A check, with a held Bardic Inspiration die (#27): the holder's failed check or saving throw rolls the die and adds
/// it (`UseFeature.inspire`; code spends it on the first failure, docs/rules-cuts.md). The roll as it stands after the
/// die, and the die's end. No die held, or a success: the plain roll, no event, and no extra dice drawn. Then a
/// Fighter's Tactical Mind (#190, `UseFeature.tacticalMind`): an ability check that still fails adds 1d10, and spends a
/// Second Wind use only if it then succeeds. Shared by the party's turn and a round page's turns.
let rollCheck (rng: Rng) (world: World) (actor: Character) (kind: CheckKind) (difficulty: Difficulty) advantage =
    let roll = Checks.check rng world actor kind difficulty advantage

    let inspired, spent =
        match UseFeature.inspire rng world roll with
        | Some(raised, events) -> raised, events
        | None -> roll, []

    match UseFeature.tacticalMind rng world inspired with
    | Some(raised, events) -> raised, spent @ events
    | None -> inspired, spent

/// A contest, with a held Bardic Inspiration die (#360, `UseFeature.inspireContest`), then a Fighter's Tactical Mind
/// (#200, `UseFeature.tacticalMindContest`): the actor's contest still lost adds 1d10 and spends a Second Wind use if that wins it. The contest as it stands, and the events. Shared by the party's turn
/// and a round page's turns.
let rollContest
    (rng: Rng)
    (world: World)
    (actor: Character)
    (kind: CheckKind)
    (opponent: Character)
    (opposing: CheckKind)
    asked
    =
    let roll = Checks.contestWith rng world actor kind opponent opposing asked

    let inspired, spent = UseFeature.inspireContest rng world kind roll |> Option.defaultValue (roll, [])

    match UseFeature.tacticalMindContest rng world kind inspired with
    | Some(raised, events) -> raised, spent @ events
    | None -> inspired, spent

/// What a feature use did: its rolls (an `Unrolled` for a use that rolls no d20), its events, and whom it harmed (they
/// count as attacked on the page).
type FeaturePlay =
    { Rolls: RollResult list
      Events: Event list
      Harmed: CharacterId list }

/// A refused feature use says the feature is not used (#119 found a refusal that gives only the reason told as done).
let featureRefusal (entry: Features.Usable) (reason: string) = $"no {entry.Name} is used: {reason}"

/// Whether the actor has this feature and a use of it left, in plain words when not.
let featureReady (actor: Character) (entry: Features.Usable) =
    let left =
        Features.poolName entry.Feature
        |> Option.bind actor.Resources.TryFind
        |> Option.map _.Current
        |> Option.defaultValue 0

    if not (Features.canUse actor.Class actor.Level entry) then
        Error $"{actor.Name} has no {entry.Name}"
    elif left <= 0 && (Features.poolName entry.Feature).IsSome then
        Error $"{actor.Name} has none left"
    else
        Ok()

/// The guards of an attack, for a feature that harms: here, not dead, never a companion (`ally`), and someone not
/// hostile must be named, since the id enum forces some target even when the words name nobody here.
let private harmGuard (actor: Character) (intent: string) (ally: Character -> bool) (target: Character) =
    if target.Location <> actor.Location then
        Error(if names target intent then $"{target.Name} is not here" else Cues.nobodyMeant intent)
    elif target.Life = Dead then
        Error(if names target intent then $"{target.Name} is already dead" else Cues.nobodyMeant intent)
    elif ally target then
        Error $"{actor.Name} will not attack {target.Name}, a companion"
    elif target.Attitude <> Hostile && not (names target intent) then
        Error(Cues.nobodyMeant intent)
    else
        Ok()

let private mending =
    Cues.wholeWords [ "(?:heal|mend|cur|tend|restor|sooth|eas|clos|sav|help|treat|stop)(?:e?s|e|ing)?" ]

/// The words say that this hero burns this one with holy light: "Cass burns the guard", "Divine Spark to sear Nan". Not "the
/// fever burns Nan" and not "on the hurt guard": in doubt it heals.
let isSearing (actor: Character) (target: Character) (intent: string) =
    let nameOf (person: Character) =
        System.Text.RegularExpressions.Regex.Escape person.Name :: List.ofSeq (Cues.namingWords person.Name)
        |> String.concat "|"

    let verbs = "burn|sear|scorch|smite|blast|strike|harm|hurt|attack"

    (Cues.wholeWords
        [ $@"(?:(?:{nameOf actor})\s+(?:{verbs})e?s|(?:spark|light|power)\s+to\s+(?:{verbs}))\s+(?:(?:the|an?|this|that)\s+)?(?:{nameOf target})(?!['’])" ])
        .IsMatch
        intent
    && not (mending.IsMatch intent)

/// A class feature used (#27, docs/design/class-features.md), shared by the party's turn and a round page's turns
/// (Flurry of Blows in a fight goes through the round's zone rules instead: `Combat`). Code picks what the SRD leaves
/// to the player: Lay on Hands heals what the target is missing as far as the pool goes, or ends Poisoned when the
/// intent says poison and the target is Poisoned; Divine Spark harms a Hostile creature, or one whom the words say that the hero burns, and heals anyone else. Then
/// `UseFeature.useFeature` checks the feature, the uses and the target, spends the use and rolls. Error is the refusal
/// reason; a refused use draws no dice and changes nothing.
/// The words decide whether Lay on Hands ends Poisoned or heals (poison or venom), and whether a Divine Spark burns somebody
/// who is not hostile (`isSearing`).
let useFeature
    (rng: Rng)
    (world: World)
    (actor: Character)
    (intent: string)
    (ally: Character -> bool)
    (feature: FeatureId)
    (target: CharacterId option)
    : Result<FeaturePlay, string> =
    let key = Id.feature feature

    match Features.tryUsable key with
    | None -> Error $"there is no feature '{key}'"
    | Some entry ->
        let found = target |> Option.bind world.Characters.TryFind

        let run (use': UseFeature.FeatureUse) (harmed: CharacterId list) =
            UseFeature.useFeature rng world { User = actor.Id; Use = use' }
            |> Result.mapError (String.concat "; ")
            |> Result.map (fun outcome ->
                { Rolls = (if outcome.Rolls.IsEmpty then [ Unrolled actor.Id ] else outcome.Rolls)
                  Events =
                    outcome.Events
                    @ (if outcome.Events |> List.exists _.IsDamaged then Spellcasting.unwarded world actor.Id else [])
                  Harmed = harmed })

        let left =
            Features.poolName entry.Feature
            |> Option.bind actor.Resources.TryFind
            |> Option.map _.Current
            |> Option.defaultValue 0

        let played =
            result {
                do! featureReady actor entry

                match key, target, found with
                | "rage", _, _ -> return! run UseFeature.FeatureUse.Rage []
                | "second-wind", _, _ -> return! run UseFeature.FeatureUse.SecondWind []
                | "bardic-inspiration", Some id, _ -> return! run (UseFeature.FeatureUse.BardicInspiration id) []
                | "bardic-inspiration", None, _ -> return! Error "nobody is named to inspire"
                | "lay-on-hands", _, _ ->
                    let who = target |> Option.defaultValue actor.Id

                    let poisoned =
                        world.Characters.TryFind who
                        |> Option.exists (fun touched -> touched.Conditions.ContainsKey Poisoned)

                    if poisoned && Cues.poison.IsMatch intent then
                        return! run (UseFeature.FeatureUse.LayOnHandsCure who) []
                    else
                        return! run (UseFeature.FeatureUse.LayOnHands(who, left)) []
                | "divine-spark", Some id, _ ->
                    let harm =
                        found
                        |> Option.exists (fun aimed ->
                            aimed.Kind = NonPlayer
                            && not (ally aimed)
                            && (aimed.Attitude = Hostile || isSearing actor aimed intent))

                    return! run (UseFeature.FeatureUse.DivineSpark(id, harm)) (if harm then [ id ] else [])
                | "divine-spark", None, _ -> return! Error "nobody is named for the spark"
                | "turn-undead", _, _ ->
                    let isFar id =
                        world.Combat
                        |> Option.exists (fun combat ->
                            combat.Order |> List.exists (fun other -> other.Id = id && other.Zone = Some Far))

                    let undead =
                        World.present world
                        |> List.filter (fun creature ->
                            Srd.isUndead creature.StatBlock
                            && creature.Life = Alive
                            && creature.Attitude = Hostile
                            && not (isFar creature.Id))
                        |> List.map _.Id

                    return! run (UseFeature.FeatureUse.TurnUndead undead) undead
                | "divine-sense", _, _ -> return! run UseFeature.FeatureUse.DivineSense []
                | ("patient-defense" | "step-of-the-wind" | "action-surge"), _, _ when world.Combat.IsNone ->
                    return! Error "there is no fight"
                | "patient-defense", _, _ -> return! run UseFeature.FeatureUse.PatientDefense []
                | "innate-sorcery", _, _ -> return! run UseFeature.FeatureUse.InnateSorcery []
                | "magical-cunning", _, _ -> return! run UseFeature.FeatureUse.MagicalCunning []
                | "step-of-the-wind", _, _ -> return! run UseFeature.FeatureUse.StepOfTheWind []
                | "flurry-of-blows", _, None -> return! Error "no foe is named"
                | "flurry-of-blows", _, Some foe ->
                    do! harmGuard actor intent ally foe
                    let! spent = run UseFeature.FeatureUse.FlurryOfBlows [ foe.Id ]

                    // Two Unarmed Strikes, the second against the world the first left (none at a foe it killed).
                    let blow (after: World, rolls: RollResult list, events: Event list) =
                        let struck = after.Characters[foe.Id]

                        if struck.Life = Dead then
                            after, rolls, events
                        else
                            match strike rng after after.Characters[actor.Id] struck None [] with
                            | Ok(roll, hurt) -> Evolve.fold after hurt, rolls @ [ roll ], events @ hurt
                            | Error _ -> after, rolls, events

                    let _, rolls, events = (Evolve.fold world spent.Events, [], spent.Events) |> blow |> blow

                    return
                        { spent with
                            Rolls = (if rolls.IsEmpty then spent.Rolls else rolls)
                            Events = events }
                | _ when Features.isWithBlow entry -> return! Error "there is no blow for it"
                | _ -> return! Error $"there is no feature '{key}'"
            }

        played |> Result.mapError (featureRefusal entry)

/// The weapon a hero has in hand; None: bare hands.
let weaponInHand (world: World) (actor: Character) =
    World.itemsHeldBy actor.Id world
    |> List.tryFind (fun item ->
        item.Kind.IsWeapon && actor.Equipped.Contains item.Id && not (item.Tags.Contains "destroyed"))
    |> Option.map _.Id

/// A feature used with a blow, given with no act beside it, is that blow too (#610): "Kai strikes the wolf to stun it" may come
/// as the feature alone. With the weapon in hand, or a monk's bare hands.
let withBlow (world: World) (actions: PlannedAction list) =
    actions
    |> List.collect (fun action ->
        let isAlone =
            actions |> List.forall (fun other -> other.Actor <> action.Actor || isBonusFeature other.Kind)

        match action.Kind, world.Characters.TryFind action.Actor with
        | UseFeature(_, Some foe), Some actor when isWithBlow action.Kind && isAlone ->
            [ action
              { action with
                  Kind = Attack(foe, weaponInHand world actor) } ]
        | _ -> [ action ])

/// The feature's pool that pays for this spell in place of a slot, while it has a use left: Favored Enemy and Paladin's
/// Smite (#360).
let freeUse (actor: Character) (spell: string) =
    Spellcasting.featurePool actor spell
    |> Option.filter (fun pool -> actor.Resources.TryFind pool |> Option.exists (fun uses -> uses.Current > 0))

let private notCast (spell: Spells.SpellData) (reason: string) = $"no {spell.Name} is cast: {reason}"

/// The weapon that carries the spell (#405), since a cast names none: of the actor's weapons that suit the spell, one
/// the words name, then one that suits the distance (no bow at a foe Close, no blade at one Far), then one equipped, then
/// the best dice. None: an Unarmed Strike.
let private swingWeapon (world: World) (actor: Character) (intent: string) (hit: Spells.HitSpell) target =
    let said = Cues.words intent

    let isNamed (item: Item) =
        Cues.namingWords item.Name |> List.exists (fun word -> said.Contains(word.ToLowerInvariant()))

    let zone =
        world.Combat
        |> Option.bind (fun combat -> combat.Order |> List.tryFind (fun other -> Some other.Id = target))
        |> Option.bind _.Zone

    let weapons =
        World.itemsHeldBy actor.Id world
        |> List.choose (fun item ->
            match item.Kind with
            | Weapon key when not (item.Tags.Contains "destroyed") ->
                Srd.tryWeapon key |> Option.map (fun data -> item, data)
            | _ -> None)

    let suits (_, data: Srd.WeaponData) = hit.Swing <> Spells.MeleeOrUnarmed || not data.Ranged

    let rank (item: Item, data: Srd.WeaponData) =
        let isAwkward = (data.Ranged && zone = Some Close) || (not data.Ranged && zone = Some Far)
        not (isNamed item), isAwkward, not (actor.Equipped.Contains item.Id), -(Srd.average data.Damage)

    let named = weapons |> List.filter (fst >> isNamed)

    match weapons |> List.filter suits |> List.sortBy rank with
    | _ when not named.IsEmpty && not (List.exists suits named) -> Error "it needs a melee weapon or a bare hand"
    | (item, _) :: _ -> Ok(Some item.Id)
    | [] when hit.Swing = Spells.MeleeOrUnarmed -> Ok None
    | [] -> Error "it needs a weapon in hand"

/// Before the blow that carries a spell (#405): whether the actor can cast it (`CastSpell.castLanding`, tried on dice
/// that count for nothing), and the weapon to strike with. `targets`: none when the attack's own guards check the target.
let readySwing
    (world: World)
    (actor: Character)
    (intent: string)
    (spell: Spells.SpellData, hit)
    (targets: CharacterId list)
    aimed
    =
    let request: CastSpell.Cast =
        { Caster = actor.Id
          Spell = spell.Key
          SlotLevel = None
          Targets = targets }

    CastSpell.castPaid Set.empty targets.IsEmpty (freeUse actor spell.Key) (Rng.seeded 0UL) world request
    |> Result.mapError (String.concat "; ")
    |> Result.bind (fun _ -> swingWeapon world actor intent hit aimed)
    |> Result.mapError (notCast spell)

/// The spell that this order's blow carries (#405), and the same blow without it.
let plainBlow (world: World) (order: PlannedAction) =
    match order.Kind with
    | Cast(SpellId(Spells.Carried(spell, hit)), target :: _) ->
        let weapon =
            world.Characters.TryFind order.Actor
            |> Option.bind (fun actor -> swingWeapon world actor order.Intent hit (Some target) |> Result.toOption)
            |> Option.flatten

        Some(
            spell,
            { order with
                Kind = Attack(target, weapon) }
        )
    | _ -> None

/// `strike` for the blow that carries a spell, or for a plain attack with none.
let strikeFor
    sneak
    (carried: (Spells.SpellData * Spells.HitSpell) option)
    rng
    world
    (actor: Character)
    target
    blow
    sources
    =
    let ability =
        match carried with
        | Some(_, { Swing = Spells.GuidedWeapon }) -> Sheet.casting actor |> Option.map _.Ability
        | _ -> None

    strikeBy ability sneak rng world actor target blow sources

/// Extra Attack (SRD 5.2.1, level 5): "You can attack twice instead of once whenever you take the Attack action". The one
/// weapon that a hero threw is gone after the first blow; of a stack there is another. A crossbow or a firearm (Loading) shoots
/// once in an action. Haste gives one blow more, once in a turn (`isFirst`). `struck`: the blows of this action so far. No spell but a smite, a Bonus Action
/// beside the attack, is part of that action.
let hasNextBlow struck isFirst carried (world: World) (actor: Character) (blow: Throws.Blow) =
    let isAttackAction =
        carried
        |> Option.forall (fun (spell: Spells.SpellData, _: Spells.HitSpell) -> spell.CastingTime = Spells.BonusAction)

    let canRepeat =
        match blow.Weapon |> Option.bind world.Items.TryFind with
        | Some item when blow.IsThrown -> item.Quantity > struck
        | Some { Kind = Weapon key } ->
            not (Srd.tryWeapon key |> Option.exists (fun weapon -> weapon.Properties |> List.contains "loading"))
        | _ -> true

    let more = [ Sheet.hasFeature actor Features.ExtraAttack; isFirst && Active.isUnder "haste" actor ]

    struck <= (more |> List.filter id |> List.length) && isAttackAction && canRepeat

/// The spell carried by a blow, once the blow is rolled (#405). A hit that left the target standing casts it: the slot
/// goes and the spell lands. The attack's roll names both, with the damage of both; then the spell's own rolls. A miss, or
/// a blow that felled the target by itself, spends nothing, and the roll says so. `world`: after the blow.
let landSpell (rng: Rng) (world: World) (spell: Spells.SpellData) (roll: RollResult) =
    let kept =
        match roll with
        | Attacked(attacker, target, weapon, d20, armorClass, hit, critical, amount) when spell.Level > 0 ->
            Attacked(attacker, target, $"{weapon} ({spell.Name} not spent)", d20, armorClass, hit, critical, amount)
        | _ -> roll

    match roll with
    | Attacked(attacker, target, weapon, d20, armorClass, true, critical, amount) when
        world.Characters[target].Life <> Dead
        ->
        let request: CastSpell.Cast =
            { Caster = attacker
              Spell = spell.Key
              SlotLevel = None
              Targets = [ target ] }

        let free = freeUse world.Characters[attacker] spell.Key

        match CastSpell.castLanding critical Set.empty false free rng world request with
        | Ok outcome ->
            let told = $"{weapon} and {spell.Name}"
            let total = amount + Harm.dealtTo target outcome.Events

            Attacked(attacker, target, told, d20, armorClass, true, critical, total) :: outcome.Rolls, outcome.Events
        | Error _ -> [ kept ], []
    | _ -> [ kept ], []

/// The blow and the spell it carries, outside a round (`Round` has its own zones).
let private swing rng world (actor: Character) (order: PlannedAction) (spell: Spells.SpellData, hit) targets =
    result {
        let! target = List.tryHead targets |> Result.requireSome (notCast spell "it needs a foe to strike")
        let! weapon = readySwing world actor order.Intent (spell, hit) targets (Some target)

        let! roll, events =
            strikeFor
                true
                (Some(spell, hit))
                rng
                world
                actor
                world.Characters[target]
                (Throws.blowOf world order weapon)
                []
            |> Result.mapError (notCast spell)

        let rolls, landed = landSpell rng (Evolve.fold world events) spell roll
        return rolls, events @ landed
    }

/// Whom this cast lands on (`SpellAim.aim`). An unknown spell keeps its targets: `CastSpell.cast` refuses it.
let private aimOf (world: World) (actor: Character) (order: PlannedAction) ally (spell: SpellId) targets =
    match Spells.tryFind (Id.spell spell) with
    | Some found -> SpellAim.aim world actor ally order.Intent found targets
    | None -> Ok targets

/// A cast (#119), shared by the party's turn and a round page's turns. A spell aimed against its targets
/// (`harmfulCast`) has an attack's guards: never on a companion (`ally`), and someone not hostile must be named, since
/// the id enum forces some target even when the words name nobody here. A harmful spell with no target is aimed at a
/// thing or a place ("burning hands at the crate"): `CastSpell.castPaid` spends the slot and rolls nothing. Otherwise
/// `CastSpell.cast` checks the spell, the slot and the targets, and rolls. The rolls (an `Unrolled` for a cast that rolls
/// none: darts, healing, a narrated spell) and events; Error is the refusal reason, which says the spell is not cast
/// (a refusal about a target alone read as the spell going off elsewhere, dev story 10 Dec).
/// `dodging`: who dodges on a round page (none outside a fight).
/// A spell that lands with a weapon's hit (`Spells.OnHit`, #405) is a weapon attack first (`swing`).
let castSpell
    (dodging: Set<CharacterId>)
    (rng: Rng)
    (world: World)
    (actor: Character)
    (order: PlannedAction)
    (ally: Character -> bool)
    (spell: SpellId)
    (targets: CharacterId list)
    =
    let aimed = aimOf world actor order ally spell targets
    let targets = aimed |> Result.defaultValue targets
    let found = targets |> List.choose world.Characters.TryFind
    let harmful = (harmfulCast (Cast(spell, targets))).IsSome

    let guarded =
        match aimed with
        | Error reason -> Error reason
        | Ok _ when not harmful -> Ok()
        | Ok _ when
            found
            |> List.exists (fun target ->
                (target.Location <> actor.Location || target.Life = Dead) && not (names target order.Intent))
            ->
            Error(Cues.nobodyMeant order.Intent)
        | Ok _ ->
            match found |> List.tryFind ally with
            | Some companion -> Error $"{actor.Name} will not turn a spell on {companion.Name}, a companion"
            | None ->
                match
                    found
                    |> List.tryFind (fun target ->
                        target.Attitude <> Hostile && target.Life <> Dead && not (names target order.Intent))
                with
                | Some _ -> Error(Cues.nobodyMeant order.Intent)
                | None -> Ok()

    // A spell aimed at nobody it could strike, by one with no slot left: that is the reason told.
    let guarded =
        guarded
        |> Result.mapError (fun reason ->
            match Spells.tryFind (Id.spell spell) with
            | Some spell when
                (freeUse actor spell.Key).IsNone
                && not (actor.Concentration |> Option.exists (fun held -> held.Spell = spell.Key))
                ->
                CastSpell.slotRefusal actor spell |> Option.defaultValue reason
            | _ -> reason)

    let request: CastSpell.Cast =
        { Caster = actor.Id
          Spell = Id.spell spell
          SlotLevel = None
          Targets = targets }

    let spellName =
        Spells.tryFind (Id.spell spell) |> Option.map _.Name |> Option.defaultValue (Id.spell spell)

    match guarded, request.Spell with
    | Ok(), Spells.Carried carried -> swing rng world actor order carried targets
    | _ ->
        guarded
        |> Result.bind (fun () ->
            let free = freeUse actor request.Spell

            CastSpell.castPaid dodging (harmful && targets.IsEmpty) free rng world request
            |> Result.mapError (String.concat "; ")
            |> Result.map (fun outcome ->
                (if outcome.Rolls.IsEmpty then [ Unrolled actor.Id ] else outcome.Rolls), outcome.Events))
        |> Result.mapError (fun reason -> $"no {spellName} is cast: {reason}")

/// Whether Core would play this cast or feature use as things stand (#588), or why not: tried on dice that count for nothing. Ok for
/// any other act.
let tried (world: World) (order: PlannedAction) : Result<unit, string> =
    let ally (other: Character) = other.Kind = PlayerCharacter || List.contains other.Id world.Party
    let dice = Rng.seeded 0UL

    match order.Kind, world.Characters.TryFind order.Actor with
    | Cast(spell, targets), Some actor ->
        castSpell Set.empty dice world actor order ally spell targets |> Result.map ignore
    | UseFeature(feature, target), Some actor ->
        useFeature dice world actor order.Intent ally feature target |> Result.map ignore
    | _ -> Ok()

let isUsable (world: World) (order: PlannedAction) = tried world order |> Result.isOk

/// A Prone character who can act stands up as part of their next action (#87, Ryan 9 Dec: as in the rules): the
/// event to emit before the action, so its roll is made standing. Not for a rest (the rest stands them up), an
/// impossible act, or a fight order outside a fight; a downed character stays Prone (#94), and so does one who is held:
/// "If your Speed is 0, you can't right yourself" (SRD 5.2.1 Prone, #360).
let standUp (actor: Character) (kind: ActionKind) =
    let acts =
        match kind with
        | NoRoll _
        | Help _
        | Check _
        | Contest _
        | Attack _
        | UseFeature _
        | Cast _
        | Dodge _
        | Flee _
        | Yield _
        | Breathe _ -> true
        | TakeRest _
        | Impossible _ -> false

    [ if
          acts
          && actor.Life = Alive
          && Sheet.canAct actor
          && not (Sheet.held actor)
          && actor.Conditions.ContainsKey Prone
      then
          ConditionRemoved(actor.Id, Prone) ]

/// Somebody could still find the one who hides: the person they named lives, wherever that is, or anybody outside the
/// party who is not a friend is here and can act.
let private mayNotice (world: World) (actor: Character) (named: CharacterId) =
    world.Characters.TryFind named |> Option.exists (fun person -> person.Life = Alive)
    || world.Characters.Values
       |> Seq.exists (fun person ->
           person.Location = actor.Location
           && person.Attitude <> Friendly
           && not (List.contains person.Id world.Party)
           && Sheet.canAct person)

let private act
    (raiders: Raid.Raiders)
    (story: StoryDifficulty option)
    (answers: RulingAnswers)
    (rng: Rng)
    (outcome: Outcome)
    (actor: Character)
    (action: PlannedAction)
    =
    let world = outcome.World
    // The rulings' focused questions (#181): asked by the Engine before the dice.
    let answer = RulingAnswers.tryFind answers action

    match action.Kind with
    // A drunk SRD healing potion heals by its dice and is used up (#133).
    | NoRoll _ -> commit outcome (Unrolled actor.Id) (Rulings.drinkWith answer rng world actor action.Intent)
    | Impossible reason -> refuse outcome actor.Id reason
    // Their act comes right after the check it helps (`Helping.joined`).
    | Help whom ->
        match List.tryLast (outcome.Rolls |> List.filter (_.IsHelped >> not)) with
        | Some(Checked(roller, _, _, _, success)) when roller = whom ->
            commit outcome (Helped(actor.Id, whom, success)) []
        | _ -> refuse outcome actor.Id "there is nothing to help with"
    // Fight orders (model-hidden; Round.round plays them). Outside a fight they mean nothing.
    | Dodge _
    | Flee _
    | Yield _
    | Breathe _ -> refuse outcome actor.Id "there is no fight"
    | Check(reason, kind, asked, advantage, against) ->
        // Sticky DCs (#135): a DC already set on what the check is against stands; otherwise this roll sets it.
        // The store keeps the Interpreter's pick; the story's bias (#154) is applied here, at the roll, so a Gentle
        // retry rolls one rung easier than the pick each time, not one rung easier than the last roll.
        let pick, setting = Obstacles.rolling world kind asked against

        let difficulty = if Obstacles.sticks world kind against then StoryDifficulty.biasDc story pick else pick
        let roll, inspired = rollCheck rng world actor kind difficulty advantage
        // A Medicine check can stabilise a dying companion (#26).
        // A Strength or Dexterity check frees a Grappled or Restrained actor (#138).
        commit
            outcome
            roll
            (setting
             @ inspired
             @ Harm.stabiliseWith answer world actor (action.Intent + " " + reason) roll
             @ Clock.breakFree actor roll)
    | Contest(kind, opponentId, opposing) ->
        match world.Characters.TryFind opponentId with
        | Some opponent when opponent.Location = actor.Location && opponent.Life = Alive ->
            // A won shove knocks the loser Prone, a won grapple holds them (#133).
            let roll, spent = rollContest rng world actor kind opponent opposing Normal
            commit outcome roll (spent @ Rulings.contestWonWith answer world action.Intent kind roll)
        // Hiding needs no opponent who is here (#456): the SRD's Hide action, a DC 15 Dexterity (Stealth) check. With
        // nobody left to notice, failing would change nothing, so there is no roll (#403's rule).
        | _ when kind = SkillCheck Stealth && not (mayNotice world actor opponentId) ->
            commit outcome (Unrolled actor.Id) []
        | _ when kind = SkillCheck Stealth ->
            let difficulty = StoryDifficulty.biasDc story Medium
            let roll, inspired = rollCheck rng world actor kind difficulty Normal
            commit outcome roll inspired
        | _ -> refuse outcome actor.Id "the opponent is not here"
    | UseFeature(feature, target) ->
        let companion (other: Character) = other.Kind = PlayerCharacter || List.contains other.Id world.Party

        match useFeature rng world actor action.Intent companion feature target with
        | Error reason -> refuse outcome actor.Id reason
        | Ok play ->
            // Whoever a feature harmed counts as attacked: a Damage op for them is refused (Decide).
            { outcome with
                World = Evolve.fold outcome.World play.Events
                Rolls = outcome.Rolls @ play.Rolls
                Events = outcome.Events @ play.Events
                Attacked = Set.union outcome.Attacked (Set.ofList play.Harmed) }
    | Attack(targetId, weapon) ->
        match world.Characters.TryFind targetId with
        | None -> refuse outcome actor.Id "no such target"
        | Some target when (target.Location <> actor.Location || target.Life = Dead) && not (names target action.Intent) ->
            refuse outcome actor.Id (AttackChoice.nobodyReason action.Intent)
        | Some target when target.Location <> actor.Location -> refuse outcome actor.Id $"{target.Name} is not here"
        | Some target when target.Life = Dead -> refuse outcome actor.Id $"{target.Name} is already dead"
        // Nobody attacks themself (#180): the attack question never offers the actor, so this is the Interpreter's
        // forced id when the question failed, or a non-player's.
        | Some target when target.Id = actor.Id -> refuse outcome actor.Id $"{actor.Name} has no one here to attack"
        // The id enum forces some id even when the player names a foe that does not exist yet; it then lands
        // on a companion. The party never fights itself.
        | Some target when actor.Kind = PlayerCharacter && target.Kind = PlayerCharacter ->
            refuse outcome actor.Id $"{actor.Name} will not attack {target.Name}, a companion"
        // Same cause, other victim: "attack the wolf" with no wolf present lands on whoever is here. Attacking
        // someone who is not hostile must name them.
        | Some target when target.Attitude <> Hostile && not (names target action.Intent) ->
            refuse outcome actor.Id (AttackChoice.nobodyReason action.Intent)
        | Some target ->
            // Outside a fight a page may hold two attacks by one member: Sneak Attack is for the first that earns it.
            let sneaked = hasSneaked actor outcome.Events

            let blow = Throws.blowOf world action weapon

            // One blow, also with Extra Attack: a hero's blow that lands here starts a fight (`Combat.partyAttacks`), whose
            // round plays both.
            match strikeWith (not sneaked) rng world actor target blow [] with
            | Error reason -> refuse outcome actor.Id reason
            | Ok(roll, events) ->
                { commit outcome roll events with
                    Attacked = outcome.Attacked.Add target.Id }
    | Cast(spell, targets) ->
        let companion (target: Character) = target.Kind = PlayerCharacter || List.contains target.Id world.Party

        match castSpell Set.empty rng world actor action companion spell targets with
        | Error reason -> refuse outcome actor.Id reason
        | Ok(rolls, events) ->
            // The targets of a harmful cast count as attacked: a Damage op for them is refused (Decide), and a fight starts.
            let harmed =
                if Spells.tryFind (Id.spell spell) |> Option.exists SpellAim.angers then
                    aimOf world actor action companion spell targets |> Result.defaultValue [] |> Set.ofList
                else
                    Set.empty

            { outcome with
                World = Evolve.fold outcome.World events
                Rolls = outcome.Rolls @ rolls
                Events = outcome.Events @ events
                Attacked = Set.union outcome.Attacked harmed }
    | TakeRest kind ->
        match (if outcome.Rested then None else Rest.restRefusal world kind) with
        | Some _ when RulingAnswers.tryFind answers action = Some NightAnswer ->
            // The sleep begins in the evening, so there is still one long rest in 24 hours.
            let waited = Clock.advanceTime world (World.untilEvening world.Clock)

            { commit outcome (Unrolled actor.Id) (waited @ Night.restRaided raiders rng (Evolve.fold world waited) kind) with
                Rested = true }
        | Some reason ->
            // Said plainly: the page told a whole night that gave nothing. They may still wait for the evening.
            refuse outcome actor.Id $"{reason}: nobody falls asleep, and no rest is taken however long they lie there"
        | None ->
            // One rest per page covers the whole party, however many members asked for it.
            let events = if outcome.Rested then [] else Night.restRaided raiders rng world kind

            { commit outcome (Unrolled actor.Id) events with
                Rested = true }

/// The refusal of an act by someone who cannot act.
let private unableToAct (actor: Character) =
    Refused(actor.Id, (if actor.Life = Dead then $"{actor.Name} is dead" else $"{actor.Name} cannot act right now"))

/// Whether this act is refused because its actor cannot act. A living member may still ask for a rest.
let private refusedFor (actor: Character) (action: PlannedAction) =
    not (Sheet.canAct actor) && not (action.Kind.IsTakeRest && actor.Life <> Dead)

let private step
    (raiders: Raid.Raiders)
    (story: StoryDifficulty option)
    (answers: RulingAnswers)
    (rng: Rng)
    (outcome: Outcome)
    (action: PlannedAction)
    =
    match outcome.World.Characters.TryFind action.Actor with
    | None -> refuse outcome action.Actor $"no character '{Id.character action.Actor}'"
    // The page ends where the night's event comes (#338): what was ordered for after the sleep is not played.
    | Some actor when
        outcome.Events |> List.exists (fun event -> event.IsNightTold || event.IsCampRaided)
        && not (action.Kind.IsTakeRest || action.Kind.IsNoRoll)
        ->
        refuse outcome actor.Id "something comes before this can be done; it waits for the next page"
    // A rest covers the whole party and needs nobody to act: the downed or sleeping rest too (Rest.rest wakes
    // the downed). Refusing it lost a night's sleep in the heldout gate (9 Dec). The dead do not rest.
    | Some actor when refusedFor actor action ->
        { outcome with
            Rolls = outcome.Rolls @ [ unableToAct actor ] }
    | Some actor ->
        match standUp actor action.Kind with
        | [] -> act raiders story answers rng outcome actor action
        | standing ->
            // Up first, then the act. An act the guards refuse (no dice rolled yet) leaves them where they were.
            let stood =
                { outcome with
                    World = Evolve.fold outcome.World standing
                    Events = outcome.Events @ standing }

            let acted = act raiders story answers rng stood stood.World.Characters[actor.Id] action

            match List.tryLast acted.Rolls with
            | Some(Refused(_, reason)) -> refuse outcome actor.Id reason
            | _ -> acted

/// A Medicine check by someone with a dying party member here (`Harm.dyingNear`): a check to stabilise (#143).
let stabilising (world: World) (action: PlannedAction) =
    match action.Kind with
    | Check(_, SkillCheck Medicine, _, _, _) ->
        world.Characters.TryFind action.Actor
        |> Option.exists (fun actor -> not (Harm.dyingNear world actor).IsEmpty)
    | _ -> false

/// The plan's words give the potion to somebody. Guards only: without these words the act rolls as it always did, so "puts the potion
/// away and binds her wounds" and "brews a healing potion" do.
let private givesPotion =
    Cues.wholeWords
        [ @"(?:administer|pour|giv|feed|offer|tip|trickl)\w*\b(?:(?!\band\b)[^.,;])*\bpotions?"
          @"(?:us(?:e|es|ing)|with|by) (?:\S+ ){1,3}potions?"
          @"potions?\b[^.;]*\b(?:administer|pour|giv|feed|tip|trickl)\w* (?:it|some)" ]

let private leavesShut =
    Cues.wholeWords [ "not"; @"\w+n['’]t"; "never"; "without"; "instead"; "rather" ]

/// A hero gives a healing potion that the heroes hold to somebody who is hurt (#609, docs/design/spilled-potion.md): by the rules
/// that never fails, whatever the plan says. Only for the check that the plan gives to such care. Not in a fight, where the healing
/// comes after the round, and a check that stabilises may save the fallen before their own turn.
let private isPouring (world: World) (action: PlannedAction) =
    match action.Kind with
    | Check(_, (SkillCheck Medicine | AbilityCheck Wisdom), _, _, _) ->
        world.Combat.IsNone
        && List.contains action.Actor world.Party
        && givesPotion.IsMatch action.Intent
        && not (leavesShut.IsMatch action.Intent)
        && world.Party |> List.exists (fun hero -> not (Potions.heldBy world hero).IsEmpty)
        && world.Characters.Values
           |> Seq.exists (fun person ->
               person.Location = world.PartyLocation && person.Life <> Dead && person.Hp.Current < person.Hp.Max)
    | _ -> false

/// Why a member needs no roll to disarm a beaten foe.
let private unopposed = "beaten, they do not fight for it"

/// The act names this thing by its last word: "the scimitar", not "the curved one" of a Curved Scimitar.
let private namesHeld (action: PlannedAction) (item: Item) =
    Cues.hasWord (((Slug.ofName item.Name).Split '-' |> Array.last)) (action.Intent.ToLowerInvariant())

/// Words of a taking. A guard only: without one the act rolls as it always did, so "slips poison into his cup" does.
let private takes =
    System.Text.RegularExpressions.Regex(
        @"\b(tak(e|es|ing)|disarm|snatch|reliev|grab|seiz|pull|pry|pri(es|se)|lift|remov|collect|strip|wrest|wrench|twist|confiscat)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
    )

/// Plain words for what somebody has on them. Not a lock on their belt, nor a dart in their neck.
let private belongings =
    Cues.wholeWords
        [ "blades?"
          "weapons?"
          "swords?"
          "armou?r"
          "gear"
          "belongings"
          "everything"
          "purse"
          "pouch"
          "coins?"
          "gold" ]

/// Beaten, or tied up by the party.
let private keepsNothing (world: World) (person: CharacterId) =
    Asked.isBeaten world person
    || World.tryCharacter person world |> Option.exists (World.isBound world)

/// A member's nimble hands take a thing that a beaten foe holds (#584, `Asked.isBeaten`): the foe is whom the act is against. The dice had Cob, on his
/// knees with 2 hit points, keep his scimitar from Hilde's open hand. An act by strength may be a hold or a shove, so it rolls.
let isDisarming (world: World) (action: PlannedAction) =
    let foe =
        match action.Kind with
        | Contest((SkillCheck SleightOfHand | AbilityCheck Dexterity), opponent, _) -> Some opponent
        | Check(_, (SkillCheck SleightOfHand | AbilityCheck Dexterity), _, _, Some against) ->
            Some(CharacterId(Id.obstacle against))
        | _ -> None

    List.contains action.Actor world.Party
    && takes.IsMatch action.Intent
    && foe
       |> Option.exists (fun foe ->
           keepsNothing world foe
           // One who lies knocked out keeps nothing, whatever plain word is used: "his blade and his purse".
           && ((world.Characters[foe].Conditions.ContainsKey Unconscious
                || World.isBound world world.Characters[foe])
               && belongings.IsMatch action.Intent
               || Asked.holdings world foe |> List.exists (namesHeld action)))

/// A member takes something off this beaten foe with no roll, whichever step took the roll away (`settleTrivial`, `settleByOdds`, the Interpreter).
/// Then nobody asks them for it, as nobody asks one whom a roll is against (`Asked.offered`). "Cob hands Pip his scimitar" is no taking.
let isDisarmed (world: World) (actions: PlannedAction list) (person: CharacterId) =
    keepsNothing world person
    && actions
       |> List.exists (fun action ->
           action.Kind.IsNoRoll
           && List.contains action.Actor world.Party
           && takes.IsMatch action.Intent
           && Asked.holdings world person |> List.exists (namesHeld action))

/// Whoever is beaten, or tied up, does not fight what the act does to them.
let private isUnopposed (world: World) (action: PlannedAction) =
    isDisarming world action || Prisoners.isTying world action

/// A very easy task (DC 5) succeeds without a roll (docs/rules-cuts.md, 8 Dec). The Interpreter chooses VeryEasy
/// only for acts that need no roll: in six main-set runs, the confirmation runs and five story runs every one was
/// lighting a torch or lantern, the straps of one's own armour, and the like. Saving throws keep their roll: a save
/// resists something that happens to the character, which is not a trivial act.
///
/// A Medicine check while a party member here is dying is an attempt to stabilise them (#143): code sets the SRD's
/// DC 10 (Easy) whatever the model chose, and keeps the roll (`Harm.stabiliseWith` needs a rolled success).
let settleTrivial (world: World) (action: PlannedAction) =
    match action.Kind with
    | _ when isUnopposed world action -> { action with Kind = NoRoll unopposed }
    | Check(reason, SkillCheck Medicine, _, advantage, _) when stabilising world action ->
        { action with
            Kind = Check(reason, SkillCheck Medicine, Easy, advantage, None) }
    | AbilityOrSkillCheck(reason, _, VeryEasy) ->
        { action with
            Kind = NoRoll $"very easy, no roll needed ({reason})" }
    | _ -> action

let noScrolls = "this game has no rule for spell scrolls, so it is not read and not used up"

/// A spell scroll is no weapon, and the game has no rule that casts from one (evening4, find 8): the players are told so.
let settleScroll (world: World) (action: PlannedAction) =
    match action.Kind with
    | Attack(_, Some weapon) when
        world.Items.TryFind weapon
        |> Option.exists (fun item -> not item.Kind.IsWeapon && Cues.hasWord "scroll" (item.Name.ToLowerInvariant()))
        ->
        { action with
            Kind = Impossible noScrolls }
    | _ -> action

/// The acts that pour a potion lose their roll (`isPouring`). Not beside an attack, a spell or a feature: that may begin a fight,
/// and its first round is played from these acts.
let settlePouring (world: World) (actions: PlannedAction list) =
    if
        actions
        |> List.exists (fun action -> action.Kind.IsAttack || action.Kind.IsCast || action.Kind.IsUseFeature)
    then
        actions
    else
        actions
        |> List.map (fun action ->
            if isPouring world action then
                { action with
                    Kind = NoRoll "a potion needs no roll" }
            else
                action)

/// Nobody is their own opponent (#542, docs/design/self-roll.md): with nobody in the state to name, the Interpreter names the
/// hero. The same check at Medium, with no opponent.
let notAgainstSelf (action: PlannedAction) =
    match action.Kind with
    | Contest(kind, opponent, _) when opponent = action.Actor ->
        { action with
            Kind = Check(action.Intent, kind, Medium, Normal, None) }
    | _ -> action

/// The DC bias by the story's difficulty (#154, `StoryDifficulty.biasDc`) on a check the Interpreter chose. The
/// Engine applies it last, after `settleTrivial` and the roll and rest checks, so a Gentle Easy check is a rolled
/// DC 5, not a success with no roll, and no model request differs by difficulty. Not the stabilising Medicine check
/// (code's DC 10, the SRD's, `settleTrivial`). Other DCs are numbers (spell saves, Concentration, morale) and stay.
/// Not a check against something that holds or sets a DC (#135, `Obstacles.sticks`): the store keeps the pick, and
/// `runWith` biases it at the roll, so a Gentle retry does not drop a rung each time.
let biasDc (difficulty: StoryDifficulty option) (world: World) (action: PlannedAction) =
    match action.Kind with
    | Check _ when stabilising world action -> action
    | Check(_, kind, _, _, against) when Obstacles.sticks world kind against -> action
    | Check(reason, kind, dc, advantage, against) ->
        { action with
            Kind = Check(reason, kind, StoryDifficulty.biasDc difficulty dc, advantage, against) }
    | _ -> action

/// Keep only the actions of characters the player's text names, unless it speaks for the group ("we", "they",
/// "everyone"...). The Interpreter adds unasked actions for the other party member, nearly always a Perception
/// roll ("Bram watches the treeline"): 3 to 9 per 288-page story run on 8 Dec, and never one the player asked
/// for. If the text names nobody (a bare pronoun), or none of the named members has an action, everything is kept.
/// A text in the first person ("I climb while Bram holds the rope") also speaks for one member it does not name:
/// the first unnamed member with an action, in the Interpreter's order, keeps theirs (in a party of two, exactly
/// the speaker). No frozen eval input is in the first person, so this changes no eval result (9 Dec, issue #6).
/// "She" or "he" doing something also speaks for an unnamed member it fits, unless it may be someone the text names (#311):
/// "Bram swings at the wolf and she shoots it" asks Mira too, "Bram asks Netta if she shoots" does not. Never "it", which is
/// nearly always a thing ("kicks the door and it falls"). "They" always speaks for the group, though it may be one named
/// hero who is they: an unasked order is a smaller harm than a hero's order lost.
let dropUnasked (world: World) (input: string) (actions: PlannedAction list) =
    // The player's own voice, not a character's quoted line: `Bram says "I will hold it"` has no speaker, and "Everyone,
    // down!" is not the player's party.
    let voice = Cues.outsideQuotes input

    // Only party members count: a text that names just an NPC ("Ask the guard...") names no actor.
    let namedParty =
        world.Party
        |> List.filter (fun id -> world.Characters.TryFind id |> Option.exists (fun character -> names character input))
        |> Set.ofList

    // A named member with no action of their own is acted on or with ("She throws the rope up to Bram", "Give Bram
    // the potion"): the actor is the unnamed one, so naming them asks for nothing to be dropped.
    let namedActs = actions |> List.exists (fun action -> namedParty.Contains action.Actor)

    let everyoneNamed =
        world.Characters.Values
        |> Seq.filter (fun character -> character.Location = world.PartyLocation && names character input)
        |> List.ofSeq

    if Cues.group.IsMatch voice || not namedActs then
        actions
    else
        let inParty (action: PlannedAction) = List.contains action.Actor world.Party

        // "I, Bram, hold the rope" or "I'm Bram": the speaker is named, so no unnamed member speaks.
        let speakerNamed =
            Cues.introductions voice
            |> List.exists (fun words ->
                world.Party
                |> List.exists (fun id ->
                    world.Characters.TryFind id |> Option.exists (fun character -> names character words)))

        let speaker =
            if Cues.firstPerson.IsMatch voice && not speakerNamed then
                actions
                |> List.tryFind (fun action -> inParty action && not (namedParty.Contains action.Actor))
                |> Option.map _.Actor
            else
                None

        let meant (id: CharacterId) =
            world.Characters.TryFind id
            |> Option.bind _.Pronouns
            |> Option.exists (fun pronouns ->
                not pronouns.IsIt
                && (Cues.doer (Pronouns.subject pronouns)).IsMatch voice
                && everyoneNamed |> List.exists (_.Pronouns >> Option.forall ((=) pronouns)) |> not)

        // Drop only unnamed party members other than the speaker; anyone else is left for the party-only rule.
        actions
        |> List.filter (fun action ->
            not (inParty action)
            || namedParty.Contains action.Actor
            || Some action.Actor = speaker
            || meant action.Actor)

/// In a fight (#116): when the player's words name party members and none of them can act ("Fenn throws his dagger"
/// while Fenn is down), nobody else was asked for anything, so every order is dropped and code's defaults play the
/// round. In two 9 Dec combat runs (`-233528-5a3-combat-a`, `-194800-5a-combat-b`) all 11 such pages gave the
/// member who could act an order of the model's own making (watching, a Perception check), which `dropUnasked` keeps
/// because no named member has an order. Only when the text opens with a downed member's name as its subject (not
/// "Mira's", not "Mira," as an address): "Tend to Mira" asks the one who can act. Not for group words, or a text in
/// the first person (the speaker may be the one who can act).
let dropForTheFallen (world: World) (input: string) (actions: PlannedAction list) =
    let voice = Cues.outsideQuotes input

    let named =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.filter (fun character -> names character input)

    let opensWith (character: Character) =
        let first = character.Name.Split(' ', System.StringSplitOptions.RemoveEmptyEntries) |> Array.head

        [ character.Name; first ]
        |> List.exists (fun name ->
            System.Text.RegularExpressions.Regex.IsMatch(
                voice.TrimStart(),
                $@"^{System.Text.RegularExpressions.Regex.Escape name}\s",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            ))

    if
        named.IsEmpty
        || named |> List.exists Sheet.canAct
        || not (named |> List.exists opensWith)
        || Cues.group.IsMatch voice
        || Cues.firstPerson.IsMatch voice
    then
        actions
    else
        []

/// Why a round refuses the order of a party member who cannot act (#115), from their state. The combat
/// Interpreter never offers them (`CombatOrders.actors`); a fight's first round comes from the exploration Interpreter,
/// which can.
let fallenReason (character: Character) =
    match character.Life with
    | Down -> "down and unconscious, so they take no part this round"
    | Dead -> "dead"
    | Alive -> "unable to act this round"

/// The party members who cannot act as a round begins (#115).
let private fallenIn (world: World) =
    world.Party
    |> List.filter (fun id -> world.Characters.TryFind id |> Option.exists (Sheet.canAct >> not))
    |> Set.ofList

/// What the Resolver and the Narrator are told of a round's orders (#115): the orders of party members who could
/// act as it began, and every dice line but the refusals of those who could not. The page keeps everything.
let hideFallen (world: World) (actions: PlannedAction list) (rolls: RollResult list) =
    let fallen = fallenIn world

    actions |> List.filter (fun action -> not (fallen.Contains action.Actor)),
    rolls
    |> List.filter (function
        | Refused(id, _) -> not (fallen.Contains id)
        | _ -> true)

/// What the Resolver and the Narrator are told of a turn page's acts (#385), as `hideFallen` for a round: without the acts
/// refused because their actor could not act, nor those refusals, which they told as tries. The page keeps everything.
/// `world`: the world before the page. Party members only. `actions` is as given when nothing was refused so.
let hideUnable (world: World) (outcome: Outcome) (actions: PlannedAction list) =
    let hidden =
        outcome.Played
        |> List.filter (fun (action, rolls) ->
            List.contains action.Actor world.Party
            && world.Characters.TryFind action.Actor
               |> Option.exists (fun actor -> not (Sheet.canAct actor) && rolls = [ unableToAct actor ]))

    let acts, refusals = List.map fst hidden, List.collect snd hidden

    actions |> List.filter (fun action -> not (List.contains action acts)),
    outcome.Rolls |> List.filter (fun roll -> not (List.contains roll refusals))

/// The acts of a stored turn page without those `hideUnable` hides, read from its log. `world`: the world before the
/// page. A member's refusals are their first acts: once somebody has them up again, their later acts are played.
let shownActs (world: World) (page: Page) =
    let refused =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.filter (Sheet.canAct >> not)
        |> List.collect (fun actor ->
            let refusals = page.Rolls |> List.filter ((=) (unableToAct actor)) |> List.length

            page.Actions
            |> List.indexed
            |> List.filter (fun (_, action) -> action.Actor = actor.Id && refusedFor actor action)
            |> List.truncate refusals
            |> List.map fst)

    page.Actions
    |> List.indexed
    |> List.filter (fun (index, _) -> not (List.contains index refused))
    |> List.map snd

/// The roll check (8 Dec; DECISIONS): a separate call asks whether an Easy check needs a roll at all, and code
/// drops the roll only when the model is sure in both option orders. These are the checks it may ask about:
/// Easy skill or ability checks. Not saves (something happening to the character), not Stealth (whether anyone is
/// watching depends on the scene, which the call does not see), not Medium or harder (the model judged it hard).
/// Never a check to stabilise the dying (#143).
let rollCheckCandidate (world: World) (action: PlannedAction) =
    match action.Kind with
    | _ when stabilising world action -> false
    | AbilityOrSkillCheck(_, SkillCheck Stealth, _) -> false
    | AbilityOrSkillCheck(_, _, Easy) -> true
    | _ -> false

/// The threshold for dropping a roll: p(no roll) in both orders. Chosen on the spike (spikes/phase1/roll_odds.py):
/// at 0.7 no check on a roll item was demoted (highest 0.53), and story checks above it were ordinary acts.
let rollCheckThreshold = 0.7

/// Some NoRoll action when both orders say no roll with p >= threshold; None (keep the roll) otherwise, including
/// whenever an order's odds are missing. The odds are not normalised by the caller; the two answers must hold most of
/// the mass to count (`Odds.leastMass`).
let settleByOdds (action: PlannedAction) (odds: (float * float) option list) =
    let words = [ "ROLL"; "NOROLL" ]

    let asOdds =
        odds
        |> List.map (Option.map (fun (rollOdds, noRollOdds) -> Map [ "ROLL", rollOdds; "NOROLL", noRollOdds ]))

    match action.Kind, Odds.sharesInEveryOrder words asOdds with
    | Check(reason, _, _, _, _), Some orders when
        orders |> List.forall (fun order -> order "NOROLL" >= rollCheckThreshold)
        ->
        let lowest = orders |> List.map (fun order -> order "NOROLL") |> List.min

        Some
            { action with
                Kind = NoRoll $"ordinary, no roll needed (p {lowest:F2}; {reason})" }
    | _ -> None

/// The rest check (8 Dec; DECISIONS): the Interpreter often reads "we make camp for the night" as a search only,
/// or as a short rest. A side question (LONG, SHORT or NO, odds in three option orders) runs when the player's
/// words could mean a rest. Spike: spikes/phase1/rest_odds.fsx, 30/30 on lines its rule's author never saw.
let mayRest (input: string) = Cues.rest.IsMatch input

let restThreshold = 0.8

/// The verdict from the odds of LONG, SHORT and NO in each order: a kind only when every order gives it at least
/// the threshold (normalised over the three answers, which must hold at least half the mass). None otherwise,
/// including on any missing odds.
let restVerdict (odds: Map<string, float> option list) =
    match Odds.verdict restThreshold [ "LONG"; "SHORT"; "NO" ] odds with
    | Some "LONG" -> Some LongRest
    | Some "SHORT" -> Some ShortRest
    | _ -> None

/// Every order clearly says that nobody rests.
let restDenied (odds: Map<string, float> option list) =
    Odds.verdict restThreshold [ "LONG"; "SHORT"; "NO" ] odds = Some "NO"

/// Apply the verdict. A rest the Interpreter gave takes the verdict's kind (every rest on the page, since only the
/// first is applied); with no rest at all, one is added for the first party member able to act, or failing that
/// the first not dead. Never removes a rest. Returns the actions and whether a rest was added. With no verdict a night
/// that may be had wins over an hour's rest on the same page, which has one rest.
let settleRest (world: World) (verdict: RestKind option) (actions: PlannedAction list) =
    match verdict with
    | None ->
        let isNight =
            actions |> List.exists (fun action -> action.Kind = TakeRest LongRest)
            && (Rest.restRefusal world LongRest).IsNone

        actions |> List.filter (fun action -> not (isNight && action.Kind = TakeRest ShortRest)), false
    | Some kind ->
        if actions |> List.exists _.Kind.IsTakeRest then
            actions
            |> List.map (fun action -> if action.Kind.IsTakeRest then { action with Kind = TakeRest kind } else action),
            false
        else
            let holds (test: Character -> bool) (id: CharacterId) = world.Characters.TryFind id |> Option.exists test

            // The first party member in the actions, else in the party, who passes `test`.
            let first test =
                actions
                |> List.map _.Actor
                |> List.filter (fun id -> List.contains id world.Party && holds test id)
                |> List.tryHead
                |> Option.orElse (world.Party |> List.tryFind (holds test))

            // Someone who can act if anyone can; otherwise anyone not dead, since a rest needs nobody to act and
            // wakes the downed (Mechanics.step lets a Down member's rest through). A party all down still sleeps.
            let actor = first Sheet.canAct |> Option.orElse (first (fun character -> character.Life <> Dead))

            match actor with
            | None -> actions, false
            | Some who ->
                let intent =
                    match kind with
                    // "Sleeps through the night" beside the refusal, and the answer told a long rest.
                    | LongRest when (Rest.restRefusal world LongRest).IsSome -> "The party lies down for the night."
                    | LongRest -> "The party settles down and sleeps through the night."
                    | ShortRest -> "The party rests for about an hour."

                actions
                @ [ { Actor = who
                      Intent = intent
                      Kind = TakeRest kind } ],
                true

/// Moves the Resolver writes in a shape the rules refuse, for an intent they allow (#131, move 1 of the #130 audit):
/// in `20261210-103242-t1-dev-new`, 12 first-attempt rejections were a MoveParty to where the party stood and 9 a
/// MoveCharacter for a party member. Code fixes the shape instead of asking for a repair. Going through the ops in
/// order, with the party's place as the earlier ops leave it:
/// - a MoveParty to where the party is is dropped;
/// - a party member's MoveCharacter becomes a MoveParty to that place (the party moves together), and is dropped
///   when that place is "here" or where the party is.
/// - an op that moves a companion alone, or sets how they stand to the party, is held back (#224): only someone who has
///   parted goes their own way, so the companion question decides (CompanionCheck.leaveOps), and neither drags the
///   party along nor costs a repair.
/// A converted MoveParty still goes through Decide, so "no route" stays a real rejection with its repair hint.
/// Returns the ops to apply, the ones dropped, each with the reason, and the companions' ops held. Like the other drops
/// here, dropping is code's own decision, counted in the page's timings ("shapedropped"), not in Rejected.
let shapeMoves (world: World) (ops: Op list) =
    let isMember (who: CharacterId) =
        world.Characters.TryFind who |> Option.exists (fun character -> character.Kind <> NonPlayer)

    let isCompanion (who: CharacterId) = world.Characters.TryFind who |> Option.exists _.Joined.IsSome

    // "Here", before the party goes on, is the place that it leaves: a held op is judged only after the whole answer.
    let named (index: int) (op: Op) =
        let goesOn (op: Op) =
            match op with
            | MoveParty _ -> true
            | MoveCharacter(who, _) -> isMember who && not (isCompanion who)
            | CreateLocation location -> location.PartyEntersNow
            | _ -> false

        let isHere (text: string) = text.Trim().ToLowerInvariant() = "here"

        match op, List.splitAt index ops with
        | MoveCharacter(who, Place text), (before, later) when
            isCompanion who && isHere text && not (List.exists goesOn before) && List.exists goesOn later
            ->
            MoveCharacter(who, Place(Id.location world.PartyLocation))
        | _ -> op

    let held, ops =
        ops
        |> List.mapi named
        |> List.partition (function
            | MoveCharacter(who, _)
            | SetAttitude(who, _) -> isCompanion who
            | _ -> false)

    let dropped op =
        Error
            { Op = op
              Errors = [ "the party is already there" ] }

    // `here`: the party's place after the earlier ops; None once a new place may have been entered (its id is made
    // at commit, so no MoveParty in this answer can name it, and a move back is a real move).
    let step (here: LocationId option) (op: Op) =
        let toward (target: LocationId) =
            if Some target = here then here, dropped op else Some target, Ok(MoveParty target)

        match op with
        | MoveParty target -> toward target
        | MoveCharacter(who, Place text) when isMember who ->
            if text.Trim().ToLowerInvariant() = "here" then here, dropped op else toward (LocationId text)
        | CreateLocation location when location.PartyEntersNow -> None, Ok op
        | other -> here, Ok other

    let shaped =
        ops
        |> List.mapFold (fun here op -> step here op |> fun (after, result) -> result, after) (Some world.PartyLocation)
        |> fst

    shaped |> List.choose Result.toOption,
    shaped
    |> List.choose (function
        | Error drop -> Some drop
        | Ok _ -> None),
    held

/// A fall is its own damage (Srd.fallDamage, rolled by Decide), but the Resolver sometimes adds a bludgeoning Damage
/// op for the same fall, so the character would be hurt twice (4 of 30 real falls in the blind falls set, run
/// `20261209-133023-falls-blind`, three of them Deadly). Splits the ops into those to apply and the bludgeoning
/// Damage ops to drop for anyone who falls on the same page, each with the reason. Like the other drops here, dropping is
/// code's own decision, counted in the page's timings ("falldropped"), not in Rejected.
let fallDamage (ops: Op list) =
    let fallers =
        ops
        |> List.choose (function
            // Only a fall that does damage covers one: under 10 feet the SRD gives none (issue #20).
            | Fall(who, feet, _) when (Srd.fallDamage feet).IsSome -> Some who
            | _ -> None)
        |> Set.ofList

    let doubled (op: Op) =
        match op with
        | Damage(who, _, _, Bludgeoning) -> fallers.Contains who
        | _ -> false

    let drop, keep = ops |> List.partition doubled

    keep,
    drop
    |> List.map (fun op ->
        { Op = op
          Errors = [ "the fall already does this damage" ] })

/// Roll every planned action in order, each against the world the previous ones left, at the story's difficulty
/// (#154: a check against something that holds a DC takes its bias here, `Obstacles.sticks`). `answers`: the
/// rulings' focused questions (#181); with none, the words decide. `raiders`: who may come upon a camp at night.
let runRaided
    (raiders: Raid.Raiders)
    (story: StoryDifficulty option)
    (answers: RulingAnswers)
    (rng: Rng)
    (world: World)
    (actions: PlannedAction list)
    =
    actions
    |> List.fold
        (fun (outcome: Outcome) action ->
            let after = step raiders story answers rng outcome action
            // Rolls are only ever appended, so this action's are the ones after the earlier actions'.
            let own = after.Rolls |> List.skip (min outcome.Rolls.Length after.Rolls.Length)

            { after with
                Played = outcome.Played @ [ action, own ] })
        { World = world
          Rolls = []
          Events = []
          Attacked = Set.empty
          Rested = false
          Played = [] }

/// `runRaided` on a night when nobody comes.
let runAnswered story answers rng world actions = runRaided Raid.nobody story answers rng world actions

/// `runAnswered` with no ruling answers.
let runWith (story: StoryDifficulty option) (rng: Rng) (world: World) (actions: PlannedAction list) =
    runAnswered story RulingAnswers.none rng world actions

/// `runWith` with no story difficulty (the evals and the rules tests): the SRD's DCs as picked.
let run (rng: Rng) (world: World) (actions: PlannedAction list) = runWith None rng world actions

/// The skill that a member's plain Strength or Dexterity check may have lost (#351): Athletics or Acrobatics, only when it would
/// change the hero's roll. The model names the skill in its reason and then writes the bare ability. A difficulty that stands
/// (#135) for the bare ability keeps the check as it is; one that stands for the skill is not lost to a "very easy".
let mayLoseSkill (world: World) (action: PlannedAction) : Skill option =
    match action.Kind, world.Characters.TryFind action.Actor with
    | _ when isUnopposed world action -> None
    | Check(reason, (AbilityCheck(Strength | Dexterity as ability) as plain), difficulty, advantage, against), Some hero when
        List.contains action.Actor world.Party && not (Obstacles.holdsDc world action)
        ->
        let skill = if ability = Strength then Athletics else Acrobatics

        let stands () =
            Obstacles.holdsDc
                world
                { action with
                    Kind = Check(reason, SkillCheck skill, difficulty, advantage, against) }

        if
            Sheet.checkBonus hero (SkillCheck skill) > Sheet.checkBonus hero plain
            && (difficulty <> VeryEasy || stands ())
        then
            Some skill
        else
            None
    | _ -> None

/// The skill question's answer (#351): a clear yes in every order asked.
let isSkill (odds: Map<string, float> option list) = Odds.allAtLeast 0.8 [ "YES"; "NO" ] "YES" odds

/// A clear yes gives the check its skill. Anything less leaves it as it was written.
let withSkill (skill: Skill) (odds: Map<string, float> option list) (action: PlannedAction) =
    match action.Kind with
    | Check(reason, AbilityCheck _, difficulty, advantage, against) when isSkill odds ->
        { action with
            Kind = Check(reason, SkillCheck skill, difficulty, advantage, against) }
    | _ -> action
