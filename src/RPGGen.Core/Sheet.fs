/// Numbers derived from a character sheet (SRD rules). Pure; no dice.
module RPGGen.Core.Sheet

let score (a: AbilityScores) =
    function
    | Strength -> a.Str
    | Dexterity -> a.Dex
    | Constitution -> a.Con
    | Intelligence -> a.Int
    | Wisdom -> a.Wis
    | Charisma -> a.Cha

let modifier (c: Character) ability = Rules.modifier (score c.Abilities ability)

let proficiency (c: Character) = Rules.proficiencyBonus c.Level

let skillBonus (c: Character) skill =
    let pb =
        if c.Expertise.Contains skill then 2 * proficiency c
        elif c.SkillProficiencies.Contains skill then proficiency c
        else 0

    modifier c (Rules.skillAbility skill) + pb

let checkBonus (c: Character) =
    function
    | SkillCheck s -> skillBonus c s
    | AbilityCheck a -> modifier c a
    | SavingThrow a -> modifier c a + (if c.SaveProficiencies.Contains a then proficiency c else 0)

/// Fixed hit points per level after the first (SRD: half the die plus one, plus Con), at least 1.
let hpPerLevel (c: Character) = max 1 (c.HitDie / 2 + 1 + modifier c Constitution)

let equippedItems (w: World) (c: Character) =
    c.Equipped |> Seq.choose w.Items.TryFind |> Seq.filter (fun i -> not (i.Tags.Contains "destroyed")) |> Seq.toList

/// Armour Class from equipped armour and shield: unarmoured 10 + Dex.
let armorClass (w: World) (c: Character) =
    let worn =
        equippedItems w c
        |> List.choose (fun i ->
            match i.Kind with
            | Armor key -> Srd.tryArmor key
            | _ -> None)

    let dex = modifier c Dexterity

    let body =
        match worn |> List.tryFind (fun a -> a.Category <> Srd.ArmorCategory.Shield) with
        | None -> 10 + dex
        | Some a ->
            match a.DexCap with
            | None -> a.BaseAc + dex
            | Some cap -> a.BaseAc + min cap dex

    let shield = if worn |> List.exists (fun a -> a.Category = Srd.ArmorCategory.Shield) then 2 else 0
    body + shield

let private trained (c: Character) (weapon: Srd.WeaponData) =
    if not weapon.Martial then
        true
    else
        match c.Class |> Option.bind Srd.tryClass with
        | None -> c.Kind = NonPlayer // NPC sheets come from stat blocks with their own numbers
        | Some cls ->
            match cls.Weapons with
            | Srd.SimpleOnly -> false
            | Srd.SimpleAndMartial -> true
            | Srd.SimpleAndMartialWith props -> props |> List.exists (fun p -> weapon.Properties |> List.contains p)

/// The attack line a character uses with a weapon item (or unarmed / their stat block when None).
let attackWith (w: World) (c: Character) (weapon: ItemId option) : AttackProfile =
    let unarmed =
        { Name = "Unarmed Strike"
          ToHit = modifier c Strength + proficiency c
          Damage = Srd.unarmedDamage |> Dice.plus (modifier c Strength)
          DamageType = Bludgeoning
          Ranged = false }

    let fromItem =
        weapon
        |> Option.bind w.Items.TryFind
        |> Option.bind (fun i ->
            match i.Kind with
            | Weapon key -> Srd.tryWeapon key
            | _ -> None)

    // SRD 5.2.1 "Improvised Weapons": any other held object; no proficiency bonus, 1d4 damage.
    let improvised =
        weapon
        |> Option.bind w.Items.TryFind
        |> Option.filter (fun i -> not i.Kind.IsWeapon)
        |> Option.map (fun i ->
            { Name = i.Name
              ToHit = modifier c Strength
              Damage = Dice.d 1 4 |> Dice.plus (modifier c Strength)
              DamageType = Bludgeoning
              Ranged = false })

    match fromItem, c.Attacks with
    | _ when improvised.IsSome -> improvised.Value
    | Some wd, profiles ->
        // An NPC with a matching stat-block line uses the stat block's numbers.
        match profiles |> List.tryFind (fun p -> p.Name = wd.Name) with
        | Some p -> p
        | None ->
            let ability =
                if wd.Ranged then Dexterity
                elif wd.Properties |> List.contains "finesse" then
                    (if modifier c Dexterity > modifier c Strength then Dexterity else Strength)
                else Strength

            let m = modifier c ability

            { Name = wd.Name
              ToHit = m + (if trained c wd then proficiency c else 0)
              Damage = wd.Damage |> Dice.plus m
              DamageType = wd.DamageType
              Ranged = wd.Ranged }
    | None, first :: _ -> first
    | None, [] -> unarmed

/// Characters who can still act.
let canAct (c: Character) =
    c.Life = Alive
    && not (
        [ Incapacitated; Paralyzed; Petrified; Stunned; Unconscious ]
        |> List.exists c.Conditions.ContainsKey
    )
