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

/// What an item is for armour: a shield, body armour, or neither (with its SRD data).
let (|ShieldItem|BodyArmorItem|NotArmor|) (item: Item) =
    match item.Kind with
    | Armor key ->
        match Srd.tryArmor key with
        | Some armor when armor.Category = Srd.ArmorCategory.Shield -> ShieldItem armor
        | Some armor -> BodyArmorItem armor
        | None -> NotArmor
    | _ -> NotArmor

/// Armour Class from equipped armour and shield: unarmoured 10 + Dex.
let armorClass (world: World) (character: Character) =
    let equipped = equippedItems world character
    let dexterity = modifier character Dexterity

    let body =
        equipped
        |> List.tryPick (function
            | BodyArmorItem armor -> Some armor
            | _ -> None)
        |> Option.map (fun armor -> armor.BaseAc + (armor.DexCap |> Option.map (min dexterity) |> Option.defaultValue dexterity))
        |> Option.defaultValue (10 + dexterity)

    let shield =
        if equipped |> List.exists (function ShieldItem _ -> true | _ -> false) then 2 else 0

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
let attackWith (world: World) (character: Character) (weapon: ItemId option) : AttackProfile =
    let strength = modifier character Strength

    let unarmed =
        { Name = "Unarmed Strike"
          ToHit = strength + proficiency character
          Damage = Srd.unarmedDamage |> Dice.plus strength
          DamageType = Bludgeoning
          Ranged = false }

    let held = weapon |> Option.bind world.Items.TryFind

    let fromItem =
        held
        |> Option.bind (fun item ->
            match item.Kind with
            | Weapon key -> Srd.tryWeapon key
            | _ -> None)

    // SRD 5.2.1 "Improvised Weapons": any other held object; no proficiency bonus, 1d4 damage.
    let improvised =
        held
        |> Option.filter (fun item -> not item.Kind.IsWeapon)
        |> Option.map (fun item ->
            { Name = item.Name
              ToHit = strength
              Damage = Dice.d 1 4 |> Dice.plus strength
              DamageType = Bludgeoning
              Ranged = false })

    match improvised, fromItem, character.Attacks with
    | Some profile, _, _ -> profile
    | None, Some weaponData, profiles ->
        // An NPC with a matching stat-block line uses the stat block's numbers.
        match profiles |> List.tryFind (fun profile -> profile.Name = weaponData.Name) with
        | Some profile -> profile
        | None ->
            let ability =
                if weaponData.Ranged then Dexterity
                elif weaponData.Properties |> List.contains "finesse" then
                    (if modifier character Dexterity > strength then Dexterity else Strength)
                else Strength

            let abilityModifier = modifier character ability

            { Name = weaponData.Name
              ToHit = abilityModifier + (if trained character weaponData then proficiency character else 0)
              Damage = weaponData.Damage |> Dice.plus abilityModifier
              DamageType = weaponData.DamageType
              Ranged = weaponData.Ranged }
    | None, None, first :: _ -> first
    | None, None, [] -> unarmed

/// Characters who can still act.
let canAct (c: Character) =
    c.Life = Alive
    && not (
        [ Incapacitated; Paralyzed; Petrified; Stunned; Unconscious ]
        |> List.exists c.Conditions.ContainsKey
    )
