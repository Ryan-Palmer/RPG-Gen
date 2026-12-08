namespace RPGGen.Core

/// D&D 5e (SRD 5.2.1, CC-BY-4.0) vocabulary. Numbers live in Srd.fs.

type Ability =
    | Strength
    | Dexterity
    | Constitution
    | Intelligence
    | Wisdom
    | Charisma

type Skill =
    | Acrobatics
    | AnimalHandling
    | Arcana
    | Athletics
    | Deception
    | History
    | Insight
    | Intimidation
    | Investigation
    | Medicine
    | Nature
    | Perception
    | Performance
    | Persuasion
    | Religion
    | SleightOfHand
    | Stealth
    | Survival

/// SRD conditions. Exhaustion is a level on the character, not a member here.
type Condition =
    | Blinded
    | Charmed
    | Deafened
    | Frightened
    | Grappled
    | Incapacitated
    | Invisible
    | Paralyzed
    | Petrified
    | Poisoned
    | Prone
    | Restrained
    | Stunned
    | Unconscious

/// The SRD's typical difficulty classes. The model picks from this ladder, never a free number.
type Difficulty =
    | VeryEasy
    | Easy
    | Medium
    | Hard
    | VeryHard
    | NearlyImpossible

type Advantage =
    | Normal
    | Advantage
    | Disadvantage

/// An NPC's attitude toward the party (SRD social interaction). The case order is the order of the schema's enum,
/// and Gemma leans to the first option: with Hostile first, people met in talk were created Hostile (8 Dec,
/// Old Tam). Indifferent, the SRD's default for a stranger, comes first.
type Attitude =
    | Indifferent
    | Friendly
    | Hostile

type RestKind =
    | ShortRest
    | LongRest

/// When a pool refills.
type Recharge =
    | OnShortRest
    | OnLongRest
    | Never

/// Spell slots and class pools (Rage, Ki/Focus, Bardic Inspiration...) are all Resources.
type Resource = { Current: int; Max: int; Recharge: Recharge }

/// How bad a hazard is, as the SRD grades traps. Code scales the dice by level band (Srd.hazardDamage).
type Severity =
    | Nuisance
    | Deadly

/// The size of an XP award, as an encounter difficulty (SRD "XP Budget per Character"); code looks up the number.
type XpAward =
    | Low
    | Moderate
    | High

/// Healing the model may grant outside rests; code rolls the dice (SRD potions: 2d4+2, 4d4+4).
type HealSize =
    | Light
    | Greater
    | Full

type DamageType =
    | Acid
    | Bludgeoning
    | Cold
    | Fire
    | Force
    | Lightning
    | Necrotic
    | Piercing
    | Poison
    | Psychic
    | Radiant
    | Slashing
    | Thunder

module Rules =
    let modifier (score: int) = int (floor (float (score - 10) / 2.0))

    let proficiencyBonus (level: int) = 2 + (max 1 level - 1) / 4

    let dc =
        function
        | VeryEasy -> 5
        | Easy -> 10
        | Medium -> 15
        | Hard -> 20
        | VeryHard -> 25
        | NearlyImpossible -> 30

    let skillAbility =
        function
        | Athletics -> Strength
        | Acrobatics
        | SleightOfHand
        | Stealth -> Dexterity
        | Arcana
        | History
        | Investigation
        | Nature
        | Religion -> Intelligence
        | AnimalHandling
        | Insight
        | Medicine
        | Perception
        | Survival -> Wisdom
        | Deception
        | Intimidation
        | Performance
        | Persuasion -> Charisma

    /// Advantage and disadvantage cancel (SRD: any number of each still cancel to a straight roll).
    let combine (sources: Advantage list) =
        let hasAdvantage = sources |> List.contains Advantage
        let hasDisadvantage = sources |> List.contains Disadvantage

        match hasAdvantage, hasDisadvantage with
        | true, false -> Advantage
        | false, true -> Disadvantage
        | _ -> Normal
