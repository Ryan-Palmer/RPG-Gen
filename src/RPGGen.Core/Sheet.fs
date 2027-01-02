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

/// The scores with `amount` added to one ability.
let increase (ability: Ability) (amount: int) (scores: AbilityScores) : AbilityScores =
    let on one = score scores one + (if one = ability then amount else 0)

    { Str = on Strength
      Dex = on Dexterity
      Con = on Constitution
      Int = on Intelligence
      Wis = on Wisdom
      Cha = on Charisma }

let modifier (character: Character) ability = Rules.modifier (score character.Abilities ability)

/// A hero's by level, a creature's by its stat block's Challenge Rating (#367).
let proficiency (character: Character) =
    match character.StatBlock |> Option.bind Srd.tryStatBlock with
    | Some block -> Srd.blockProficiency block
    | None -> Rules.proficiencyBonus character.Level

/// Whether the character's class gives them a feature at their level (#27; Features.gained).
let hasFeature (character: Character) (feature: Features.Feature) = Features.has character.Class character.Level feature

/// Barbarian Rage in effect (#27).
let raging (character: Character) = Active.has Raging character

/// One named number of a bonus, as the page tells how a roll was made (#666). A bonus is the sum of its terms.
type Term = { Name: string; Value: int }

let total (terms: Term list) = terms |> List.sumBy _.Value

/// An ability's modifier, a term even when it is nought: it is what the roll is made with.
let private abilityTerm (character: Character) (ability: Ability) : Term =
    { Name = string ability
      Value = modifier character ability }

/// A term that stands only when it adds or takes something.
let term (name: string) (value: int) : Term list = if value = 0 then [] else [ { Name = name; Value = value } ]

let private proficiencyTerm (character: Character) = term "Proficiency" (proficiency character)

let private skillTerms (character: Character) skill : Term list =
    let proficiencyPart =
        if character.Expertise.Contains skill then
            proficiencyTerm character @ term "Expertise (proficiency again)" (proficiency character)
        elif character.SkillProficiencies.Contains skill then
            proficiencyTerm character
        // SRD 5.2.1 Jack of All Trades (Bard 2): "half your Proficiency Bonus (round down) to any ability check you
        // make that uses a skill proficiency you lack" (#27).
        elif hasFeature character Features.JackOfAllTrades then
            term "Jack of All Trades (half proficiency)" (proficiency character / 2)
        else
            []

    abilityTerm character (Rules.skillAbility skill) :: proficiencyPart

let skillBonus (character: Character) skill = total (skillTerms character skill)

let checkTerms (character: Character) (check: CheckKind) : Term list =
    match check with
    | SkillCheck skill -> skillTerms character skill
    | AbilityCheck ability -> [ abilityTerm character ability ]
    | SavingThrow ability ->
        abilityTerm character ability
        :: (if character.SaveProficiencies.Contains ability then proficiencyTerm character else [])

let checkBonus (character: Character) (check: CheckKind) = total (checkTerms character check)

/// The Resource holding a Warlock's Pact Magic slots.
let pactPool = "pact-slots"

/// Whether a Resource holds spell slots.
let isSlotPool (name: string) = name = pactPool || name.StartsWith "spell-slots-"

/// The class's spellcasting (ability, slot table), if the character's class casts spells (SRD class tables).
let casting (character: Character) = character.Class |> Option.bind Spells.tryCasting

/// SRD 5.2.1 Spellcasting: "Spell attack bonus = spellcasting ability modifier + Proficiency Bonus". None for a
/// character whose class casts no spells.
let spellAttackTerms (character: Character) : Term list option =
    casting character
    |> Option.map (fun entry -> abilityTerm character entry.Ability :: proficiencyTerm character)

let spellAttackBonus (character: Character) = spellAttackTerms character |> Option.map total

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

/// Whether a blow with this is made by Strength (#610: Reckless Attack).
let strikesByStrength (world: World) (character: Character) (weapon: ItemId option) =
    match weapon |> Option.bind world.Items.TryFind |> Option.map _.Kind with
    | Some(Weapon key) ->
        match Srd.tryWeapon key with
        | Some data when data.Properties |> List.contains "finesse" ->
            modifier character Strength >= modifier character Dexterity
        | Some data -> not data.Ranged
        | None -> true
    | _ -> true

/// A blow with bare hands or a Monk weapon (#610: Stunning Strike).
let isMonkBlow (world: World) (weapon: ItemId option) =
    match weapon |> Option.bind world.Items.TryFind |> Option.map _.Kind with
    | None -> weapon.IsNone
    | Some(Weapon key) -> Srd.tryWeapon key |> Option.exists monkWeapon
    | Some _ -> false

let private wieldsShield (world: World) (character: Character) =
    equippedItems world character
    |> List.exists (function
        | ShieldItem _ -> true
        | _ -> false)

/// Martial Arts applies (#27): a Monk "unarmed or wielding only Monk weapons" and not "wearing armor or wielding a
/// Shield".
let martialArts (world: World) (character: Character) =
    hasFeature character Features.MartialArts
    && (bodyArmor world character).IsNone
    && not (wieldsShield world character)

/// Rage Damage (#27): "When you make an attack using Strength ... and deal damage", the bonus from the Barbarian
/// table, while the Rage lasts.
let rageDamage (character: Character) (ability: Ability) =
    if ability = Strength && raging character then Features.rageDamageAt character.Level else 0

/// Their weapons that are still whole, those in hand first.
let private wholeWeapons (world: World) (character: Character) =
    World.itemsHeldBy character.Id world
    |> List.filter (fun item -> item.Kind.IsWeapon && not (item.Tags.Contains "destroyed"))
    |> List.sortBy (fun item -> not (character.Equipped.Contains item.Id), item.Id)

/// The weapon of its stat block's gear that an attack line is struck with: "Scimitar", and the cultist's "Ritual Sickle"
/// is its sickle. None for a bite, a claw or a spell, which nobody can take away.
let gearOf (statBlock: Srd.StatBlock) (line: AttackProfile) : string option =
    statBlock.Gear
    |> List.tryFind (fun key ->
        Srd.tryWeapon key
        |> Option.exists (fun data -> line.Name.EndsWith(data.Name, StringComparison.OrdinalIgnoreCase)))

/// The attack lines a foe has left: not one whose weapon it no longer holds, or holds in pieces (#534).
let private linesLeft (world: World) (character: Character) : AttackProfile list =
    match character.StatBlock |> Option.bind Srd.tryStatBlock with
    | None -> character.Attacks
    | Some statBlock ->
        let kept = wholeWeapons world character |> List.map _.Kind

        character.Attacks
        |> List.filter (fun line ->
            gearOf statBlock line |> Option.forall (fun key -> kept |> List.contains (Weapon key)))

/// An attack line with the named numbers that its bonus to hit and its damage bonus are the sums of (#666).
type Strike =
    { Line: AttackProfile
      ToHit: Term list
      Damage: Term list }

/// A stat block's own line: its numbers are written there, not worked out here.
let statStrike (line: AttackProfile) : Strike =
    { Line = line
      ToHit =
        [ { Name = "Its attack bonus"
            Value = line.ToHit } ]
      Damage = term "Its damage bonus" line.Damage.Bonus }

let private madeStrike (name: string) toHit damage (dice: Dice) damageType ranged : Strike =
    { Line =
        { Name = name
          ToHit = total toHit
          Damage = dice |> Dice.plus (total damage)
          DamageType = damageType
          Ranged = ranged }
      ToHit = toHit
      Damage = damage }

let private lineWith (isThrown: bool) (world: World) (character: Character) (weapon: ItemId option) : Strike =
    // An animal of the party's bites, whatever it carries (#319).
    let weapon = if character.Kind = PlayerCharacter && World.isAnimal character then None else weapon

    let lines = linesLeft world character

    let weapon =
        if weapon.IsNone && lines.IsEmpty && not character.Attacks.IsEmpty then
            wholeWeapons world character |> List.tryHead |> Option.map _.Id
        else
            weapon

    let strength = modifier character Strength
    let monk = martialArts world character
    let martialDie = Dice.d 1 (Features.martialArtsDie character.Level)
    // Martial Arts, Dexterous Attacks: Dexterity in place of Strength for Unarmed Strikes and Monk weapons.
    let best = if modifier character Dexterity > strength then Dexterity else Strength

    let unarmed =
        let ability = if monk then best else Strength

        madeStrike
            "Unarmed Strike"
            (abilityTerm character ability :: proficiencyTerm character)
            (abilityTerm character ability :: term "Rage" (rageDamage character ability))
            (if monk then martialDie else Srd.unarmedDamage)
            Bludgeoning
            false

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

    let isMadeToThrow = fromItem |> Option.exists (fun data -> data.Properties |> List.contains "thrown")

    // SRD 5.2.1 "Improvised Weapons": any other held object, or a weapon without the Thrown property that is thrown (#540);
    // no proficiency bonus, 1d4 damage.
    let improvised =
        held
        |> Option.filter (fun item -> not item.Kind.IsWeapon || (isThrown && not isMadeToThrow))
        |> Option.map (fun item ->
            madeStrike
                item.Name
                [ abilityTerm character Strength ]
                (abilityTerm character Strength :: term "Rage" (rageDamage character Strength))
                (Dice.d 1 4)
                (fromItem |> Option.map _.DamageType |> Option.defaultValue Bludgeoning)
                false)

    // A commoner's one line has the name of the thing they took up, while they have it (#442).
    let ownThing =
        match character.FightsWith with
        | Some(OwnThing.Thing id) ->
            world.Items.TryFind id
            |> Option.filter (fun item -> item.Holder = HeldBy character.Id && not (item.Tags.Contains "destroyed"))
        | _ -> None

    let own (line: AttackProfile) =
        statStrike (
            match character.FightsWith, ownThing with
            | None, _ -> line
            | Some _, Some item ->
                { line with
                    Name = item.Name
                    DamageType = Arms.hurts item }
            | Some _, None -> { line with Name = "Bare Hands" }
        )

    match improvised, fromItem, lines with
    | _ when destroyed -> unarmed
    | _, _, first :: _ when ownThing.IsSome && ownThing = held -> own first
    | Some profile, _, _ -> profile
    | None, Some weaponData, profiles ->
        // An NPC with a matching stat-block line uses the stat block's numbers.
        match profiles |> List.tryFind (fun profile -> profile.Name = weaponData.Name) with
        | Some profile -> statStrike profile
        | None ->
            let withMartialArts = monk && monkWeapon weaponData

            let ability =
                // A Dart is Ranged and Finesse: the better of the two (#360).
                if weaponData.Properties |> List.contains "finesse" || withMartialArts then best
                elif weaponData.Ranged then Dexterity
                else Strength

            // Versatile: both hands on it when no Shield is in the way (#360), but never when it is thrown.
            let weaponDice =
                if isThrown || wieldsShield world character then
                    weaponData.Damage
                else
                    Srd.twoHandedDamage weaponData

            // Martial Arts Die: "roll 1d6 in place of the normal damage" of a Monk weapon, when that is better.
            let dice =
                if withMartialArts && Srd.average martialDie > Srd.average weaponDice then
                    martialDie
                else
                    weaponDice

            // SRD 5.2.1 "Damage Rolls": a weapon that rolls no dice (the Blowgun) adds no ability modifier (#360).
            let bonus = if dice.Count = 0 then [] else [ abilityTerm character ability ]

            madeStrike
                weaponData.Name
                (abilityTerm character ability
                 :: (if trained character weaponData then proficiencyTerm character else []))
                (bonus @ term "Rage" (rageDamage character ability))
                dice
                weaponData.DamageType
                weaponData.Ranged
    | None, None, first :: _ -> own first
    | None, None, [] -> unarmed

/// The attack line a character uses with a weapon item (or unarmed / their stat block when None). A foe who has lost the
/// weapon of its first line strikes with its next line, else with a weapon it came by, else unarmed (#534). A Monk's Martial
/// Arts and a raging Barbarian's Rage Damage are in the numbers (#27).
let attackWith (world: World) (character: Character) (weapon: ItemId option) : AttackProfile =
    (lineWith false world character weapon).Line

/// The line of this weapon when it is thrown (#540): a ranged attack, with the ability of a blow in reach (SRD 5.2.1, Thrown).
/// Its name says so, for the dice and the page.
let thrownWith (world: World) (character: Character) (weapon: ItemId) : AttackProfile =
    let line = (lineWith true world character (Some weapon)).Line

    { line with
        Name = $"thrown {line.Name}"
        Ranged = true }

/// `attackWith`, or `thrownWith` for a thrown blow, with the named numbers of its bonuses.
let strikeWith (isThrown: bool) (world: World) (character: Character) (weapon: ItemId option) : Strike =
    match weapon with
    | Some id when isThrown ->
        { lineWith true world character weapon with
            Line = thrownWith world character id }
    | _ -> lineWith false world character weapon

/// Magic Weapon: "+1 bonus to attack rolls and damage rolls".
let enchanted (weapon: ItemId option) (character: Character) (strike: Strike) : Strike =
    if weapon.IsSome && Active.isUnder "magic-weapon" character then
        let more = term "Magic Weapon" 1

        { Line =
            { strike.Line with
                ToHit = strike.Line.ToHit + total more
                Damage = Dice.plus (total more) strike.Line.Damage }
          ToHit = strike.ToHit @ more
          Damage = strike.Damage @ more }
    else
        strike

/// Who strikes when `ability` takes the place of the weapon's own (True Strike, #405): both abilities a blow may use are that one.
let guided (ability: Ability) (character: Character) =
    let score = score character.Abilities ability

    { character with
        Abilities =
            { character.Abilities with
                Str = score
                Dex = score } }

/// The conditions that stop a character acting, the heaviest first.
let incapacitating = World.incapacitating

/// SRD 5.2.1 Heavy: Disadvantage with a Heavy weapon for a Strength score under 13 (Melee) or a Dexterity score under
/// 13 (Ranged). Not for a stat block's own line, which has its numbers already (#360).
let heavyHampers (world: World) (character: Character) (weapon: ItemId option) =
    weapon
    |> Option.bind world.Items.TryFind
    |> Option.bind (fun item ->
        match item.Kind with
        | Weapon key -> Srd.tryWeapon key
        | _ -> None)
    |> Option.exists (fun data ->
        data.Properties |> List.contains "heavy"
        && not (character.Attacks |> List.exists (fun line -> line.Name = data.Name))
        && (if data.Ranged then character.Abilities.Dex else character.Abilities.Str) < 13)

/// Held where they are (Grappled, Restrained): Speed 0, so no standing up, no Dodge and no running away (#360).
let held (character: Character) =
    character.Conditions.ContainsKey Grappled || character.Conditions.ContainsKey Restrained

/// Characters who can still act.
let canAct (character: Character) =
    character.Life = Alive && not (incapacitating |> List.exists character.Conditions.ContainsKey)

// ---------- Stat-block strikes (#97, docs/combat-rounds.md §6) ----------

/// A character's own attack line by name (a stat block's "Bite", "Scimitar"), ignoring case.
let attackLine (character: Character) (name: string) : AttackProfile option =
    character.Attacks
    |> List.tryFind (fun line -> String.Equals(line.Name, name, StringComparison.OrdinalIgnoreCase))

/// The attacks a foe makes on its turn (#346): its stat block's whole Multiattack ("in any combination" is its first
/// line, `count` times), or its first line once.
let turnAttacks (world: World) (character: Character) : AttackProfile list =
    let first = attackWith world character None

    match character.StatBlock |> Option.bind Srd.tryStatBlock |> Option.bind _.Multiattack with
    | Some(Srd.Sequence lines) -> lines |> List.choose (attackLine character)
    | Some(Srd.AnyOf(count, _)) -> List.replicate count first
    | None -> [ first ]
