/// Dice mechanics: d20 tests (checks, saves, contests) and attacks, with conditions applied (SRD 5.2.1).
module RPGGen.Core.Checks

let private has (character: Character) condition = character.Conditions.ContainsKey condition

/// Exhaustion: each level subtracts 2 from every d20 test (SRD 5.2.1).
let exhaustionPenalty (character: Character) = -2 * character.Exhaustion

let rollD20 (rng: Rng) (advantage: Advantage) (modifier: int) : D20 =
    let first = rng.Next 20

    let faces, kept =
        match advantage with
        | Normal -> [ first ], first
        | Advantage ->
            let second = rng.Next 20
            [ first; second ], max first second
        | Disadvantage ->
            let second = rng.Next 20
            [ first; second ], min first second

    { Faces = faces
      Kept = kept
      Modifier = modifier
      Total = kept + modifier
      Advantage = advantage }

/// The ability a check or save uses.
let private abilityOf =
    function
    | SkillCheck skill -> Rules.skillAbility skill
    | AbilityCheck ability
    | SavingThrow ability -> ability

/// Advantage sources from the roller's own conditions and armour for an ability check or save.
let private checkSources (world: World) (character: Character) (check: CheckKind) =
    [ if has character Poisoned || has character Frightened then
          match check with
          | SavingThrow _ -> ()
          | _ -> Disadvantage
      match check with
      | SavingThrow Dexterity when has character Restrained -> Disadvantage
      | _ -> ()
      // Armour (#85): Stealth-hampering armour, and armour worn without training on Strength and Dexterity tests.
      if check = SkillCheck Stealth && Sheet.armorHampersStealth world character then
          Disadvantage
      if
          (abilityOf check = Strength || abilityOf check = Dexterity)
          && Sheet.wearsUntrainedArmor world character
      then
          Disadvantage
      // Class features (#27). Rage: "Advantage on Strength checks and Strength saving throws". Danger Sense (Barbarian
      // 2): "Advantage on Dexterity saving throws unless you have the Incapacitated condition".
      if abilityOf check = Strength && Sheet.raging character then
          Advantage
      if check = SavingThrow Dexterity && Active.isUnder "haste" character then
          Advantage
      if
          check = SavingThrow Dexterity
          && Sheet.hasFeature character Features.DangerSense
          && Sheet.canAct character
      then
          Advantage ]

/// Saves that fail automatically (Paralyzed, Petrified, Stunned, Unconscious: Strength and Dexterity saves).
let autoFail (character: Character) =
    function
    | SavingThrow Strength
    | SavingThrow Dexterity -> [ Paralyzed; Petrified; Stunned; Unconscious ] |> List.exists (has character)
    | _ -> false

/// The named numbers that a check or save adds to its die. Bless's and Guidance's d4 are rolled with it (`test`).
let rollTerms (character: Character) (check: CheckKind) : Sheet.Term list =
    // Pass without Trace: "a +10 bonus to Dexterity (Stealth) checks" (#610).
    let unseen =
        if check = SkillCheck Stealth && Active.isUnder "pass-without-trace" character then 10 else 0

    Sheet.checkTerms character check
    @ Sheet.term "Exhaustion" (exhaustionPenalty character)
    @ Sheet.term "Pass without Trace" unseen

/// What the character rolls a check or save with: the advantage once every source is in, and the modifier.
let rolledWith (world: World) (character: Character) (check: CheckKind) (asked: Advantage) =
    Rules.combine (asked :: checkSources world character check), Sheet.total (rollTerms character check)

/// The average total of that roll.
let average (world: World) (character: Character) (check: CheckKind) (asked: Advantage) =
    let advantage, modifier = rolledWith world character check asked

    let die =
        match advantage with
        | Normal -> 10.5
        | Advantage -> 13.825
        | Disadvantage -> 7.175

    die + float modifier

/// How a check is rolled, for the player, when it is not with one plain die: "with the lower of two dice".
let diceWords (world: World) (character: Character) (check: CheckKind) : string option =
    let dice =
        [ match fst (rolledWith world character check Normal) with
          | Normal -> ()
          | Advantage -> "with the higher of two dice"
          | Disadvantage -> "with the lower of two dice"
          if not check.IsSavingThrow && Active.isUnder "guidance" character then
              "with a d4 more for Guidance" ]

    if dice.IsEmpty then None else Some(Names.joinAnd dice)

/// The 1d4 that a spell adds to a roll (#610): Bless to attacks and saves, Guidance to ability checks.
let private blessing (rng: Rng) (spell: string) (character: Character) =
    if Active.isUnder spell character then snd (Rng.roll rng (Dice.d 1 4)) else 0

let test (rng: Rng) (world: World) (character: Character) (check: CheckKind) (asked: Advantage) =
    let advantage, modifier = rolledWith world character check asked
    let spell = if check.IsSavingThrow then "bless" else "guidance"
    rollD20 rng advantage (modifier + blessing rng spell character)

/// An ability check or save against a number (a spell save DC, a Concentration DC). Ability checks have no critical
/// results (SRD).
let checkDc (rng: Rng) (world: World) (character: Character) (kind: CheckKind) (dc: int) (asked: Advantage) =
    let roll = test rng world character kind asked
    let success = not (autoFail character kind) && roll.Total >= dc
    Checked(character.Id, kind, dc, roll, success)

/// An ability check or save against a DC from the ladder.
let check
    (rng: Rng)
    (world: World)
    (character: Character)
    (kind: CheckKind)
    (difficulty: Difficulty)
    (asked: Advantage)
    =
    checkDc rng world character kind (Rules.dc difficulty) asked

/// Opposed checks: the higher total wins; a tie keeps things as they were, so the actor does not win. A Strength or
/// Dexterity save that fails automatically (Paralyzed, Unconscious...) loses whatever the roll (#88); the SRD has no
/// automatic failure for ability checks, so those rolls stand.
/// `contest` with an asked advantage for the opponent's roll (a dodger's Dexterity save on a round page).
let contestWith
    (rng: Rng)
    (world: World)
    (actor: Character)
    (kind: CheckKind)
    (opponent: Character)
    (opposing: CheckKind)
    (opposingAsked: Advantage)
    =
    let actorRoll = test rng world actor kind Normal
    let opponentRoll = test rng world opponent opposing opposingAsked

    let wins =
        match autoFail actor kind, autoFail opponent opposing with
        | true, _ -> false
        | false, true -> true
        | false, false -> actorRoll.Total > opponentRoll.Total

    Contested(actor.Id, actorRoll, opponent.Id, opponentRoll, wins)

let contest (rng: Rng) (world: World) (actor: Character) (kind: CheckKind) (opponent: Character) (opposing: CheckKind) =
    contestWith rng world actor kind opponent opposing Normal

/// A Dodge hampers an attack roll only "if you can see the attacker" (SRD 5.2.1; #360).
let seesAttacker (dodger: Character) (attacker: Character) = not (has dodger Blinded) && not (has attacker Invisible)

/// Whether the attacker is within 5 feet of the target: always for a melee attack (it moves in first), and in a fight
/// for a ranged one when the foe of the two is Close (#360).
let private near (world: World) (attacker: Character) (target: Character) (ranged: bool) =
    not ranged
    || world.Combat
       |> Option.exists (fun combat ->
           combat.Order
           |> List.exists (fun combatant ->
               (combatant.Id = attacker.Id || combatant.Id = target.Id) && combatant.Zone = Some Close))

let private hasEdge (combat: Combat) (who: Character) kind =
    combat.Edges
    |> Option.defaultValue []
    |> List.exists (fun edge -> edge.On = who.Id && edge.Kind = kind)

/// SRD 5.2.1 "Ranged Attacks in Close Combat": a ranged attack, a spell's too, has Disadvantage "within 5 feet of an
/// enemy who can see you and doesn't have the Incapacitated condition". With zones: a Close enemy (#360).
let private crowded (world: World) (attacker: Character) =
    let hampers (combatant: Combatant) =
        world.Characters.TryFind combatant.Id
        |> Option.exists (fun enemy ->
            enemy.Location = attacker.Location
            && Sheet.canAct enemy
            && not (has enemy Blinded)
            && (combatant.Side = PartySide || enemy.Attitude = Hostile))

    match world.Combat with
    | Some combat when not (has attacker Invisible || hasEdge combat attacker EdgeKind.Hidden) ->
        match combat.Order |> List.tryFind (fun combatant -> combatant.Id = attacker.Id) with
        | Some shooter when shooter.Side = PartySide ->
            combat.Order
            |> List.exists (fun other -> other.Side = FoeSide && other.Zone = Some Close && hampers other)
        | Some shooter ->
            shooter.Zone = Some Close
            && combat.Order |> List.exists (fun other -> other.Side = PartySide && hampers other)
        | None -> false
    | _ -> false

/// What the edges won by the heroes' acts (#398) do to an attack: Open helps only the party's attacks.
let private edgeSources (world: World) (attacker: Character) (target: Character) =
    match world.Combat with
    | None -> []
    | Some combat ->
        [ if hasEdge combat target EdgeKind.Open && List.contains attacker.Id world.Party then
              Advantage, $"{target.Name} has an opening"
          if hasEdge combat attacker EdgeKind.Hidden then
              Advantage, "from hiding"
          if hasEdge combat attacker EdgeKind.Hindered || hasEdge combat attacker EdgeKind.Unbalanced then
              Disadvantage, $"{attacker.Name} is thrown off"
          if hasEdge combat target EdgeKind.Hidden then
              Disadvantage, $"{target.Name} is hidden" ]

/// Advantage sources of an attack that come from the two sheets (conditions, armour) and from who stands close.
/// `ranged` is whether the attack is a ranged one: a Prone target gives Advantage within 5 feet, Disadvantage beyond.
let private attackSources (world: World) (attacker: Character) (target: Character) (ranged: bool) =
    let state (who: Character) condition = $"{who.Name} is {(string condition).ToLowerInvariant()}"

    [ match [ Blinded; Poisoned; Prone; Restrained; Frightened ] |> List.tryFind (has attacker) with
      | Some condition -> Disadvantage, state attacker condition
      | None -> ()
      // Weapon and unarmed attacks use Strength or Dexterity: untrained armour hampers them all (#85).
      if Sheet.wearsUntrainedArmor world attacker then
          Disadvantage, $"{attacker.Name} is not trained in that armour"
      if has attacker Invisible then
          Advantage, state attacker Invisible
      if has target Invisible then
          Disadvantage, state target Invisible
      match [ Blinded; Paralyzed; Restrained; Stunned; Unconscious; Petrified ] |> List.tryFind (has target) with
      | Some condition -> Advantage, state target condition
      | None -> ()
      if Active.has Reckless target then
          Advantage, $"{target.Name} is reckless"
      if Active.isUnder "faerie-fire" target then
          Advantage, $"{target.Name} is lit by Faerie Fire"
      if has target Prone then
          if near world attacker target ranged then
              Advantage, state target Prone
          else
              Disadvantage, $"{target.Name} lies flat, and it is a shot"
      if ranged && crowded world attacker then
          Disadvantage, "an enemy is too close for a clear shot" ]

/// Armour Class with the spells at work on it (#610): Mage Armor makes the base "13 plus its Dexterity modifier" for one who
/// wears no armour, Shield of Faith and Haste add 2 each, and with Barkskin it is 17 at least.
let armorClass (world: World) (character: Character) =
    let own = character.ArmorClass

    let dressed =
        if Active.isUnder "mage-armor" character && (Sheet.bodyArmor world character).IsNone then
            max own (Sheet.armorClass world { character with Class = None } + 3)
        else
            own

    let guards = [ "shield-of-faith"; "haste" ] |> List.filter (fun spell -> Active.isUnder spell character)
    let guarded = dressed + 2 * guards.Length
    if Active.isUnder "barkskin" character then max 17 guarded else guarded

/// What sways an attack, each with its reason in plain words: `extra` comes from outside both sheets.
let private swayed world attacker target (line: AttackProfile) (extra: (Advantage * string) list) =
    attackSources world attacker target line.Ranged @ edgeSources world attacker target @ extra

/// Why the attack is rolled with two dice; None when it is rolled with one.
let whyTwoDice world attacker target line extra : string option =
    let sources = swayed world attacker target line extra

    match Rules.combine (List.map fst sources) with
    | Normal -> None
    | swayed -> sources |> List.filter (fst >> (=) swayed) |> List.map snd |> Names.joinAnd |> Some

/// An attack roll and, on a hit, its damage. Natural 20 always hits and doubles the damage dice;
/// natural 1 always misses. A hit from within 5 feet on a Paralyzed or Unconscious target is critical.
/// An attack with a given line (a weapon's, a stat block's, or a spell attack's, #24), with extra advantage sources
/// from outside both sheets (on a round page: a Dodge, a zone). With the damage dice, on a hit.
let attackRolled
    (rng: Rng)
    (world: World)
    (attacker: Character)
    (target: Character)
    (line: AttackProfile)
    (extra: (Advantage * string) list)
    =
    let sources = swayed world attacker target line extra |> List.map fst

    let blessed = blessing rng "bless" attacker
    let roll = rollD20 rng (Rules.combine sources) (line.ToHit + exhaustionPenalty attacker + blessed)
    let ac = armorClass world target
    let hit = roll.Kept <> 1 && (roll.Kept = 20 || roll.Total >= ac)

    let critical =
        hit
        && (roll.Kept = 20
            || (near world attacker target line.Ranged && (has target Paralyzed || has target Unconscious)))

    let damage, rolled =
        if not hit then
            0, None
        else
            let dice =
                if critical then
                    { line.Damage with
                        Count = line.Damage.Count * 2 }
                else
                    line.Damage
            // SRD 5.2.1 Damage Rolls: "it's possible to deal 0 damage but not negative damage" (#88).
            let faces, total = Rng.roll rng dice
            max 0 total, Some(Dice.kept dice faces)

    Attacked(attacker.Id, target.Id, line.Name, roll, ac, hit, critical, damage), line.DamageType, rolled

/// `attackRolled` without the dice.
let attackWithLine rng world attacker target line extra =
    let roll, damageType, _ = attackRolled rng world attacker target line extra
    roll, damageType
