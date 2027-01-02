/// Class features (#27, SRD 5.2.1): using a feature, and the hooks for strike, check and initiative that Mechanics and Combat call.
module RPGGen.Core.UseFeature

open FsToolkit.ErrorHandling
open RPGGen.Core.Lookup
open RPGGen.Core.Harm
open RPGGen.Core.Clock
open RPGGen.Core.Rest
open RPGGen.Core.CastSpell

/// Which class feature to use, and on whom (`Mechanics.useFeature` makes one from an order). Features that add to a round
/// (extra Unarmed Strikes, a Dodge) spend their use here; the round runner plays the rest (see the hooks below).
[<RequireQualifiedAccess>]
type FeatureUse =
    /// Fighter 1: regain 1d10 + Fighter level Hit Points.
    | SecondWind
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
    /// Cleric 2, Channel Divinity: Turn Undead. The undead here that are hostile, each by a Wisdom save.
    | TurnUndead of undead: CharacterId list
    /// Paladin 3, Channel Divinity: Divine Sense, told by the story.
    | DivineSense
    /// Monk 2, a Focus Point: two Unarmed Strikes (the round runner plays them).
    | FlurryOfBlows
    /// Monk 2, a Focus Point: Disengage and Dodge (the round runner plays the Dodge).
    | PatientDefense
    /// Monk 2, a Focus Point: Disengage and Dash, told by the story (no grid).
    | StepOfTheWind
    /// Sorcerer 1: +1 spell save DC and Advantage on spell attacks, for a minute.
    | InnateSorcery
    /// Warlock 2: half the pact slots back, after a minute's rite.
    | MagicalCunning

type UseFeature = { User: CharacterId; Use: FeatureUse }

/// What a feature use rolled and did.
type FeatureOutcome =
    { Rolls: RollResult list
      Events: Event list }

/// The feature behind a use, and its cost from the pool.
let private featureOf (use': FeatureUse) =
    match use' with
    | FeatureUse.SecondWind -> Features.SecondWind, 1
    | FeatureUse.Rage -> Features.Rage, 1
    | FeatureUse.BardicInspiration _ -> Features.BardicInspiration, 1
    | FeatureUse.LayOnHands(_, amount) -> Features.LayOnHands, amount
    | FeatureUse.LayOnHandsCure _ -> Features.LayOnHands, 5
    | FeatureUse.DivineSpark _
    | FeatureUse.TurnUndead _
    | FeatureUse.DivineSense -> Features.ChannelDivinity, 1
    | FeatureUse.FlurryOfBlows
    | FeatureUse.PatientDefense
    | FeatureUse.StepOfTheWind -> Features.MonksFocus, 1
    | FeatureUse.InnateSorcery -> Features.InnateSorcery, 1
    | FeatureUse.MagicalCunning -> Features.MagicalCunning, 1

/// The Channel Divinity effects each class has at levels 1 to 3 (SRD 5.2.1).
let private channelFor (classKey: string option) (use': FeatureUse) =
    match use', classKey with
    | (FeatureUse.DivineSpark _ | FeatureUse.TurnUndead _), Some "cleric"
    | FeatureUse.DivineSense, Some "paladin" -> true
    | (FeatureUse.DivineSpark _ | FeatureUse.TurnUndead _ | FeatureUse.DivineSense), _ -> false
    | _ -> true

/// A Dodge that is more than an order: a monk's Patient Defense, or a won try to get out of the way (#547). It lasts until
/// their next turn, which is on the next round page: kept as a feature in effect (the round ends it when that turn begins;
/// the round after next and a minute are backstops).
let untilNextTurn (world: World) (combat: Combat) (effect: FeatureEffect) (who: CharacterId) =
    FeatureStarted(
        who,
        { Feature = effect
          Ends = Some(GameTime(World.minutes world.Clock + 1))
          EndsAfterRound = Some(combat.Round + 1) }
    )

let dodging (world: World) (combat: Combat) (who: CharacterId) = untilNextTurn world combat Dodging who

/// The Reaction of a hero who was hit by an attack roll in a fight (#610), one a round: Uncanny Dodge (Rogue 5, "an attacker
/// that you can see ... halve the attack's damage"), Deflect Attacks (Monk 3, "1d10 plus your Dexterity modifier and Monk
/// level" less Bludgeoning, Piercing or Slashing damage). The wounds that are left, and its event.
let reaction (rng: Rng) (world: World) (attacker: Character) (target: Character) (wounds: (int * DamageType) list) =
    let isPhysical damageType = List.contains damageType [ Bludgeoning; Piercing; Slashing ]

    let isReady feature =
        Sheet.hasFeature target feature
        && Sheet.canAct target
        && not (Active.has HalvedBlow target || Active.has TurnedBlow target)

    match world.Combat with
    | Some combat when isReady Features.UncannyDodge && Checks.seesAttacker target attacker && List.sumBy fst wounds > 1 ->
        wounds |> List.map (fun (amount, damageType) -> amount / 2, damageType),
        [ untilNextTurn world combat HalvedBlow target.Id ]
    | Some combat when isReady Features.DeflectAttacks && wounds |> List.exists (snd >> isPhysical) ->
        let _, less = Rng.roll rng (Dice.d 1 10 |> Dice.plus (Sheet.modifier target Dexterity + target.Level))

        wounds
        |> List.mapFold
            (fun less (amount, damageType) ->
                let taken = min less amount
                (amount - taken, damageType), less - taken)
            (max 0 less)
        |> fst,
        [ untilNextTurn world combat TurnedBlow target.Id ]
    | _ -> wounds, []

/// Use a class feature (SRD 5.2.1, levels 1 to 3). Refused unless the user can act, their class has the feature at
/// their level, its pool has the uses (or Hit Points, for Lay on Hands) left, and the target suits it (present, not
/// dead; another creature for Bardic Inspiration and Divine Spark). Then the use is spent and code rolls the effect.
/// A refused use draws no dice and changes nothing.
let useFeature (rng: Rng) (world: World) (request: UseFeature) : Checked<FeatureOutcome> =
    result {
        let! user = findCharacter world request.User
        let feature, asked = featureOf request.Use
        let pool = Features.poolName feature |> Option.defaultValue ""
        let left = user.Resources.TryFind pool |> Option.map _.Current |> Option.defaultValue 0

        let target =
            match request.Use with
            | FeatureUse.BardicInspiration id
            | FeatureUse.LayOnHands(id, _)
            | FeatureUse.LayOnHandsCure id
            | FeatureUse.DivineSpark(id, _) -> Some id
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

        // Lay on Hands spends only what it heals.
        let cost =
            match request.Use, targetCharacter with
            | FeatureUse.LayOnHands(_, amount), Some found -> min amount (found.Hp.Max - found.Hp.Current)
            | _ -> asked

        do!
            require
                [ asked > 0, "the amount must be positive"
                  cost > 0, $"""{targetCharacter |> Option.map _.Name |> Option.defaultValue user.Name} is not hurt"""
                  left >= cost,
                  (match request.Use with
                   | FeatureUse.LayOnHandsCure _ ->
                       $"{user.Name} has only {left} hit points of Lay on Hands left, and a cure takes {cost}"
                   | _ -> $"{user.Name} has only {left} {pool} left")
                  match request.Use, targetCharacter with
                  | FeatureUse.BardicInspiration _, Some found ->
                      found.Id <> user.Id, "it must be given to another creature"
                      found.Attitude <> Hostile, $"{found.Name} is a foe"

                      not (Active.has (Inspired(0, user.Id)) found),
                      "a creature can have only one Bardic Inspiration die at a time"
                      // "who can see or hear you": the Unconscious are "unaware of [their] surroundings" (#360).
                      not (found.Conditions.ContainsKey Unconscious), "an unconscious creature hears no inspiration"
                  | FeatureUse.DivineSpark _, Some found -> found.Id <> user.Id, "it must be given to another creature"
                  | FeatureUse.LayOnHandsCure _, Some found ->
                      found.Conditions.ContainsKey Poisoned, "only the Poisoned condition is cured"
                  | FeatureUse.SecondWind, _ -> user.Hp.Current < user.Hp.Max, $"{user.Name} is not hurt"
                  | FeatureUse.Rage, _ ->
                      not (Sheet.raging user)
                      && Sheet.bodyArmor world user
                         |> Option.forall (fun armor -> armor.Category <> Srd.ArmorCategory.Heavy),
                      $"{user.Name} cannot use {request.Use} now (already in effect, or in heavy armour)"
                  | FeatureUse.InnateSorcery, _ -> not (Active.has InnateSorcery user), "it is in effect already"
                  | _ -> () ]

        let spend = ResourceSet(user.Id, pool, left - cost)

        let unrolled events =
            { FeatureOutcome.Rolls = [ Unrolled user.Id ]
              Events = spend :: events }

        let only events =
            { FeatureOutcome.Rolls = []
              Events = spend :: events }

        let! outcome =
            match request.Use, targetCharacter with
            | FeatureUse.SecondWind, _ ->
                let dice = Dice.d 1 10 |> Dice.plus user.Level
                Ok(only (healRolled user dice (Rng.roll rng dice)))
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
                let count =
                    1
                    + (if user.Level >= 7 then 1 else 0)
                    + (if user.Level >= 13 then 1 else 0)
                    + (if user.Level >= 18 then 1 else 0)

                let dice = Dice.d count 8 |> Dice.plus (Sheet.modifier user Wisdom)
                let faces, rolled = Rng.roll rng dice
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

                    let told = diceKept (OfArea(user.Id, "Divine Spark")) [ Dice.kept dice faces ] hurt

                    Ok
                        { FeatureOutcome.Rolls = [ save ]
                          Events = spend :: hurt @ provoked world found @ told }
                else
                    Ok(only (healRolled found dice (faces, rolled)))
            // "each Undead of your choice within 30 feet of you makes a Wisdom saving throw. If the creature fails its save, it has
            // the Frightened and Incapacitated conditions for 1 minute." Sear Undead (Cleric 5): a d8 for each point of the
            // Wisdom modifier, one at least, to each that failed; that harm does not end the turning.
            | FeatureUse.TurnUndead(_ :: _ as undead), _ ->
                let dc = Sheet.spellSaveDc user |> Option.defaultValue 10

                let light = Dice.d (max 1 (Sheet.modifier user Wisdom)) 8
                let faces, seared = if user.Level >= 5 then Rng.roll rng light else [], 0

                let turn (rolls, events) id =
                    let now = Evolve.fold world events
                    let creature = now.Characters[id]
                    let save = Checks.checkDc rng now creature (SavingThrow Wisdom) dc Normal

                    let done' =
                        match save with
                        | Checked(_, _, _, _, false) ->
                            let hurt =
                                if seared > 0 then
                                    damageRolled rng now false creature seared Radiant $"{user.Name}'s holy light"
                                else
                                    []

                            let after = Evolve.fold now hurt

                            // The one roll is told once, whoever it burnt first.
                            let told =
                                if events |> List.exists _.IsDamageRolled then
                                    []
                                else
                                    diceKept (OfArea(user.Id, "holy light")) [ Dice.kept light faces ] hurt

                            hurt
                            @ told
                            @ if after.Characters[id].Life <> Alive then
                                  []
                              else
                                  [ for condition in [ Frightened; Incapacitated ] do
                                        yield! addCondition after after.Characters[id] condition (Some 1)
                                    FeatureStarted(id, ClassFeatures.lasting after Turned 1) ]
                        | _ -> []

                    rolls @ [ save ], events @ done'

                let rolls, events = undead |> List.fold turn ([], [ spend ])

                Ok
                    { FeatureOutcome.Rolls = rolls
                      Events = events }
            | FeatureUse.InnateSorcery, _ ->
                Ok(
                    only
                        [ FeatureStarted(
                              user.Id,
                              ClassFeatures.lasting world InnateSorcery (Spellcasting.readied world 1)
                          ) ]
                )
            // "you regain expended Pact Magic spell slots but no more than a number equal to half your maximum (round up)"
            | FeatureUse.MagicalCunning, _ ->
                match user.Resources.TryFind Spellcasting.pactPool with
                | Some slots when world.Combat.IsNone && slots.Current < slots.Max ->
                    let back = min slots.Max (slots.Current + (slots.Max + 1) / 2)
                    Ok(unrolled [ ResourceSet(user.Id, Spellcasting.pactPool, back) ])
                | Some _ when world.Combat.IsSome -> Error [ "it takes a quiet minute" ]
                | _ -> Error [ "every pact slot is there already" ]
            // Outside a fight there is nobody to dodge.
            | FeatureUse.PatientDefense, _ ->
                match world.Combat with
                | Some combat -> Ok(unrolled [ dodging world combat user.Id ])
                | None -> Ok(unrolled [])
            // Nobody that the sheets know as undead: the story tells what it does.
            | (FeatureUse.TurnUndead [] | FeatureUse.DivineSense | FeatureUse.FlurryOfBlows | FeatureUse.StepOfTheWind),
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
let sneakAttackRolled (rng: Rng) (world: World) (attacker: Character) (weapon: ItemId option) (roll: RollResult) =
    let none = 0, None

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
            let dice = ClassFeatures.sneakAttackDice attacker critical
            let faces, total = Rng.roll rng dice
            total, Some(Dice.keptFrom "Sneak Attack" dice faces)
        | _ -> none
    | _ -> none

/// `sneakAttackRolled` without the dice.
let sneakAttack rng world attacker weapon roll = fst (sneakAttackRolled rng world attacker weapon roll)

let private raisedBy (bonus: int) (roll: D20) =
    { roll with
        Modifier = roll.Modifier + bonus
        Total = roll.Total + bonus }

/// The d20 of a failed check with `bonus` added, and whether it now succeeds (an automatic failure stays failed).
let private boosted (world: World) (roll: RollResult) (bonus: int) =
    match roll with
    | Checked(actor, kind, dc, d20, false) ->
        let raised = raisedBy bonus d20

        let success =
            raised.Total >= dc
            && world.Characters.TryFind actor
               |> Option.exists (fun character -> not (Checks.autoFail character kind))

        Some(RollResult.Checked(actor, kind, dc, raised, success))
    | _ -> None

/// The number rolled on the Bardic Inspiration die `actor` holds, with the event that spends it.
let private inspiration (rng: Rng) (actor: Character) =
    Active.tryFind (Inspired(0, actor.Id)) actor
    |> Option.bind (fun held ->
        match held.Feature with
        | Inspired(sides, _) ->
            Some(snd (Rng.roll rng (Dice.d 1 sides)), FeatureEnded(actor.Id, held.Feature, "spent on a failed roll"))
        | _ -> None)

/// Bardic Inspiration spent: "when the creature fails a D20 Test, the creature can roll the Bardic Inspiration die and
/// add the number rolled to the d20". Code spends a held die on the first failed check or save (docs/rules-cuts.md).
/// Returns the new roll and the die's end; None, with no dice drawn, for a success or a roller holding no die.
let inspire (rng: Rng) (world: World) (roll: RollResult) =
    match roll with
    | Checked(actor, _, _, _, false) ->
        world.Characters.TryFind actor
        |> Option.bind (inspiration rng)
        |> Option.bind (fun (rolled, spent) ->
            boosted world roll rolled |> Option.map (fun raised -> raised, [ spent ]))
    | _ -> None

/// Bardic Inspiration in a contest (a shove, a grapple), whose actor's side is an ability check (#360): the actor's lost
/// contest rolls a held die and adds it, and must then beat the opponent. The die is spent either way. None, with no
/// dice drawn, when the contest was won, the actor holds no die, or the actor fails automatically.
let inspireContest (rng: Rng) (world: World) (kind: CheckKind) (contest: RollResult) =
    match contest with
    | Contested(actor, actorRoll, opponent, opposingRoll, false) ->
        world.Characters.TryFind actor
        |> Option.filter (fun character -> not (Checks.autoFail character kind))
        |> Option.bind (inspiration rng)
        |> Option.map (fun (rolled, spent) ->
            let raised = raisedBy rolled actorRoll
            Contested(actor, raised, opponent, opposingRoll, raised.Total > opposingRoll.Total), [ spent ])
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

                let raised = raisedBy rolled actorRoll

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
/// Code uses it when a Focus Point is spent (`Initiative.atInitiative`). No events, and no dice drawn, otherwise.
let uncannyMetabolism (rng: Rng) (world: World) (who: CharacterId) =
    match world.Characters.TryFind who with
    | Some monk when Sheet.hasFeature monk Features.UncannyMetabolism && Sheet.canAct monk ->
        match
            monk.Resources.TryFind Features.Pools.uncannyMetabolism, monk.Resources.TryFind Features.Pools.focusPoints
        with
        | Some uses, Some focus when uses.Current > 0 && focus.Current < focus.Max ->
            let dice = Dice.d 1 (Features.martialArtsDie monk.Level) |> Dice.plus monk.Level
            let rolled = Rng.roll rng dice

            [ ResourceSet(who, Features.Pools.uncannyMetabolism, uses.Current - 1)
              ResourceSet(who, Features.Pools.focusPoints, focus.Max)
              // The use is spent either way; at full HP nothing heals, so no Healed event tells of it.
              if monk.Hp.Current < monk.Hp.Max then
                  yield! healRolled monk dice rolled ]
        | _ -> []
    | _ -> []
