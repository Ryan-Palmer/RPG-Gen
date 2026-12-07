/// Dice mechanics: d20 tests (checks, saves, contests) and attacks, with conditions applied (SRD 5.2.1).
module RPGGen.Core.Checks

let private has (c: Character) cond = c.Conditions.ContainsKey cond

/// Exhaustion: each level subtracts 2 from every d20 test (SRD 5.2.1).
let private exhaustionPenalty (c: Character) = -2 * c.Exhaustion

let rollD20 (rng: Rng) (adv: Advantage) (modifier: int) : D20 =
    let a = rng.Next 20

    let faces, kept =
        match adv with
        | Normal -> [ a ], a
        | Advantage ->
            let b = rng.Next 20
            [ a; b ], max a b
        | Disadvantage ->
            let b = rng.Next 20
            [ a; b ], min a b

    { Faces = faces
      Kept = kept
      Modifier = modifier
      Total = kept + modifier
      Advantage = adv }

/// Advantage sources from the roller's own conditions for an ability check or save.
let private checkSources (c: Character) (check: CheckKind) =
    [ if has c Poisoned || has c Frightened then
          match check with
          | SavingThrow _ -> ()
          | _ -> Disadvantage
      match check with
      | SavingThrow Dexterity when has c Restrained -> Disadvantage
      | _ -> () ]

/// Saves that fail automatically (Paralyzed, Petrified, Stunned, Unconscious: Strength and Dexterity saves).
let private autoFail (c: Character) =
    function
    | SavingThrow Strength
    | SavingThrow Dexterity ->
        [ Paralyzed; Petrified; Stunned; Unconscious ] |> List.exists (has c)
    | _ -> false

let test (rng: Rng) (c: Character) (check: CheckKind) (asked: Advantage) =
    let adv = Rules.combine (asked :: checkSources c check)
    rollD20 rng adv (Sheet.checkBonus c check + exhaustionPenalty c)

/// An ability check or save against a DC. Ability checks have no critical results (SRD).
let check (rng: Rng) (c: Character) (kind: CheckKind) (difficulty: Difficulty) (asked: Advantage) =
    let dc = Rules.dc difficulty
    let roll = test rng c kind asked
    let success = not (autoFail c kind) && roll.Total >= dc
    Checked(c.Id, kind, dc, roll, success)

/// Opposed checks: the higher total wins; a tie keeps things as they were, so the actor does not win.
let contest (rng: Rng) (actor: Character) (kind: CheckKind) (opponent: Character) (opposing: CheckKind) =
    let a = test rng actor kind Normal
    let b = test rng opponent opposing Normal
    Contested(actor.Id, a, opponent.Id, b, a.Total > b.Total)

/// An attack roll and, on a hit, its damage. Natural 20 always hits and doubles the damage dice;
/// natural 1 always misses. Melee hits on a Paralyzed or Unconscious target are critical.
let attack (rng: Rng) (w: World) (attacker: Character) (target: Character) (weapon: ItemId option) =
    let line = Sheet.attackWith w attacker weapon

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
