/// Numbers derived from a character sheet (SRD rules). Pure; no dice.
module RPGGen.Core.Sheet

open System

let score (scores: AbilityScores) =
    function
    | Strength -> scores.Str
    | Dexterity -> scores.Dex
    | Constitution -> scores.Con
    | Intelligence -> scores.Int
    | Wisdom -> scores.Wis
    | Charisma -> scores.Cha

let modifier (character: Character) ability = Rules.modifier (score character.Abilities ability)

let proficiency (character: Character) = Rules.proficiencyBonus character.Level

/// Whether the character's class gives them a feature at their level (#27; Features.gained).
let hasFeature (character: Character) (feature: Features.Feature) = Features.has character.Class character.Level feature

/// Barbarian Rage in effect (#27).
let raging (character: Character) = Active.has Raging character

let skillBonus (character: Character) skill =
    let proficiencyPart =
        if character.Expertise.Contains skill then 2 * proficiency character
        elif character.SkillProficiencies.Contains skill then proficiency character
        // SRD 5.2.1 Jack of All Trades (Bard 2): "half your Proficiency Bonus (round down) to any ability check you
        // make that uses a skill proficiency you lack" (#27).
        elif hasFeature character Features.JackOfAllTrades then proficiency character / 2
        else 0

    modifier character (Rules.skillAbility skill) + proficiencyPart

let checkBonus (character: Character) =
    function
    | SkillCheck skill -> skillBonus character skill
    | AbilityCheck ability -> modifier character ability
    | SavingThrow ability ->
        modifier character ability
        + (if character.SaveProficiencies.Contains ability then proficiency character else 0)

/// The class's spellcasting (ability, slot table), if the character's class casts spells (SRD class tables).
let casting (character: Character) = character.Class |> Option.bind Spells.tryCasting

/// SRD 5.2.1 Spellcasting: "Spell attack bonus = spellcasting ability modifier + Proficiency Bonus". None for a
/// character whose class casts no spells.
let spellAttackBonus (character: Character) =
    casting character
    |> Option.map (fun entry -> modifier character entry.Ability + proficiency character)

/// SRD 5.2.1 Spellcasting: "Spell save DC = 8 + spellcasting ability modifier + Proficiency Bonus".
/// Innate Sorcery (Sorcerer 1, #27): "The spell save DC of your Sorcerer spells increases by 1."
let spellSaveDc (character: Character) =
    let innate = if Active.has InnateSorcery character then 1 else 0

    casting character
    |> Option.map (fun entry -> 8 + modifier character entry.Ability + proficiency character + innate)

/// Fixed hit points per level after the first (SRD: half the die plus one, plus Con), at least 1.
let hpPerLevel (character: Character) = max 1 (character.HitDie / 2 + 1 + modifier character Constitution)

let equippedItems (world: World) (character: Character) =
    character.Equipped
    |> Seq.choose world.Items.TryFind
    |> Seq.filter (fun item -> not (item.Tags.Contains "destroyed"))
    |> Seq.toList

/// What an item is for armour: a shield, body armour, or neither (with its SRD data).
let (|ShieldItem|BodyArmorItem|NotArmor|) (item: Item) =
    match item.Kind with
    | Armor key ->
        match Srd.tryArmor key with
        | Some armor when armor.Category = Srd.ArmorCategory.Shield -> ShieldItem armor
        | Some armor -> BodyArmorItem armor
        | None -> NotArmor
    | _ -> NotArmor

/// The body armour a character wears (not a shield; destroyed armour is not worn).
let bodyArmor (world: World) (character: Character) =
    equippedItems world character
    |> List.tryPick (function
        | BodyArmorItem armor -> Some armor
        | _ -> None)

/// SRD 5.2.1 Equipment, "Armor Training": a class's training covers the armour categories it lists. "A monster has
/// training with any armor in its stat block": a character with no class (an NPC sheet) is trained.
let armorTrained (character: Character) (armor: Srd.ArmorData) =
    match character.Class |> Option.bind Srd.tryClass with
    | None -> true
    | Some classData ->
        match classData.Armor, armor.Category with
        | Srd.AllArmorAndShields, _ -> true
        | Srd.LightMediumAndShields, (Srd.ArmorCategory.Light | Srd.ArmorCategory.Medium | Srd.ArmorCategory.Shield) ->
            true
        | Srd.LightAndShields, (Srd.ArmorCategory.Light | Srd.ArmorCategory.Shield) -> true
        | Srd.LightArmor, Srd.ArmorCategory.Light -> true
        | _ -> false

/// SRD 5.2.1 "Armor Training": "If you wear Light, Medium, or Heavy armor and lack training with it, you have
/// Disadvantage on any D20 Test that involves Strength or Dexterity" (and can't cast spells: Phase 5). #85.
let wearsUntrainedArmor (world: World) (character: Character) =
    bodyArmor world character |> Option.exists (armorTrained character >> not)

/// SRD 5.2.1 Armor table, Stealth column: "the wearer has Disadvantage on Dexterity (Stealth) checks". #85.
let armorHampersStealth (world: World) (character: Character) =
    bodyArmor world character |> Option.exists _.StealthDisadvantage

/// Armour Class from equipped armour and shield: unarmoured 10 + Dex, plus Con for a Barbarian (a shield allowed) or
/// Wis for a Monk (no shield) with Unarmored Defense (#27).
let armorClass (world: World) (character: Character) =
    let equipped = equippedItems world character
    let dexterity = modifier character Dexterity

    let hasShield =
        equipped
        |> List.exists (function
            | ShieldItem _ -> true
            | _ -> false)

    // SRD 5.2.1 Unarmored Defense: "your base Armor Class equals 10 plus your Dexterity and Constitution modifiers"
    // (Barbarian; "You can use a Shield and still gain this benefit"), "... Dexterity and Wisdom modifiers" (Monk,
    // "While you aren't wearing armor or wielding a Shield"). Never below the plain 10 + Dex.
    let unarmoredBonus =
        if not (hasFeature character Features.UnarmoredDefense) then 0
        elif character.Class = Some "monk" then (if hasShield then 0 else max 0 (modifier character Wisdom))
        else max 0 (modifier character Constitution)

    let body =
        bodyArmor world character
        // SRD: light armour adds the Dex modifier, medium adds it up to +2 (a penalty still counts), heavy adds
        // none at all, not even a penalty (#81).
        |> Option.map (fun armor ->
            match armor.Category, armor.DexCap with
            | Srd.ArmorCategory.Heavy, _ -> armor.BaseAc
            | _, Some cap -> armor.BaseAc + min dexterity cap
            | _, None -> armor.BaseAc + dexterity)
        |> Option.defaultValue (10 + dexterity + unarmoredBonus)

    // SRD 5.2.1 "Armor Training": without training a Shield gives no AC benefit (#93).
    let shield =
        if
            equipped
            |> List.exists (function
                | ShieldItem armor -> armorTrained character armor
                | _ -> false)
        then
            2
        else
            0

    body + shield

let private trained (character: Character) (weapon: Srd.WeaponData) =
    if not weapon.Martial then
        true
    else
        match character.Class |> Option.bind Srd.tryClass with
        | None -> character.Kind = NonPlayer // NPC sheets come from stat blocks with their own numbers
        | Some classData ->
            match classData.Weapons with
            | Srd.SimpleOnly -> false
            | Srd.SimpleAndMartial -> true
            | Srd.SimpleAndMartialWith properties ->
                properties |> List.exists (fun property -> weapon.Properties |> List.contains property)

/// SRD 5.2.1 Martial Arts (Monk 1): "Simple Melee weapons" and "Martial Melee weapons that have the Light property".
let monkWeapon (weapon: Srd.WeaponData) =
    not weapon.Ranged && (not weapon.Martial || weapon.Properties |> List.contains "light")

/// Martial Arts applies (#27): a Monk "unarmed or wielding only Monk weapons" and not "wearing armor or wielding a
/// Shield".
let martialArts (world: World) (character: Character) =
    hasFeature character Features.MartialArts
    && (bodyArmor world character).IsNone
    && not (
        equippedItems world character
        |> List.exists (function
            | ShieldItem _ -> true
            | _ -> false)
    )

/// Rage Damage (#27): "When you make an attack using Strength ... and deal damage", the bonus from the Barbarian
/// table, while the Rage lasts.
let rageDamage (character: Character) (ability: Ability) =
    if ability = Strength && raging character then Features.rageDamageAt character.Level else 0

/// The attack line a character uses with a weapon item (or unarmed / their stat block when None). A Monk's Martial
/// Arts and a raging Barbarian's Rage Damage are in the numbers (#27).
let attackWith (world: World) (character: Character) (weapon: ItemId option) : AttackProfile =
    // An animal of the party's bites, whatever it carries (#319).
    let weapon = if character.Kind = PlayerCharacter && World.isAnimal character then None else weapon

    let strength = modifier character Strength
    let monk = martialArts world character
    let martialDie = Dice.d 1 (Features.martialArtsDie character.Level)
    // Martial Arts, Dexterous Attacks: Dexterity in place of Strength for Unarmed Strikes and Monk weapons.
    let best = if modifier character Dexterity > strength then Dexterity else Strength

    let unarmed =
        let ability = if monk then best else Strength
        let abilityModifier = modifier character ability

        { Name = "Unarmed Strike"
          ToHit = abilityModifier + proficiency character
          Damage =
            (if monk then martialDie else Srd.unarmedDamage)
            |> Dice.plus (abilityModifier + rageDamage character ability)
          DamageType = Bludgeoning
          Ranged = false }

    let found = weapon |> Option.bind world.Items.TryFind
    // A destroyed item is only remains (#84): no weapon line, no improvised one, and not the stat block's line for it.
    let destroyed = found |> Option.exists (fun item -> item.Tags.Contains "destroyed")
    let held = found |> Option.filter (fun _ -> not destroyed)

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
              Damage = Dice.d 1 4 |> Dice.plus (strength + rageDamage character Strength)
              DamageType = Bludgeoning
              Ranged = false })

    match improvised, fromItem, character.Attacks with
    | _ when destroyed -> unarmed
    | Some profile, _, _ -> profile
    | None, Some weaponData, profiles ->
        // An NPC with a matching stat-block line uses the stat block's numbers.
        match profiles |> List.tryFind (fun profile -> profile.Name = weaponData.Name) with
        | Some profile -> profile
        | None ->
            let withMartialArts = monk && monkWeapon weaponData

            let ability =
                if weaponData.Ranged then Dexterity
                elif weaponData.Properties |> List.contains "finesse" || withMartialArts then best
                else Strength

            let abilityModifier = modifier character ability

            // Martial Arts Die: "roll 1d6 in place of the normal damage" of a Monk weapon, when that is better.
            let dice =
                if withMartialArts && Srd.average martialDie > Srd.average weaponData.Damage then
                    martialDie
                else
                    weaponData.Damage

            { Name = weaponData.Name
              ToHit = abilityModifier + (if trained character weaponData then proficiency character else 0)
              Damage = dice |> Dice.plus (abilityModifier + rageDamage character ability)
              DamageType = weaponData.DamageType
              Ranged = weaponData.Ranged }
    | None, None, first :: _ -> first
    | None, None, [] -> unarmed

/// Characters who can still act.
let canAct (character: Character) =
    character.Life = Alive
    && not (
        [ Incapacitated; Paralyzed; Petrified; Stunned; Unconscious ]
        |> List.exists character.Conditions.ContainsKey
    )

// ---------- Stat-block strikes (#97, docs/combat-rounds.md §6) ----------

/// A character's own attack line by name (a stat block's "Bite", "Scimitar"), ignoring case.
let attackLine (character: Character) (name: string) : AttackProfile option =
    character.Attacks
    |> List.tryFind (fun line -> String.Equals(line.Name, name, StringComparison.OrdinalIgnoreCase))

/// Whether a line can be used against a target in a zone: melee reaches Close, and from Near it first closes
/// the distance (§8.4); only a ranged line works at Far.
let usableAt (zone: Zone) (line: AttackProfile) =
    match zone with
    | Far -> line.Ranged
    | Close
    | Near -> true

/// The attacks one Strike makes.
type Strike =
    { Lines: AttackProfile list // in the order they are rolled; empty when nothing works at this zone
      Fallback: bool } // the foe had no usable line by the name asked for, so code chose one

/// What a foe's Strike with the line `name` rolls at `zone`. A name the foe lacks, or a line that cannot work at the
/// zone (melee at Far), falls back to its first line that does (and is flagged). A line that belongs to the stat
/// block's Multiattack makes the whole Multiattack: its lines in order, or `count` attacks with the chosen line.
let strike (character: Character) (zone: Zone) (name: string) : Strike =
    let wanted = attackLine character name |> Option.filter (usableAt zone)

    let chosen, fallback =
        match wanted with
        | Some line -> Some line, false
        | None -> character.Attacks |> List.tryFind (usableAt zone), true

    let multiattack = character.StatBlock |> Option.bind Srd.tryStatBlock |> Option.bind _.Multiattack

    let inMultiattack (line: AttackProfile) lines =
        lines
        |> List.exists (fun lineName -> String.Equals(lineName, line.Name, StringComparison.OrdinalIgnoreCase))

    match chosen, multiattack with
    | None, _ -> { Lines = []; Fallback = fallback }
    | Some line, Some(Srd.Sequence lines) when inMultiattack line lines ->
        { Lines = lines |> List.choose (attackLine character) |> List.filter (usableAt zone)
          Fallback = fallback }
    | Some line, Some(Srd.AnyOf(count, lines)) when inMultiattack line lines ->
        { Lines = List.replicate count line
          Fallback = fallback }
    | Some line, _ ->
        { Lines = [ line ]
          Fallback = fallback }
