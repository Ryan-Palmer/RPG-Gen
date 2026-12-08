/// Dice mechanics: d20 tests (checks, saves, contests) and attacks, with conditions applied (SRD 5.2.1).
module RPGGen.Core.Checks

let private has (character: Character) condition = character.Conditions.ContainsKey condition

/// Exhaustion: each level subtracts 2 from every d20 test (SRD 5.2.1).
let private exhaustionPenalty (character: Character) = -2 * character.Exhaustion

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

/// Advantage sources from the roller's own conditions for an ability check or save.
let private checkSources (character: Character) (check: CheckKind) =
    [ if has character Poisoned || has character Frightened then
          match check with
          | SavingThrow _ -> ()
          | _ -> Disadvantage
      match check with
      | SavingThrow Dexterity when has character Restrained -> Disadvantage
      | _ -> () ]

/// Saves that fail automatically (Paralyzed, Petrified, Stunned, Unconscious: Strength and Dexterity saves).
let private autoFail (character: Character) =
    function
    | SavingThrow Strength
    | SavingThrow Dexterity ->
        [ Paralyzed; Petrified; Stunned; Unconscious ] |> List.exists (has character)
    | _ -> false

let test (rng: Rng) (character: Character) (check: CheckKind) (asked: Advantage) =
    let advantage = Rules.combine (asked :: checkSources character check)
    rollD20 rng advantage (Sheet.checkBonus character check + exhaustionPenalty character)

/// An ability check or save against a DC. Ability checks have no critical results (SRD).
let check (rng: Rng) (character: Character) (kind: CheckKind) (difficulty: Difficulty) (asked: Advantage) =
    let dc = Rules.dc difficulty
    let roll = test rng character kind asked
    let success = not (autoFail character kind) && roll.Total >= dc
    Checked(character.Id, kind, dc, roll, success)

/// Opposed checks: the higher total wins; a tie keeps things as they were, so the actor does not win.
let contest (rng: Rng) (actor: Character) (kind: CheckKind) (opponent: Character) (opposing: CheckKind) =
    let actorRoll = test rng actor kind Normal
    let opponentRoll = test rng opponent opposing Normal
    Contested(actor.Id, actorRoll, opponent.Id, opponentRoll, actorRoll.Total > opponentRoll.Total)

/// An attack roll and, on a hit, its damage. Natural 20 always hits and doubles the damage dice;
/// natural 1 always misses. Melee hits on a Paralyzed or Unconscious target are critical.
let attack (rng: Rng) (world: World) (attacker: Character) (target: Character) (weapon: ItemId option) =
    let line = Sheet.attackWith world attacker weapon

    let sources =
        [ if [ Blinded; Poisoned; Prone; Restrained; Frightened ] |> List.exists (has attacker) then
              Disadvantage
          if has attacker Invisible then Advantage
          if has target Invisible then Disadvantage
          if [ Blinded; Paralyzed; Restrained; Stunned; Unconscious; Petrified ] |> List.exists (has target) then
              Advantage
          if has target Prone then (if line.Ranged then Disadvantage else Advantage) ]

    let roll = rollD20 rng (Rules.combine sources) (line.ToHit + exhaustionPenalty attacker)
    let ac = target.ArmorClass
    let hit = roll.Kept <> 1 && (roll.Kept = 20 || roll.Total >= ac)

    let critical =
        hit
        && (roll.Kept = 20
            || (not line.Ranged && (has target Paralyzed || has target Unconscious)))

    let damage =
        if not hit then
            0
        else
            let dice = if critical then { line.Damage with Count = line.Damage.Count * 2 } else line.Damage
            max 1 (snd (Rng.roll rng dice))

    Attacked(attacker.Id, target.Id, line.Name, roll, ac, hit, critical, damage), line.DamageType
