/// One round's turns in initiative order (§6-§8).
module RPGGen.Core.Round

open RPGGen.Core.Initiative
open RPGGen.Core.CombatOrders
open RPGGen.Core.FoeAi

/// Why a combatant cannot take its turn.
let private lostTurn (character: Character) =
    match character.Life with
    | Dead -> "dead"
    | Down -> "down"
    | Alive ->
        [ Incapacitated; Paralyzed; Petrified; Stunned; Unconscious ]
        |> List.tryFind character.Conditions.ContainsKey
        |> Option.map (fun condition -> (string condition).ToLowerInvariant())
        |> Option.defaultValue "cannot act"

type private State =
    {
        Outcome: RoundOutcome
        /// Who is dodging now: from its own turn (an order, or a foe left with nobody to fight) to the start of its
        /// next, so a Dodge from last round lasts until the dodger's turn this round.
        Dodgers: Set<CharacterId>
        /// Who stood up from Prone at the start of their turn this round (#87): half their movement is spent.
        Stood: Set<CharacterId>
        /// The rulings' focused questions' answers for this round's orders (#181).
        Answers: RulingAnswers
        /// Whether foes play Multiattack, Pack Tactics and Undead Fortitude (#346: `StoryDifficulty.foesPressHome`).
        PressHome: bool
        /// The features that the combatant whose turn it is uses with their blows (#610), by key.
        WithBlow: Set<CharacterId * string>
        /// The story's difficulty, for the DCs that a round sets itself.
        Difficulty: StoryDifficulty option
    }

/// The state after these events, with no roll.
let private happen events (state: State) =
    { state with
        Outcome =
            { state.Outcome with
                World = Evolve.fold state.Outcome.World events
                Events = state.Outcome.Events @ events } }

let private add (state: State) roll events =
    // An attack uses up the edges it had (#398).
    let after = state |> happen (events @ Edges.spent state.Outcome.World roll)

    { after with
        Outcome =
            { after.Outcome with
                Rolls = after.Outcome.Rolls @ [ roll ] } }

/// The rolls made since then.
let private rollsSince (before: State) (state: State) = state.Outcome.Rolls |> List.skip before.Outcome.Rolls.Length

let private fallback (state: State) (id: CharacterId) =
    { state with
        Outcome =
            { state.Outcome with
                Fallbacks = state.Outcome.Fallbacks @ [ id ] } }

let private currentCombat (state: State) (start: Combat) = state.Outcome.World.Combat |> Option.defaultValue start

/// The foe's zone in an exchange between a party member and a foe (the party has none); Close for an NPC outside
/// the order (no zone rules apply to it).
let private zoneBetween (combat: Combat) (attacker: Combatant) (target: CharacterId) =
    (match attacker.Side with
     | FoeSide -> attacker.Zone
     | PartySide -> combatantOf combat target |> Option.bind _.Zone)
    |> Option.defaultValue Close

let private foeOf (attacker: Combatant) (target: CharacterId) =
    match attacker.Side with
    | FoeSide -> attacker.Id
    | PartySide -> target

/// Whether a Dodge protects this combatant now: "You lose these benefits if you have the Incapacitated condition or if
/// your Speed is 0" (SRD 5.2.1; #360).
let private dodges (state: State) (character: Character) =
    state.Dodgers.Contains character.Id && Sheet.canAct character && not (Sheet.held character)

/// The attack itself, once the target is settled: zones (melee moves in from Near; from Far the turn is spent
/// closing to Near), then the roll with Disadvantage for a dodging target or a ranged attack at Far (`Checks` adds a
/// ranged attack's Disadvantage with an enemy Close), and Advantage for Pack Tactics with another able foe Close (#346).
let private attackWithLine
    (start: Combat)
    (state: State)
    (attacker: Combatant)
    (targetId: CharacterId)
    (line: AttackProfile)
    (strikeWith: World -> Character -> Character -> (Advantage * string) list -> Result<RollResult * Event list, string>)
    =
    let world = state.Outcome.World
    let combat = currentCombat state start
    // The attacker as it stands now: an earlier turn this round may have moved it.
    let attacker = combatantOf combat attacker.Id |> Option.defaultValue attacker
    let actor = world.Characters[attacker.Id]
    let target = world.Characters[targetId]
    let zone = zoneBetween combat attacker targetId
    let foe = foeOf attacker targetId
    let inOrder = (combatantOf combat foe).IsSome

    let dodging = dodges state target && Checks.seesAttacker target actor

    let pack =
        state.PressHome
        && actor.StatBlock |> Srd.hasTrait Srd.PackTactics
        && standingOn world combat attacker.Side
           |> List.exists (fun ally ->
               ally.Id <> attacker.Id && ally.Zone = Some Close && Sheet.canAct world.Characters[ally.Id])

    let strike (state: State) moved sources =
        // The world once the attacker has moved in: Sneak Attack's "ally beside the target" reads the zone (#27).
        let world = Evolve.fold state.Outcome.World moved

        match strikeWith world world.Characters[attacker.Id] world.Characters[targetId] sources with
        | Error reason -> add state (Refused(attacker.Id, reason)) []
        | Ok(roll, events) -> add state roll (moved @ events)

    let sources =
        [ if dodging then
              Disadvantage, $"{target.Name} dodges"
          if line.Ranged && zone = Far then
              Disadvantage, "it is a long shot"
          if pack then
              Advantage, "the pack attacks together"
          if state.WithBlow.Contains(attacker.Id, "reckless-attack") then
              Advantage, "Reckless Attack"
          if state.WithBlow.Contains(attacker.Id, "steady-aim") then
              Advantage, "Steady Aim" ]

    match line.Ranged, zone with
    | false, Far when inOrder -> add state (Closed(attacker.Id, targetId, Near)) [ ZoneChanged(foe, Near) ]
    // Standing up spent half the movement (#87), so moving in from Near takes the rest of the turn: no strike.
    | false, Near when inOrder && state.Stood.Contains attacker.Id ->
        add state (Closed(attacker.Id, targetId, Close)) [ ZoneChanged(foe, Close) ]
    | false, Near when inOrder -> strike state [ ZoneChanged(foe, Close) ] sources
    | _ -> strike state [] sources

/// What the features used with a blow do once it is rolled (#610). Reckless Attack leaves the hero open until their next turn;
/// Steady Aim was for this one blow; Stunning Strike (Monk 5), on a hit with bare hands or a Monk weapon that leaves the foe
/// standing, spends a Focus Point: a Constitution save, or Stunned until the monk's next turn begins (`beginTurn`). After a
/// save the foe is open to the party's blows for the rest of the round.
let private afterBlow (rng: Rng) start (before: State) (attacker: Combatant) targetId weapon (state: State) =
    let uses key = state.WithBlow.Contains(attacker.Id, key)

    let without key state =
        { state with
            WithBlow = state.WithBlow.Remove(attacker.Id, key) }

    let isHit =
        rollsSince before state
        |> List.tryPick (function
            | Attacked(_, _, _, _, _, isHit, _, _) -> Some isHit
            | _ -> None)

    let world = state.Outcome.World
    let combat = currentCombat state start
    let actor = world.Characters[attacker.Id]

    match isHit with
    | None -> state
    | Some isHit ->
        let state = without "steady-aim" state

        let state =
            if uses "reckless-attack" && not (Active.has Reckless actor) then
                state |> happen [ UseFeature.untilNextTurn world combat Reckless actor.Id ]
            else
                state

        let focus =
            actor.Resources.TryFind Features.Pools.focusPoints |> Option.map _.Current |> Option.defaultValue 0

        if
            not (isHit && uses "stunning-strike" && focus > 0 && Sheet.isMonkBlow world weapon)
            || not (standing world targetId)
        then
            state
        else
            let target = world.Characters[targetId]
            let dc = 8 + Sheet.proficiency actor + Sheet.modifier actor Wisdom
            let save = Checks.checkDc rng world target (SavingThrow Constitution) dc Normal
            let spend = ResourceSet(actor.Id, Features.Pools.focusPoints, focus - 1)

            let events =
                match save with
                // An opening won before may last longer, and this one would replace it.
                | Checked(_, _, _, _, true) when
                    combat.Edges
                    |> Option.defaultValue []
                    |> List.exists (fun edge -> edge.On = targetId && edge.Kind = EdgeKind.Open)
                    ->
                    []
                | Checked(_, _, _, _, true) ->
                    [ EdgeWon
                          { On = targetId
                            Kind = EdgeKind.Open
                            By = actor.Id
                            EndsAfterRound = combat.Round } ]
                // One that something else has stunned already stays so for as long as that says.
                | _ when target.Conditions.ContainsKey Stunned -> []
                | _ ->
                    [ ConditionAdded(targetId, Stunned, None)
                      RoundTimerSet
                          { Who = targetId
                            Condition = Stunned
                            EndsAfterRound = combat.Round + 1 }
                      UseFeature.untilNextTurn world combat (Stunning targetId) actor.Id ]

            add (without "stunning-strike" state) save (spend :: events)

/// `attackWithLine` with a blow in hand or thrown (#540). `carried`: the spell that
/// lands with the blow, if any (#405).
let private attackCarrying
    sneak
    carried
    (rng: Rng)
    start
    (state: State)
    (attacker: Combatant)
    targetId
    (blow: Throws.Blow)
    =
    let world = state.Outcome.World

    let struck =
        attackWithLine
            start
            state
            attacker
            targetId
            (Throws.lineOf world world.Characters[attacker.Id] blow)
            (fun world actor target -> Mechanics.strikeFor sneak carried rng world actor target blow)

    (match carried, List.rev struck.Outcome.Rolls with
     | Some(spell, _), blow :: before ->
         let rolls, events = Mechanics.landSpell rng struck.Outcome.World spell blow

         { struck with
             Outcome =
                 { struck.Outcome with
                     World = Evolve.fold struck.Outcome.World events
                     Rolls = List.rev before @ rolls
                     Events = struck.Outcome.Events @ events } }
     | _ -> struck)
    |> afterBlow rng start state attacker targetId blow.Weapon

let private attackTarget rng start state attacker targetId weapon =
    attackCarrying true None rng start state attacker targetId (Throws.inHand weapon)

/// A foe's attacks on its turn (#346), all at one target: at Hard its whole Multiattack (`Sheet.turnAttacks`), else one.
/// The next is made only after an attack that left the target standing: a foe that spent the turn closing in has no
/// more, and nobody who fell is struck twice.
let private foeAttacks (rng: Rng) start (state: State) (attacker: Combatant) targetId weapon =
    let world = state.Outcome.World
    let actor = world.Characters[attacker.Id]

    let lines =
        if state.PressHome && weapon = None then
            Sheet.turnAttacks world actor
        else
            [ Sheet.attackWith world actor weapon ]

    lines
    |> List.fold
        (fun (state: State, goesOn) line ->
            if goesOn then
                let struck =
                    attackWithLine start state attacker targetId line (fun world actor target sources ->
                        let heavy = Mechanics.tooHeavy world actor weapon |> Option.toList
                        Ok(Mechanics.strikeLine rng world actor target line (sources @ heavy)))

                struck,
                struck.Outcome.Rolls |> List.tryLast |> Option.exists _.IsAttacked
                && standing struck.Outcome.World targetId
            else
                state, false)
        (state, true)
    |> fst

/// A foe with nobody to fight keeps on guard.
let private onGuard (state: State) (attacker: Combatant) =
    let state = fallback state attacker.Id

    { add state (Unrolled attacker.Id) [] with
        Dodgers = state.Dodgers.Add attacker.Id }

let private isWarded (world: World) id = Active.isUnder "sanctuary" world.Characters[id]

/// Sanctuary: "any creature who targets the warded creature with an attack roll ... must succeed on a Wisdom saving throw or
/// either choose a new target or lose the attack". One save for the whole turn, and none for a turn spent closing in. Whom the
/// foe strikes at: the target, else another who has no ward, else nobody.
let private pastWard (rng: Rng) start (attacker: Combatant) weapon (state: State) (targetId: CharacterId) =
    let world = state.Outcome.World
    let combat = currentCombat state start
    let actor = world.Characters[attacker.Id]
    let attacker = combatantOf combat attacker.Id |> Option.defaultValue attacker

    let isClosing =
        not (Sheet.attackWith world actor weapon).Ranged
        && (match zoneBetween combat attacker targetId with
            | Far -> true
            | Near -> state.Stood.Contains attacker.Id
            | Close -> false)

    let ward =
        Active.all world.Characters[targetId]
        |> List.tryPick (fun held ->
            match held.Feature with
            | Spelled("sanctuary", by) -> world.Characters.TryFind by |> Option.bind Sheet.spellSaveDc
            | _ -> None)

    match ward with
    | Some dc when not isClosing ->
        match Checks.checkDc rng world actor (SavingThrow Wisdom) dc Normal with
        | Checked(_, _, _, _, true) as held -> add state held [], Some targetId
        | falters -> add state falters [], foeTargetAmong (isWarded world >> not) world combat
    | _ -> state, Some targetId

/// A foe's breath (#407, docs/design/dragon-breath.md): it catches every hero standing, or from Far off the turn is spent
/// coming Near. The damage is rolled once, then a saving throw for each, half on a success; every die is the foe's.
let private breatheTurn (rng: Rng) (start: Combat) (state: State) (attacker: Combatant) (actor: Character) =
    let world = state.Outcome.World
    let combat = currentCombat state start
    let zone = combatantOf combat attacker.Id |> Option.bind _.Zone

    match Srd.breathOf actor.StatBlock, standingOn world combat PartySide with
    | None, _ -> add state (Refused(actor.Id, "it has no such breath")) []
    | _, [] -> onGuard state attacker
    | _, nearest :: _ when zone = Some Far ->
        add state (Closed(actor.Id, nearest.Id, Near)) [ ZoneChanged(actor.Id, Near) ]
    | Some breath, caught ->
        let faces, full = Rng.roll rng breath.Damage
        let breathed = OfArea(actor.Id, breath.Name), [ Dice.kept breath.Damage faces ]

        let spent =
            ResourceGranted(
                actor.Id,
                Srd.BreathPool,
                { Current = 0
                  Max = 1
                  Recharge = Never }
            )

        caught
        |> List.fold
            (fun (state: State, before) hero ->
                let world = Evolve.fold state.Outcome.World before
                let target = world.Characters[hero.Id]
                // A Dodge helps Dexterity saves only.
                let asked = if breath.Save = Dexterity && dodges state target then Advantage else Normal
                let roll = Checks.checkDc rng world target (SavingThrow breath.Save) breath.Dc asked

                let amount =
                    match roll with
                    | Checked(_, _, _, _, true) -> full / 2
                    | _ -> full

                let hurt =
                    Harm.damageRolled rng world false target amount breath.DamageType $"{actor.Name}'s {breath.Name}"

                // The one roll is told once, with the first it catches (`before` is empty after the first).
                let told = if List.isEmpty before then [] else Harm.diceKept (fst breathed) (snd breathed) hurt

                add state roll (before @ hurt @ told), [])
            (state, [ spent ])
        |> fst

/// What one round starts from, shared by its stages.
type private Plan =
    {
        DeathSaves: bool
        StreamOf: CharacterId -> Rng
        World: World
        Start: Combat
        Orders: PlannedAction list
        /// Who acts by code's default, for want of an order.
        Defaulted: Set<CharacterId>
        /// A combatant's action is their first order that is not a Bonus Action feature (#27).
        First: PlannedAction list
        StandingAtStart: Set<CharacterId>
        Leaving: Result<LocationId, string>
        Surrender: Result<unit, string>
    }

/// On the attacker's side: a companion for the guards of a spell or a feature. Of those outside the order, the player
/// characters are the party's.
let private allyOf combat (attacker: Combatant) (other: Character) =
    match combatantOf combat other.Id with
    | Some combatant -> combatant.Side = attacker.Side
    | None -> attacker.Side = PartySide && other.Kind = PlayerCharacter

let private isFoeFelledThisRound (plan: Plan) (state: State) target =
    plan.StandingAtStart.Contains target
    && isOn (currentCombat state plan.Start) FoeSide target
    && (not (standing state.Outcome.World target)
        || Spare.isKnockedOut state.Outcome.World target && not (Spare.isKnockedOut plan.World target))

/// A member's act at another foe, since theirs fell earlier this round.
let private atNextFoe (plan: Plan) (state: State) (attacker: Combatant) act =
    let state = fallback state attacker.Id

    match partyRetarget state.Outcome.World (currentCombat state plan.Start) with
    | Some other -> act state other
    | None -> add state (Skipped(attacker.Id, "no foe left standing")) []

/// The blow of a hero's Attack action, and those after it (Extra Attack at level 5, #600; Haste), each made only after a blow that
/// was rolled: at the same foe while it stands, else at one in reach (Close, or anywhere for a shot or a throw). A smite that the
/// first blow did not spend goes with the second.
let private heroBlows carried rng start (state: State) (attacker: Combatant) targetId (blow: Throws.Blow) =
    // An Action Surge's attack comes after another of the same turn.
    let isFirst =
        state.Outcome.Rolls
        |> List.exists (function
            | Attacked(who, _, _, _, _, _, _, _) -> who = attacker.Id
            | _ -> false)
        |> not

    /// `before`: the state before the last blow, the `struck`th, which was at `targetId`.
    let rec next struck (before: State) (after: State) targetId =
        let world = after.Outcome.World
        let actor = world.Characters[attacker.Id]

        if
            not (rollsSince before after |> List.exists _.IsAttacked)
            || not (Mechanics.hasNextBlow struck isFirst carried world actor blow)
        then
            after
        else
            let combat = currentCombat after start
            let isShot = (Throws.lineOf world actor blow).Ranged

            let target =
                if standing world targetId then
                    Some targetId
                else
                    nearestFoes world combat
                    |> List.tryFind (fun foe ->
                        not (isTurned world foe) && (isShot || zoneBetween combat attacker foe = Close))

            let done' = after.Outcome.Events |> List.skip state.Outcome.Events.Length
            let isSpent = done' |> List.exists _.IsResourceSet

            match target with
            | Some foe ->
                let maySneak = not (Mechanics.hasSneaked actor done')
                let carried = if isSpent then None else carried
                next (struck + 1) after (attackCarrying maySneak carried rng start after attacker foe blow) foe
            | None -> after

    next 1 state (attackCarrying true carried rng start state attacker targetId blow) targetId

let private attackTurn
    (rng: Rng)
    (plan: Plan)
    (state: State)
    (attacker: Combatant)
    (actor: Character)
    (order: PlannedAction)
    (targetId: CharacterId)
    weapon
    carried
    =
    let world = state.Outcome.World
    let start = plan.Start
    let combat = currentCombat state start

    match attacker.Side with
    | FoeSide ->
        // A foe strikes only a standing combatant on the other side, or a Cruel one a downed member (#107);
        // otherwise code picks its target.
        let valid =
            isOn combat PartySide targetId
            && (standing world targetId
                || temperamentOf world attacker.Id = Srd.Cruel
                   && fallen world combat |> List.exists (fun partyMember -> partyMember.Id = targetId))

        let aimed, turned =
            if valid then Some targetId, state else foeTarget world combat, fallback state attacker.Id

        match aimed with
        | None -> onGuard state attacker
        | Some aimed ->
            match pastWard rng start attacker weapon turned aimed with
            | state, Some target -> foeAttacks rng start state attacker target weapon
            | state, None ->
                let warded = World.characterName world aimed
                add state (Skipped(attacker.Id, $"the ward on {warded} turns it aside")) []
    | PartySide ->
        let blow = Throws.blowOf world order weapon

        if isFoeFelledThisRound plan state targetId then
            atNextFoe plan state attacker (fun state other -> heroBlows carried rng start state attacker other blow)
        else
            // The party's guards, as outside a fight (Mechanics.step), plus the side: never a party combatant.
            let refuse reason = add state (Refused(attacker.Id, reason)) []

            match world.Characters.TryFind targetId with
            | None -> refuse "no such target"
            | Some target when
                (target.Location <> actor.Location || target.Life = Dead)
                && not (Cues.namesSomeone target.Name (Id.character target.Id) order.Intent)
                ->
                refuse (AttackChoice.nobodyReason order.Intent)
            | Some target when target.Location <> actor.Location -> refuse $"{target.Name} is not here"
            | Some target when target.Life = Dead -> refuse $"{target.Name} is already dead"
            | Some target when target.Kind = PlayerCharacter || isOn combat PartySide targetId ->
                refuse $"{actor.Name} will not attack {target.Name}, a companion"
            | Some target when
                target.Attitude <> Hostile
                && not (Cues.namesSomeone target.Name (Id.character target.Id) order.Intent)
                ->
                refuse (AttackChoice.nobodyReason order.Intent)
            | Some _ -> heroBlows carried rng start state attacker targetId blow

/// Flurry of Blows in a fight (#27; SRD 5.2.1: 1 Focus Point, two Unarmed Strikes as a Bonus Action). The foe is
/// the one named if it still stands; one that fell this round, or none named, gives another (Close ones first).
/// The foe must be within a move (the round plays this after the member's action, which may have moved in): a
/// foe Far off, or Near for a member who spent the move standing up, is refused and no point is spent. Then the
/// point is spent and the strikes go through the round's attack rules (moving in from Near, a dodging foe); the
/// second is not thrown at a foe the first felled.
let private flurry
    (rng: Rng)
    (start: Combat)
    (state: State)
    (attacker: Combatant)
    (actor: Character)
    (entry: Features.Usable)
    (target: CharacterId option)
    =
    let world = state.Outcome.World
    let combat = currentCombat state start
    let refuse reason = add state (Refused(actor.Id, Mechanics.featureRefusal entry reason)) []
    let foeSide id = combatantOf combat id |> Option.exists (fun other -> other.Side <> attacker.Side)

    let aimed =
        match target with
        | Some id when foeSide id && standing world id && not (Spare.isKnockedOut world id) -> Ok id
        | Some id when not (foeSide id) -> Error "it is aimed at no foe in the fight"
        | _ when attacker.Side = PartySide ->
            match partyRetarget world combat with
            | Some other -> Ok other
            | None -> Error "no foe is left standing"
        | _ -> Error "it is aimed at no foe in the fight"

    let ready =
        aimed
        |> Result.bind (fun foe ->
            Mechanics.featureReady actor entry
            |> Result.bind (fun () ->
                let zone = zoneBetween combat attacker foe

                if zone = Far || (zone = Near && state.Stood.Contains attacker.Id) then
                    Error $"{world.Characters[foe].Name} is not within reach"
                else
                    UseFeature.useFeature
                        rng
                        world
                        { User = actor.Id
                          Use = UseFeature.FeatureUse.FlurryOfBlows }
                    |> Result.mapError (String.concat "; ")
                    |> Result.map (fun spent -> foe, spent.Events)))

    match ready with
    | Error reason -> refuse reason
    | Ok(foe, spent) ->
        let first = attackTarget rng start (happen spent state) attacker foe None

        if standing first.Outcome.World foe then attackTarget rng start first attacker foe None else first

/// A hero in hiding who did something to a foe, or cast a spell, is seen (`Edges.shown`). `before`: the state as the turn began.
let private revealed (attacker: Combatant) (order: PlannedAction) (before: State) (state: State) =
    if attacker.Side = PartySide then
        let answer = RulingAnswers.tryFind state.Answers order

        state |> happen (Edges.shown answer state.Outcome.World order (rollsSince before state))
    else
        state

/// A hero's own weapon, laid down, is in hand again before the blow made with it (#535).
let private takenUp (order: PlannedAction) (state: State) = state |> happen (Throws.takenUp state.Outcome.World order)

/// A weapon thrown lies on the ground (#535), but not when the blow with it, one of `orders`, was refused beside this act (#517).
/// `before`: the state as the turn began.
let private letGo (orders: PlannedAction list) (order: PlannedAction) (before: State) (state: State) =
    let isRefused id =
        not order.Kind.IsAttack
        && orders
           |> List.exists (fun other ->
               match other.Kind with
               // A blow planned with no weapon may still throw this one (#582).
               | Attack(_, weapon) ->
                   other.Actor = order.Actor && (Throws.blowOf state.Outcome.World other weapon).Weapon = Some id
               | _ -> false)

    match Throws.letGo state.Outcome.World order (rollsSince before state) with
    | ItemTransferred(id, _) :: _ when isRefused id -> state
    | events -> state |> happen events

/// A hero's won act gives its edge (#398), or the Dodge (#547), which `Dodging` carries to the next page. `before`: the state as the turn began.
let private edged (start: Combat) (attacker: Combatant) (order: PlannedAction) (before: State) (state: State) =
    match List.tryLast state.Outcome.Rolls with
    | Some roll when attacker.Side = PartySide ->
        let answer = RulingAnswers.tryFind state.Answers order
        let began = before.Outcome.World, currentCombat before start
        let events, demanded = Edges.won answer began (currentCombat state start) order roll
        let isDodging = events |> List.exists _.IsFeatureStarted
        let after = happen events state

        { after with
            Dodgers = if isDodging then after.Dodgers.Add attacker.Id else after.Dodgers
            Outcome =
                { after.Outcome with
                    Demanded = after.Outcome.Demanded @ Option.toList demanded } }
    | _ -> state

/// A contest on a turn: a shove or a hold moves in as a blow does. `opponentId` goes before the order's own.
let private contestTurn
    rng
    (plan: Plan)
    (state: State)
    (attacker: Combatant)
    (actor: Character)
    (order: PlannedAction)
    opponentId
    check
    opposing
    =
    let world = state.Outcome.World
    let start = plan.Start
    let answer = RulingAnswers.tryFind state.Answers order
    let refuse reason = add state (Refused(actor.Id, reason)) []

    match world.Characters.TryFind opponentId with
    | Some opponent when opponent.Location = actor.Location && opponent.Life = Alive ->
        // A dodger's Dexterity save has Advantage; every die of the turn comes from the actor's stream.
        let asked = if opposing = SavingThrow Dexterity && dodges state opponent then Advantage else Normal

        let contest moved =
            let roll, spent = Mechanics.rollContest rng world actor check opponent opposing asked
            add state roll (moved @ spent @ Rulings.contestWonWith answer world order.Intent check roll)

        // A shove or a grapple is made within 5 feet, so it moves in as a melee attack does (#360).
        let combat = currentCombat state start
        let attacker = combatantOf combat attacker.Id |> Option.defaultValue attacker
        let foe = foeOf attacker opponentId

        let zone =
            match check with
            | OfStrength when (combatantOf combat foe).IsSome -> zoneBetween combat attacker opponentId
            | _ -> Close

        match zone with
        | Far -> add state (Closed(actor.Id, opponentId, Near)) [ ZoneChanged(foe, Near) ]
        | Near when state.Stood.Contains actor.Id ->
            add state (Closed(actor.Id, opponentId, Close)) [ ZoneChanged(foe, Close) ]
        | Near -> contest [ ZoneChanged(foe, Close) ]
        | Close -> contest []
    // Hiding needs no opponent who is here (#456): with the one they hid from gone, a DC 15 check (#479).
    | _ when check = SkillCheck Stealth ->
        let dc = StoryDifficulty.biasDc state.Difficulty Medium
        let roll, inspired = Mechanics.rollCheck rng world actor check dc Normal
        add state roll inspired
    | _ -> refuse "the opponent is not here"

let private takeTurn (plan: Plan) (state: State) (attacker: Combatant) (order: PlannedAction) =
    let world = state.Outcome.World
    let start = plan.Start
    let actor = world.Characters[attacker.Id]
    let rng = plan.StreamOf attacker.Id
    let answer = RulingAnswers.tryFind state.Answers order
    let refuse reason = add state (Refused(actor.Id, reason)) []

    // The party does this as one at the round's end, or nobody does.
    let together (outcome: Result<'done', string>) =
        match outcome with
        | Ok _ -> add state (Unrolled actor.Id) []
        | Error reason -> refuse reason

    match order.Kind with
    // A flee spends the turn heading for the exit; the party leaves at the round's end (`leave`).
    | Flee _ -> together plan.Leaving
    // The party gives up together; the fight ends at the round's end (`closeFight`).
    | Yield _ -> together plan.Surrender
    // A Dodge starts on the dodger's turn and lasts until the start of its next (SRD 5.2.1).
    | Dodge _ ->
        { add state (Unrolled actor.Id) [] with
            Dodgers = state.Dodgers.Add actor.Id }
    | Breathe _ -> breatheTurn rng start state attacker actor
    // No act is shared in a fight (`Helping.joined` is for a page outside one).
    | Help _
    | NoRoll _ -> add state (Unrolled actor.Id) []
    | Impossible reason -> refuse reason
    | TakeRest _ -> refuse "there is no resting in a fight"
    | Check(reason, check, asked, advantage, against) ->
        // `Mechanics.biasDc` leaves a check against a thing to the roll, and in a fight's first round that is here (#582).
        let difficulty =
            if Obstacles.sticks world check against then
                StoryDifficulty.biasDc state.Difficulty asked
            else
                asked

        let roll, inspired = Mechanics.rollCheck rng world actor check difficulty advantage
        // A Medicine check can stabilise a dying companion (#26).
        // A Strength or Dexterity check frees a Grappled or Restrained actor (#138): the turn's action.
        add
            state
            roll
            (inspired
             @ Harm.stabiliseWith answer world actor (order.Intent + " " + reason) roll
             @ Clock.breakFree actor roll)
    // A shove at a foe who fell earlier this round goes to the next, as a blow and a spell do.
    | Contest(OfStrength as check, opponentId, opposing) when
        attacker.Side = PartySide && isFoeFelledThisRound plan state opponentId
        ->
        atNextFoe plan state attacker (fun state other ->
            contestTurn rng plan state attacker actor order other check opposing)
    | Contest(check, opponentId, opposing) -> contestTurn rng plan state attacker actor order opponentId check opposing
    | Attack(targetId, weapon) -> attackTurn rng plan state attacker actor order targetId weapon None
    // A class feature (#27): code's guards and `UseFeature.useFeature`, every die from the user's stream.
    | UseFeature(feature, target) ->
        match Features.tryUsable (Id.feature feature) with
        | Some entry when entry.Aim = Features.Foe -> flurry rng start state attacker actor entry target
        | _ ->
            let ally = allyOf (currentCombat state start) attacker

            let played (state: State) target =
                match Mechanics.useFeature rng world actor order.Intent ally feature target with
                | Error reason -> add state (Refused(actor.Id, reason)) []
                | Ok played ->
                    // The events with the first roll; a use always has one (`Mechanics.useFeature`).
                    let state =
                        played.Rolls
                        |> List.mapi (fun index roll -> roll, (if index = 0 then played.Events else []))
                        |> List.fold (fun state (roll, events) -> add state roll events) state

                    // Patient Defense is a Dodge from now on (`Dodging` carries it to the next page).
                    if Active.has Dodging state.Outcome.World.Characters[actor.Id] then
                        { state with
                            Dodgers = state.Dodgers.Add actor.Id }
                    else
                        state

            match target with
            // Divine Spark at a foe who fell earlier this round goes to the next, as an attack and a spell do (#582).
            | Some foe when feature = FeatureId "divine-spark" && isFoeFelledThisRound plan state foe ->
                atNextFoe plan state attacker (fun state other -> played state (Some other))
            | _ -> played state target
    // A spell that lands with a weapon's hit (#405) is an attack that carries it, with an attack's guards and zones.
    | Cast(SpellId(Spells.Carried carried), target :: _) when attacker.Side = PartySide ->
        match Mechanics.readySwing world actor order.Intent carried [] (Some target) with
        | Error reason -> refuse reason
        | Ok weapon -> attackTurn rng plan state attacker actor order target weapon (Some carried)
    // A cast (#119): code's guards and `CastSpell.cast`, every die from the caster's stream. §8.2's range to zone
    // is not built: a spell reaches any foe in the fight, and a touch spell does not move the caster in.
    | Cast(spell, targets) ->
        let ally = allyOf (currentCombat state start) attacker

        let cast state targets =
            let dodging = state.Dodgers |> Set.filter (fun id -> dodges state world.Characters[id])

            match Mechanics.castSpell dodging rng world actor order ally spell targets with
            | Error reason -> add state (Refused(actor.Id, reason)) []
            | Ok(rolls, events) ->
                // The events with the first roll; a cast always has one (`castSpell`).
                rolls
                |> List.mapi (fun index roll -> roll, (if index = 0 then events else []))
                |> List.fold (fun state (roll, events) -> add state roll events) state

        // A harmful spell drops the foes who fell earlier this round (#161) and goes on at those still standing;
        // if none is left it goes to another foe, as an attack does (`attackTurn`).
        let isFelled = isFoeFelledThisRound plan state

        match harmfulCast order.Kind, attacker.Side with
        | Some aimed, PartySide when aimed |> List.exists isFelled ->
            match aimed |> List.filter (isFelled >> not) with
            | [] -> atNextFoe plan state attacker (fun state other -> cast state [ other ])
            | left -> cast (fallback state attacker.Id) left
        | _ -> cast state targets

/// Whether the party yields this round (§3.2): Ok when every party member who can act has a Yield order.
let private yielding (world: World) (start: Combat) (first: PlannedAction list) =
    let yields =
        actors world start PartySide
        |> List.map (fun id -> first |> List.exists (fun order -> order.Actor = id && order.Kind.IsYield))

    if not yields.IsEmpty && List.forall id yields then Ok()
    elif List.exists id yields then Error "the party yields together"
    else Error "nobody yields"

/// The Monk's features that hold a Disengage of their own (their Focus Point is checked where they are offered).
let private freeDisengage (order: PlannedAction) =
    match usableOf order.Kind with
    | Some entry -> entry.Key = "patient-defense" || entry.Key = "step-of-the-wind"
    | None -> false

/// Whether this member leaves with no parting hit (#397, Ryan: "Yes, no parting hits"): one with no other act takes the
/// SRD's Disengage, and so does one whose act came to nothing on their turn (refused, or no foe left for it).
let private disengages (world: World) (orders: PlannedAction list) (turns: (CharacterId * RollResult list) list) id =
    let own = orders |> List.filter (fun order -> order.Actor = id)

    let cameToNothing =
        turns
        |> List.exists (fun (who, rolls) ->
            who = id && not rolls.IsEmpty && rolls |> List.forall (fun roll -> roll.IsRefused || roll.IsSkipped))

    not (own |> List.exists Leaving.takesAction)
    || cameToNothing
    || own |> List.exists freeDisengage
    // A rogue's Cunning Action (#610).
    || Sheet.hasFeature world.Characters[id] Features.CunningAction

/// The party leaves at the round's end, after every turn (§3.2). Each foe that was Close to the party when the
/// round began, and still is, and can act makes one opportunity attack as the party leaves its reach (#109, Ryan's call:
/// by the rules; pursuit is the DM's, not code's), on the weakest standing member who did something else than leave
/// (`disengages`). One who cannot act is carried, which provokes nobody. A foe that only closed in during
/// the round makes none (#397). If anyone is still standing, the party moves (the fallen are carried)
/// and the fight ends Fled, with XP for the foes already beaten (#360); if nobody is, or no foe is, the fight goes to
/// `close` (PartyFell, or Won with the party still here: there is nothing left to run from).
let private leave (streamOf: CharacterId -> Rng) (start: Combat) orders (state: State) (toward: LocationId) =
    let combat = currentCombat state start

    let closeAtStart id = combatantOf start id |> Option.exists (fun foe -> foe.Zone = Some Close)

    let attacked =
        standingOn state.Outcome.World combat FoeSide
        |> List.filter (fun foe ->
            foe.Zone = Some Close
            && closeAtStart foe.Id
            && state.Outcome.World.Characters.TryFind foe.Id
               |> Option.exists (fun character -> Sheet.canAct character && character.Attitude = Hostile))
        |> List.fold
            (fun (state: State) foe ->
                let world = state.Outcome.World

                let exposed id =
                    // No parting blow at one whom Sanctuary guards: there is no save for it (docs/rules-cuts.md).
                    Sheet.canAct world.Characters[id]
                    && not (isWarded world id)
                    && not (disengages world orders state.Outcome.Turns id)

                match foeTargetAmong exposed world (currentCombat state start) with
                | Some target -> attackTarget (streamOf foe.Id) start state foe target None
                | None -> state)
            state

    let world = attacked.Outcome.World

    let nobodyLeft side = standingOn world (currentCombat attacked start) side |> List.isEmpty

    if nobodyLeft PartySide || nobodyLeft FoeSide then
        attacked
    else
        // The fight's rounds reach the clock and its timers go with the party (#142).
        attacked
        |> happen (
            Road.gotAway world toward
            @ Clock.endFight world FightEnd.Fled
            @ Xp.endOfFight world (currentCombat attacked start)
        )

/// Whether this is code's own order for a hero to whom the player gave nothing to do.
let private isOwnedByCode (plan: Plan) (order: PlannedAction) =
    plan.Defaulted.Contains order.Actor
    && plan.Orders |> List.forall (fun other -> other.Actor <> order.Actor || other = order)

/// The foe whom a hero without an order does not shoot: the player wants them alive (#546), and only a melee blow can do that.
let private letsLive (plan: Plan) (state: State) (attacker: Combatant) (order: PlannedAction) =
    let world = state.Outcome.World

    if attacker.Side = PartySide && isOwnedByCode plan order && not (Spare.isMelee world order) then
        blowAt order.Kind
        |> Option.orElse (freeAttackAt world order)
        |> Option.filter (fun foe ->
            (Spare.wanted state.Answers).Contains foe
            && standing world foe
            && not (Spare.isKnockedOut world foe))
    else
        None

/// The foe a hero without an order holds their blow for (#584): another hero tells it to give up this round, so it may answer first (at the round's end,
/// `FoeAi.moraleWith`). Not once that act has failed, nor for a foe that would not answer (`FoeAi.mayGiveUp`), nor when the player gave the hero a Bonus Action. The order stays as it is, so
/// the blow is repeated in the next round.
let private holdsFor (plan: Plan) (state: State) (attacker: Combatant) (order: PlannedAction) =
    let world = state.Outcome.World

    let isTold foe =
        plan.First
        |> List.exists (fun other ->
            match RulingAnswers.tryFind state.Answers other with
            | Some(EdgeAnswer(told, GiveUp)) when told = foe && other.Actor <> attacker.Id ->
                state.Outcome.Demanded |> List.contains foe
                || not (state.Outcome.Turns |> List.exists (fun (who, _) -> who = other.Actor))
                   && world.Characters.TryFind other.Actor |> Option.exists Sheet.canAct
            | _ -> false)

    if attacker.Side = PartySide && isOwnedByCode plan order then
        blowAt order.Kind
        |> Option.orElse (freeAttackAt world order)
        |> Option.filter (fun foe -> isTold foe && FoeAi.mayGiveUp plan.Start world foe)
    else
        None

/// A Prone combatant who can act stands up first, as part of the turn (#87, `Mechanics.standUp`); standing costs
/// half its movement (`attackTarget`). A refused turn leaves it lying where it was.
let private turn (plan: Plan) (state: State) (attacker: Combatant) (order: PlannedAction) =
    let standing = Mechanics.standUp state.Outcome.World.Characters[attacker.Id] order.Kind

    let stood =
        if standing.IsEmpty then
            state
        else
            { happen standing state with
                Stood = state.Stood.Add attacker.Id }

    let taken =
        takeTurn plan (takenUp order stood) attacker order
        |> revealed attacker order stood
        |> edged plan.Start attacker order stood
        |> letGo plan.Orders order stood

    match List.tryLast taken.Outcome.Rolls with
    | Some(Refused(who, _) as refused) when not standing.IsEmpty && who = attacker.Id -> add state refused []
    | _ -> taken

let private stabilised (deathSaves: bool) (state: State) =
    if deathSaves then state else state |> happen (Harm.stabiliseDying state.Outcome.World)

let private emptyState (answers: RulingAnswers) (difficulty: StoryDifficulty option) (world: World) =
    { Outcome =
        { World = world
          Rolls = []
          Events = []
          Fallbacks = []
          Added = []
          Turns = []
          Taken = Map.empty
          Demanded = []
          Felled = [] }
      Dodgers = Set.empty
      Stood = Set.empty
      Answers = answers
      PressHome = StoryDifficulty.foesPressHome difficulty
      WithBlow = Set.empty
      Difficulty = difficulty }

/// The Bonus Action played beside a combatant's action.
let private bonusOf (orders: PlannedAction list) id =
    orders
    |> List.tryFind (fun order ->
        order.Actor = id && isBeside orders order && not (isFree order.Kind || isWithBlow order.Kind))

/// Flurry of Blows with no foe named strikes the foe of the member's attack.
let private aimFlurry (action: PlannedAction option) (order: PlannedAction) =
    match order.Kind, action |> Option.map _.Kind with
    | UseFeature(feature, None), Some(Attack(target, _)) ->
        { order with
            Kind = UseFeature(feature, Some target) }
    | _ -> order

let private strikes (order: PlannedAction) =
    usableOf order.Kind |> Option.exists (fun entry -> entry.Aim = Features.Foe)

/// Nobody is in the fight: every order is Refused.
let private refuseNoFight (orders: PlannedAction list) (state: State) =
    orders
    |> List.fold (fun state order -> add state (Refused(order.Actor, "there is no fight")) []) state
    |> _.Outcome

let private startPlan deathSaves streamOf (world: World) (start: Combat) defaulted (orders: PlannedAction list) =
    let leaving = fleeing world start orders

    // As the party leaves, a member's act comes before their leaving, whichever was written first (#397).
    let rank order = if leaving.IsError then 0 else Leaving.rank order

    let first =
        orders
        |> OneAct.withoutTalk world
        |> List.filter (fun order -> inOrder start order.Actor && not (isBeside orders order))
        |> List.sortBy rank
        |> List.distinctBy _.Actor

    { DeathSaves = deathSaves
      StreamOf = streamOf
      World = world
      Start = start
      Orders = orders
      Defaulted = Set.ofList defaulted
      First = first
      StandingAtStart = start.Order |> List.map _.Id |> List.filter (standing world) |> Set.ofList
      Leaving = leaving
      Surrender = yielding world start first }

/// The start of a turn ends the combatant's last Dodge, whether or not it can act now (a Patient Defense's too: its
/// `Dodging` ends here).
let private beginTurn (plan: Plan) (combatant: Combatant) (state: State) =
    let world = state.Outcome.World

    let ended =
        [ for held in world.Characters.TryFind combatant.Id |> Option.map Active.all |> Option.defaultValue [] do
              match held.Feature with
              | Stunning foe ->
                  if world.Characters[foe].Conditions.ContainsKey Stunned then
                      ConditionRemoved(foe, Stunned)
              | _ -> ()

              match held.Feature with
              | Dodging
              | HalvedBlow
              | TurnedBlow
              | Reckless
              | Stunning _ -> FeatureEnded(combatant.Id, held.Feature, "their next turn began")
              // "at the start of each of its turns" (#610).
              | Spelled("heroism", by) ->
                  match
                      world.Characters.TryFind by
                      |> Option.bind (fun caster ->
                          Sheet.casting caster |> Option.map (fun entry -> Sheet.modifier caster entry.Ability))
                  with
                  | Some amount -> yield! CastSpell.braced world.Characters[combatant.Id] amount
                  | None -> ()
              | Spelled _
              | Raging
              | Turned
              | Inspired _
              | InnateSorcery -> () ]

    { happen ended state with
        Dodgers = state.Dodgers.Remove combatant.Id }
    |> stabilised plan.DeathSaves

/// An order for a party member who could not act as the round began (a first round's exploration Interpreter can
/// give one, #115) is refused after their lost turn, with the reason from their state: the page records it
/// (Mechanics.hideFallen keeps it from the Resolver).
let private refuseFallen (plan: Plan) (combatant: Combatant) (state: State) =
    match
        plan.World.Characters.TryFind combatant.Id, plan.First |> List.exists (fun order -> order.Actor = combatant.Id)
    with
    | Some atStart, true when atStart.Kind = PlayerCharacter && not (Sheet.canAct atStart) ->
        add state (Refused(combatant.Id, Mechanics.fallenReason atStart)) []
    | _ -> state

/// What an order did, after the Undead Fortitude of whoever it felled (#346, at Hard): the state with those wounds told anew.
let private fortitude (rng: Rng) (before: State) (after: State) =
    if not after.PressHome then
        after
    else
        let events = after.Outcome.Events |> List.skip before.Outcome.Events.Length
        let told = Harm.fortitude rng before.Outcome.World (rollsSince before after) events

        { after with
            Outcome =
                { after.Outcome with
                    World = Evolve.fold before.Outcome.World told
                    Events = before.Outcome.Events @ told } }

/// What a hero's order did, with the foes it killed by a melee blow counted, and those that the player wants alive left so (#546).
let private sparing (plan: Plan) (order: PlannedAction) (before: State) (after: State) =
    let world = before.Outcome.World
    let events = after.Outcome.Events |> List.skip before.Outcome.Events.Length

    let killed =
        if List.contains order.Actor world.Party && (Spare.isMelee world order || isOwnedByCode plan order) then
            events
            |> List.choose (function
                | LifeChanged(who, Dead) when isOn (currentCombat before plan.Start) FoeSide who -> Some who
                | _ -> None)
        else
            []

    let wanted =
        if Spare.isMelee world order then
            killed |> List.filter (Spare.wanted after.Answers).Contains
        else
            []

    let told = wanted |> List.fold (fun events foe -> Spare.spared world foe events) events

    { after with
        Outcome =
            { after.Outcome with
                World = if wanted.IsEmpty then after.Outcome.World else Evolve.fold world told
                Events = before.Outcome.Events @ told
                // One who lay knocked out as the page began is not asked about again: the wish was granted.
                Felled =
                    after.Outcome.Felled
                    @ (killed |> List.filter (Spare.isKnockedOut plan.World >> not) |> List.map (fun foe -> order, foe)) } }

/// Whether an order can be the second act of an Action Surge beside this first one: a blow, or a try beside a blow.
let private isSecondAct (first: PlannedAction option) (order: PlannedAction) =
    match order.Kind with
    | Attack _ -> true
    | Check _
    | Contest _ -> first |> Option.exists _.Kind.IsAttack
    | _ -> false

/// A fighter's Action Surge (#600), after their action: the other act they were given, else the same blow again. It is spent
/// only when something came of it.
let private surge (plan: Plan) (combatant: Combatant) (action: PlannedAction option) (state: State) =
    let isTheirs (order: PlannedAction) = order.Actor = combatant.Id
    let world = state.Outcome.World
    let actor = world.Characters[combatant.Id]

    match plan.Orders |> List.tryFind (fun order -> isTheirs order && isSurge order.Kind) with
    | None -> state
    | Some asked ->
        let entry = (usableOf asked.Kind).Value
        let refuse reason = add state (Refused(actor.Id, Mechanics.featureRefusal entry reason)) []

        let second =
            plan.Orders
            |> List.tryFind (fun order -> isTheirs order && Some order <> action && isSecondAct action order)
            |> Option.orElse (action |> Option.filter _.Kind.IsAttack)

        // The one spear that the action threw lies on the ground.
        let isGone (order: PlannedAction) =
            match order.Kind with
            | Attack(_, weapon) ->
                (Throws.blowOf plan.World order weapon).Weapon
                |> Option.bind world.Lying.TryFind
                |> Option.exists _.IsThrown
            | _ -> false

        match Mechanics.featureReady actor entry, second with
        | Error reason, _ -> refuse reason
        | Ok(), Some order when isGone order -> refuse "the weapon is thrown already"
        | Ok(), None -> refuse "there is no second act for it"
        | Ok(), Some _ when (partyRetarget world (currentCombat state plan.Start)).IsNone ->
            refuse "no foe is left standing"
        | Ok(), Some order ->
            let after =
                turn plan state combatant order
                |> fortitude (plan.StreamOf combatant.Id) state
                |> sparing plan order state

            if rollsSince state after |> List.forall _.IsRefused then
                after
            else
                let pool = Features.Pools.actionSurge
                after |> happen [ ResourceSet(actor.Id, pool, actor.Resources[pool].Current - 1) ]

/// The features that a hero uses with this turn's blow (#610), each refused when it cannot be: no blow, none left, a blow that is
/// not made by Strength, or an aim taken on the move.
let private readied (plan: Plan) (combatant: Combatant) (action: PlannedAction option) (state: State) =
    let world = state.Outcome.World
    let actor = world.Characters[combatant.Id]

    let isWithFlurry =
        plan.Orders
        |> List.exists (fun order ->
            order.Actor = actor.Id
            && usableOf order.Kind |> Option.exists (fun entry -> entry.Key = "flurry-of-blows"))

    let blow =
        action
        |> Option.bind (fun order ->
            match order.Kind with
            | Attack(target, weapon) -> Some(target, Throws.blowOf world order weapon)
            | _ -> None)

    let problem (entry: Features.Usable) =
        match Mechanics.featureReady actor entry, entry.Feature, blow with
        | Error reason, _, _ -> Some reason
        | Ok(), Features.StunningStrike, None when isWithFlurry -> None
        | Ok(), _, None -> Some "there is no blow for it"
        | Ok(), Features.StunningStrike, Some(_, blow) when not (Sheet.isMonkBlow world blow.Weapon) ->
            Some "it needs a bare hand, or a simple or light melee weapon"
        | Ok(), Features.RecklessAttack, Some(_, blow) when
            blow.IsThrown || not (Sheet.strikesByStrength world actor blow.Weapon)
            ->
            Some "it needs a blow by Strength"
        | Ok(), Features.SteadyAim, Some(target, blow) when
            not (Throws.lineOf world actor blow).Ranged
            && zoneBetween (currentCombat state plan.Start) combatant target <> Close
            ->
            Some "there is no time to aim on the move"
        | _ -> None

    plan.Orders
    |> List.filter (fun order -> order.Actor = actor.Id && isWithBlow order.Kind)
    |> List.choose (fun order -> usableOf order.Kind)
    |> List.distinct
    |> List.fold
        (fun (state: State) entry ->
            match problem entry with
            | Some reason -> add state (Refused(actor.Id, Mechanics.featureRefusal entry reason)) []
            | None ->
                { state with
                    WithBlow = state.WithBlow.Add(actor.Id, entry.Key) })
        { state with WithBlow = Set.empty }

/// Martial Arts (Monk 1): "You can make an Unarmed Strike as a Bonus Action", after a turn's attack when nothing else took the
/// Bonus Action (#610): at the same foe while it stands, else at another who is Close.
let private freeHand
    (plan: Plan)
    (combatant: Combatant)
    (action: PlannedAction option)
    bonus
    (before: State)
    (state: State)
    =
    let world = state.Outcome.World
    let combat = currentCombat state plan.Start

    let struck =
        rollsSince before state
        |> List.tryPick (function
            | Attacked(who, target, _, _, _, _, _, _) when who = combatant.Id -> Some target
            | _ -> None)

    // One that was refused took no Bonus Action.
    let isBonusUsed =
        bonus
        |> Option.exists (fun (order: PlannedAction) ->
            let refusal =
                match order.Kind, usableOf order.Kind with
                | Cast(SpellId key, _), _ ->
                    let name = Spells.tryFind key |> Option.map _.Name |> Option.defaultValue key
                    $"no {name} is cast"
                | _, Some entry -> Mechanics.featureRefusal entry ""
                | _ -> "no "

            rollsSince before state
            |> List.exists (function
                | Refused(who, reason) -> who = combatant.Id && reason.StartsWith refusal
                | _ -> false)
            |> not)

    match action, struck with
    | Some({ Kind = Attack(_, weapon) } as order), Some target when
        not isBonusUsed
        && Sheet.martialArts world world.Characters[combatant.Id]
        && Sheet.isMonkBlow world weapon
        ->
        target :: nearestFoes world combat
        |> List.tryFind (fun foe ->
            standing world foe
            && not (isTurned world foe)
            // One that lies there spared is left alone (#546).
            && not (Spare.isKnockedOut world foe)
            && zoneBetween combat combatant foe = Close)
        |> Option.map (fun foe ->
            attackTarget (plan.StreamOf combatant.Id) plan.Start state combatant foe None
            |> fortitude (plan.StreamOf combatant.Id) state
            |> sparing plan { order with Kind = Attack(foe, None) } state)
        |> Option.defaultValue state
    | _ -> state

/// A combatant who can act plays its orders: a Bonus Action feature, then the action; Flurry of Blows after the
/// action, so its strikes land on the foe the action closed with (#27).
let private playOrders (plan: Plan) (combatant: Combatant) (state: State) =
    let bonus = bonusOf plan.Orders combatant.Id

    let action, state =
        let first = plan.First |> List.tryFind (fun order -> order.Actor = combatant.Id)

        // A smite is a Bonus Action too (#405): a feature that can be used now has taken it, so the blow is a plain one.
        let taken = bonus |> Option.filter (Mechanics.isUsable state.Outcome.World)

        match taken |> Option.bind (fun _ -> first |> Option.bind (Mechanics.plainBlow plan.World)) with
        | Some(spell, blow) when spell.CastingTime = Spells.BonusAction ->
            Some blow, add state (Refused(combatant.Id, $"no {spell.Name} is cast: one bonus action per round")) []
        | _ -> first, state

    // "You can expend only one spell slot to cast a spell in a turn": the act keeps it (#610).
    let bonus, state =
        let paid (order: PlannedAction) =
            match order.Kind with
            | Cast(SpellId key, _) ->
                Spells.tryFind key
                |> Option.filter (fun spell ->
                    spell.Level > 0 && (Mechanics.freeUse plan.World.Characters[combatant.Id] key).IsNone)
            | _ -> None

        match bonus |> Option.bind paid, action |> Option.bind paid with
        | Some spell, Some _ when Mechanics.isUsable state.Outcome.World action.Value ->
            None, add state (Refused(combatant.Id, $"no {spell.Name} is cast: one spell slot per turn")) []
        | _ -> bonus, state

    let state = readied plan combatant action state
    let after, before = bonus |> Option.toList |> List.partition strikes

    match before @ Option.toList action @ (after |> List.map (aimFlurry action)) with
    | [] when plan.World.Characters.TryFind combatant.Id |> Option.exists Sheet.canAct ->
        add state (Skipped(combatant.Id, "no order")) []
    | given ->
        // Healed or freed earlier this round, when nobody could give them an order: code's default (#360).
        let added =
            if given.IsEmpty then
                let toward = plan.Leaving |> Result.toOption

                defaultsToward toward state.Outcome.World (currentCombat state plan.Start) [] []
                |> fst
                |> List.filter (fun order -> order.Actor = combatant.Id)
            else
                []

        given @ added
        |> List.fold
            (fun state order ->
                // A Prone hero gets up all the same, as for the blow.
                let hold reason =
                    let up = Mechanics.standUp state.Outcome.World.Characters[combatant.Id] order.Kind
                    add state (Skipped(combatant.Id, reason)) up

                match holdsFor plan state combatant order with
                | Some foe -> hold $"holds the blow, to let {World.characterName state.Outcome.World foe} give up"
                | None ->
                    let struck =
                        turn plan state combatant order
                        |> fortitude (plan.StreamOf combatant.Id) state
                        |> sparing plan order state

                    // Only the shot that would kill is held: a wound helps to bring them down.
                    match letsLive plan state combatant order with
                    | Some foe when struck.Outcome.World.Characters[foe].Life = Dead ->
                        hold $"holds the shot, so that {World.characterName state.Outcome.World foe} lives"
                    | _ -> struck)
            { state with
                Outcome =
                    { state.Outcome with
                        Added = state.Outcome.Added @ added } }
        |> surge plan combatant action
        |> freeHand plan combatant action bonus state

/// The combatant's turn: a death save, a skip, or its orders.
let private actOnTurn (plan: Plan) (combatant: Combatant) (state: State) =
    match state.Outcome.World.Characters.TryFind combatant.Id with
    | None -> add state (Skipped(combatant.Id, "gone")) []
    // A downed party member's turn is a death save (#26), even if they fell this round.
    | Some character when DeathSaves.rolling character ->
        let roll, events = Harm.deathSave (plan.StreamOf combatant.Id) character
        add state roll events |> refuseFallen plan combatant
    | Some character when character.Kind = PlayerCharacter && character.Life = Down ->
        add state (Skipped(combatant.Id, "stable")) [] |> refuseFallen plan combatant
    | Some character when not (Sheet.canAct character) ->
        add state (Skipped(combatant.Id, lostTurn character)) [] |> refuseFallen plan combatant
    // The party's prisoner strikes nobody (docs/design/bound.md).
    | Some character when World.isBound state.Outcome.World character -> add state (Skipped(combatant.Id, "tied up")) []
    | Some _ ->
        match outOfFight state.Outcome.World combatant with
        | Some reason -> add state (Skipped(combatant.Id, reason)) []
        | None when plan.Surrender.IsOk && combatant.Side = FoeSide ->
            add state (Skipped(combatant.Id, "the party yields")) []
        | None -> playOrders plan combatant state

/// Anything past one action and one Bonus Action is refused, in the order given. A Flee beside another act is not an
/// extra as the party leaves: leaving is movement (#397). Nor are a few words before the act.
let private refuseExtras (plan: Plan) (combatant: Combatant) (state: State) =
    let played = plan.First |> List.tryFind (fun order -> order.Actor = combatant.Id)

    let _, _, extras =
        plan.Orders
        |> OneAct.withoutTalk plan.World
        |> List.filter (fun order ->
            order.Actor = combatant.Id && not (plan.Leaving.IsOk && order.Kind.IsFlee && played <> Some order))
        // The act that was played, first, so that it is not the one refused.
        |> List.sortBy (fun order -> if played = Some order then 0 else 1)
        |> List.fold
            (fun (bonusSeen, actionSeen, spare) order ->
                if isFree order.Kind then
                    bonusSeen, actionSeen, spare
                elif isBeside plan.Orders order then
                    true, actionSeen, (if bonusSeen then spare @ [ order, "one bonus action per round" ] else spare)
                else
                    let reason =
                        match order.Kind with
                        | Impossible why when plan.Leaving.IsOk || Leaving.tellsWhoStayed why -> why
                        | _ -> OneAction

                    bonusSeen, true, (if actionSeen then spare @ [ order, reason ] else spare))
            (false, false, [])

    // The act that an Action Surge played is no extra.
    let hasSurged =
        state.Outcome.Events
        |> List.exists (function
            | ResourceSet(who, pool, _) -> who = combatant.Id && pool = Features.Pools.actionSurge
            | _ -> false)

    let extras =
        match extras |> List.tryFindIndex (fst >> isSecondAct played) with
        | Some index when hasSurged -> List.removeAt index extras
        | _ -> extras

    extras |> List.fold (fun state (order, reason) -> add state (Refused(order.Actor, reason)) []) state

let private playCombatant (plan: Plan) (state: State) (combatant: Combatant) =
    let began = beginTurn plan combatant state
    let played = began |> actOnTurn plan combatant |> refuseExtras plan combatant

    let taken =
        { Began = began.Outcome.World
          Events = played.Outcome.Events |> List.skip began.Outcome.Events.Length }

    { played with
        Outcome =
            { played.Outcome with
                Turns = played.Outcome.Turns @ [ combatant.Id, rollsSince state played ]
                Taken = played.Outcome.Taken.Add(combatant.Id, taken) } }

/// Who is still protected by last round's Dodge as the round begins.
let private startingDodgers (dodging: Set<CharacterId>) (world: World) (start: Combat) =
    start.Order
    |> List.map _.Id
    |> List.filter (fun id -> dodging.Contains id || world.Characters.TryFind id |> Option.exists (Active.has Dodging))
    |> Set.ofList

/// Robbers who are paid go first (#531), before anybody's nerve is tried and before a won fight is closed. With no other foe
/// left that ends the fight, and the party goes too if it meant to.
let private payRobbers (plan: Plan) (played: State) =
    let paid = Ransom.paid plan.Leaving.IsOk played.Outcome.World
    let after = played |> happen paid
    let world = after.Outcome.World
    let fight = currentCombat after plan.Start

    if paid.IsEmpty || not (standingOn world fight FoeSide).IsEmpty then
        after
    else
        let moved =
            match plan.Leaving with
            | Ok toward -> Road.gotAway world toward
            | Error _ -> []

        after |> happen (moved @ Clock.endFight world FightEnd.BoughtOff @ Xp.endOfFight world fight)

/// Whoever fled or yielded ends the fight, or the party leaves, once every turn is played.
let private closeFight (plan: Plan) (turnsPlayed: State) =
    let played = payRobbers plan turnsPlayed

    match plan.Leaving, plan.Surrender with
    | _ when played.Outcome.World.Combat.IsNone -> played
    | Ok toward, _ -> leave plan.StreamOf plan.Start (plan.Orders @ played.Outcome.Added) played toward
    | _, Ok() ->
        played
        |> happen (
            Clock.endFight played.Outcome.World FightEnd.Surrendered
            @ Xp.endOfFight played.Outcome.World (currentCombat played plan.Start)
        )
    | Error _, Error _ -> played

let private refuseOutsiders (plan: Plan) (played: State) =
    plan.Orders
    |> List.filter (fun order -> not (inOrder plan.Start order.Actor))
    |> List.fold (fun state order -> add state (Refused(order.Actor, "not in the fight")) []) played

/// Play one round: every combatant in the order at the round's start takes its turn in initiative order, against
/// the world the turns before it left. A downed party member's turn is a death save (`Harm.deathSave`, from its
/// own stream; Skipped "stable" once stable), even if they fell earlier this round. Anyone else Down, Dead or
/// unable to act at their turn is Skipped; a party member who could not act as the round began has any order of
/// theirs Refused after it (#115). A combatant's
/// first order is its action; a second is Refused ("one action per round") after its turn; orders from anyone
/// outside the order are Refused at the end. A foe that yielded, or anyone not here, is Skipped. When the whole
/// party yields, the foes accept: their turns are Skipped and the round ends the fight Surrendered (XP for the foes already beaten, #360). Every die on a turn comes from the turn-taker's stream (`streamOf`;
/// `streams` in play, fixed rolls per id in tests). `dodging`: who dodged last round (`lastDodgers`), still
/// protected until their own turn. Round end is `endRound`.
/// The story's `difficulty` says whether foes play all their abilities (#346, `foesPressHome`), and whether there are
/// death saves (#154): without them (Gentle), anyone dying is made Stable before each
/// turn and at the round's end (`Harm.stabiliseDying`), so a downed party member's turn is Skipped "stable".
/// `defaulted`: those whose order is code's own (`holdsFor`).
let roundDefaulted
    (defaulted: CharacterId list)
    (answers: RulingAnswers)
    (difficulty: StoryDifficulty option)
    (streamOf: CharacterId -> Rng)
    (dodging: Set<CharacterId>)
    (world: World)
    (orders: PlannedAction list)
    =
    let empty = emptyState answers difficulty world
    let deathSaves = StoryDifficulty.rollsDeathSaves difficulty

    match world.Combat with
    | None -> refuseNoFight orders empty
    | Some start ->
        let plan = startPlan deathSaves streamOf world start defaulted orders

        start.Order
        |> List.fold
            (playCombatant plan)
            { empty with
                Dodgers = startingDodgers dodging world start }
        |> closeFight plan
        |> refuseOutsiders plan
        |> stabilised deathSaves
        |> _.Outcome

/// `roundDefaulted` when every order was given.
let roundAnswered answers difficulty streamOf dodging world orders =
    roundDefaulted [] answers difficulty streamOf dodging world orders

/// `roundAnswered` with no answers.
let roundWith difficulty streamOf dodging world orders =
    roundAnswered RulingAnswers.none difficulty streamOf dodging world orders

/// `roundWith` a story that has no difficulty.
let round streamOf dodging world orders = roundWith None streamOf dodging world orders

/// The timers that are up when `combat.Round` ends: those ending after this round or earlier (#103). For each,
/// the condition goes (if the character still has it and nothing else keeps it, `Clock.timerEnd`) and the timer is
/// cleared.
let private timerExpiries (world: World) (combat: Combat) =
    [ for timer in combat.Timers do
          if timer.EndsAfterRound <= combat.Round then
              yield! Clock.timerEnd world timer
              RoundTimerCleared(timer.Who, timer.Condition) ]

/// Concentration and class features started in the fight whose rounds are up when `combat.Round` ends. The clock
/// does not move during rounds, so their minute ends (`Clock.expiries`) cannot fire here.
let private durationExpiries (world: World) (combat: Combat) =
    let upBy (endsAfter: int option) = endsAfter |> Option.exists (fun round -> round <= combat.Round)

    let spells =
        world.Characters.Values
        |> Seq.toList
        |> List.filter (fun character -> character.Concentration |> Option.bind _.EndsAfterRound |> upBy)
        |> List.map (fun character -> character, "its duration ended")
        |> Spellcasting.endConcentrations world

    spells
    @ [ for character in world.Characters.Values do
            for held in Active.all character do
                if upBy held.EndsAfterRound then
                    FeatureEnded(character.Id, held.Feature, "its time ran out") ]

/// The round's end: timers, spells and features that are up expire, then the next page plays the next round.
/// Fight endings (ticket 6) join here.
let endRound (world: World) =
    match world.Combat with
    | Some combat ->
        let timers = timerExpiries world combat

        timers
        @ durationExpiries (Evolve.fold world timers) combat
        @ Edges.ending combat
        @ [ RoundBegan(combat.Round + 1) ]
    | None -> []
