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

/// The kind of d20 test an action asks for (the Interpreter picks it; code rolls).
type CheckKind =
    | SkillCheck of skill: Skill
    | AbilityCheck of ability: Ability // a raw check with no skill, e.g. Strength to force a door
    | SavingThrow of ability: Ability

[<AutoOpen>]
module Strength =
    /// A contest of strength, which a shove or a grapple is: Athletics, or plain Strength (#398).
    let (|OfStrength|_|) (check: CheckKind) =
        match check with
        | SkillCheck Athletics
        | AbilityCheck Strength -> true
        | _ -> false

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

type D20 =
    { Faces: int list // one die, or two with advantage/disadvantage
      Kept: int
      Modifier: int
      Total: int
      Advantage: Advantage }

/// An NPC's attitude toward the party (SRD social interaction).
type Attitude =
    | Hostile
    | Indifferent
    | Friendly

type RestKind =
    | ShortRest
    | LongRest

/// When a pool refills.
type Recharge =
    | OnShortRest
    | OnLongRest
    | Never
    /// One use back on a Short Rest, all of them on a Long Rest (SRD 5.2.1: Rage, Second Wind, Channel Divinity,
    /// Wild Shape; #27).
    | OneOnShortRest

/// Spell slots and class pools (Rage, Ki/Focus, Bardic Inspiration...) are all Resources.
type Resource =
    { Current: int
      Max: int
      Recharge: Recharge }

/// How bad a hazard is, as the SRD grades traps. Code scales the dice by level band (Srd.hazardDamage).
type Severity =
    | Nuisance
    | Deadly

/// The size of an XP award, as an encounter difficulty (SRD "XP Budget per Character"); code looks up the number.
type XpAward =
    | Low
    | Moderate
    | High

/// A story's difficulty (#154), chosen in the new-story wizard: it picks the encounter budget's tier
/// (`Encounter.tierFor`: Gentle = Low, Normal = Moderate, Hard = High). Qualified: `Difficulty.Hard` is a DC.
[<RequireQualifiedAccess>]
type StoryDifficulty =
    | Gentle
    | Normal
    | Hard

/// How often a creature uses its breath in a story (#407, `StoryDifficulty.breaths`).
[<RequireQualifiedAccess>]
type Breaths =
    | Never
    | OnceAFight
    | Recharging

module StoryDifficulty =
    /// Whether downed party members make death saves (#154): not at Gentle, where they are made Stable as they fall
    /// (`Harm.stabiliseDying`). Normal, Hard and a story without a difficulty keep them.
    let rollsDeathSaves (difficulty: StoryDifficulty option) = difficulty <> Some StoryDifficulty.Gentle

    /// Whether creatures play their Multiattack, Pack Tactics and Undead Fortitude (#346): at Hard only. More attacks, most
    /// of them with Advantage, or a foe that gets up again are the deadliest of the creatures' rules
    /// (docs/design/creature-abilities.md, section 6). A breath has its own rule (`breaths`).
    let foesPressHome (difficulty: StoryDifficulty option) = difficulty = Some StoryDifficulty.Hard

    /// How often a creature uses its breath (#407; Ryan, 24 Dec: "On Normal too"): at Normal once a fight, at Hard as often as
    /// its die brings it back. Never at Gentle, nor in a story without a difficulty, whose fights do not change part way
    /// through (docs/design/dragon-breath.md, section 3).
    let breaths (difficulty: StoryDifficulty option) =
        match difficulty with
        | Some StoryDifficulty.Hard -> Breaths.Recharging
        | Some StoryDifficulty.Normal -> Breaths.OnceAFight
        | Some StoryDifficulty.Gentle
        | None -> Breaths.Never

    /// Whether the first blow of a fight that would fell a hero leaves them at 1 hit point (#402, Ryan, 23 Dec): at
    /// Gentle only.
    let sparesOnce (difficulty: StoryDifficulty option) = difficulty = Some StoryDifficulty.Gentle

    /// Whether a fall after a lost roll outside a fight leaves a healthy hero at 1 hit point (#583): a house rule. At Hard the
    /// SRD's fall stands.
    let sparesSlips (difficulty: StoryDifficulty option) = difficulty <> Some StoryDifficulty.Hard

    /// The DC bias (#154): the rung code rolls against for a DC the Interpreter picked. Gentle is one rung easier,
    /// never below Very easy (DC 5); Normal, Hard and a story without a difficulty keep the pick (the SRD gives only
    /// the ladder: "the GM ultimately sets them").
    let biasDc (difficulty: StoryDifficulty option) (dc: Difficulty) =
        match difficulty, dc with
        | Some StoryDifficulty.Gentle, (VeryEasy | Easy) -> VeryEasy
        | Some StoryDifficulty.Gentle, Medium -> Easy
        | Some StoryDifficulty.Gentle, Difficulty.Hard -> Medium
        | Some StoryDifficulty.Gentle, VeryHard -> Difficulty.Hard
        | Some StoryDifficulty.Gentle, NearlyImpossible -> VeryHard
        | (Some StoryDifficulty.Normal | Some StoryDifficulty.Hard | None), _ -> dc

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

/// SRD 5.2.1 travel pace: Slow 2, Normal 3, Fast 4 miles an hour (its table's miles a day, 18, 24 and 30, are rounded).
[<RequireQualifiedAccess>]
type Pace =
    | Slow
    | Normal
    | Fast

/// Difficult terrain (forest, swamp, rubble, steep slopes, snow) halves travel speed (SRD 5.2.1).
[<RequireQualifiedAccess>]
type Terrain =
    | Open
    | Rough

/// How long a page takes, picked like a tabletop DM keeps time (#1, Ryan 9 Dec): moments, minutes or hours, or a
/// journey whose time code works out from distance, pace and terrain. Every case carries fields (a bare string
/// among object cases is always chosen by Gemma). Code clamps each to its range, so every page moves at least a
/// few seconds and none is refused (`Decide.seconds`).
type TimePassed =
    /// A quick exchange: a few seconds to under a minute.
    | Moments of seconds: int
    | Minutes of minutes: int
    | Hours of hours: int
    | Travel of miles: int * pace: Pace * terrain: Terrain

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
