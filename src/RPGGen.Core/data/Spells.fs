/// Spell data from the System Reference Document 5.2.1 by Wizards of the Coast LLC
/// (https://www.dndbeyond.com/srd), licensed under CC-BY-4.0 (https://creativecommons.org/licenses/by/4.0/).
/// Every spell of levels 0 to 3 on the eight SRD class spell lists (183 spells), with the class tables' spell slots,
/// cantrips and prepared spells. The rows were drafted by a script from the SRD text (its class spell lists and the
/// spell descriptions' Casting Time, Range and Duration lines) and the effects added by hand from the descriptions;
/// a spell's classes are those whose list has it and those its description names (the 5.2.1 lists omit
/// Phantasmal Force, and Mind Spike from the Sorcerer list, though their descriptions name those classes);
/// tests in Core.Tests pin figures against the text. F# data like Srd.fs: typed, no IO in Core.
///
/// Code resolves the effects of the spells in `effects` (attacks, saves, healing, Magic Missile). Every other spell is
/// `Narrated`: casting it spends the slot and holds Concentration, and the story says what it does
/// (docs/rules-cuts.md).
module RPGGen.Core.Spells

type School =
    | Abjuration
    | Conjuration
    | Divination
    | Enchantment
    | Evocation
    | Illusion
    | Necromancy
    | Transmutation

/// A length of time, as the SRD writes durations and long casting times.
type Span =
    | Rounds of int
    | Minutes of int
    | Hours of int
    | Days of int

type CastingTime =
    | Action
    | BonusAction
    /// Reactions are not played (docs/rules-cuts.md): such a spell is cast like an action.
    | Reaction
    | Longer of Span

type SpellRange =
    | Self
    | Touch
    | Feet of int
    | Miles of int
    | Unlimited

type Duration =
    | Instantaneous
    | For of Span
    | UntilDispelled

/// Who a spell can be aimed at.
type Targets =
    /// The caster (no target, or only the caster).
    | SelfOnly
    /// Up to this many creatures (more with `ExtraTarget` per slot level above the spell's).
    | Creatures of int
    /// Everyone in an area: any number of the creatures present, as the caller chooses.
    | Area

/// Damage dice and type; `AddModifier` adds the spellcasting ability modifier (Spiritual Weapon).
type SpellDamage =
    { Dice: Dice
      Type: DamageType
      AddModifier: bool }

type AttackSpell =
    { Damage: SpellDamage
      Rays: int // separate attack rolls (Scorching Ray's rays, Eldritch Blast's beams)
      Melee: bool // a melee spell attack
      OnHit: Condition list
      Drain: bool } // the caster regains half the damage dealt (Vampiric Touch)

type SaveSpell =
    { Ability: Ability
      Damage: SpellDamage option // on a failed save
      Half: bool // half the damage on a successful save
      OnFail: Condition list }

/// The weapon attack that carries a spell.
type Swing =
    /// "a Melee weapon or an Unarmed Strike" (the smites).
    | MeleeOrUnarmed
    /// "a weapon" (Ensnaring Strike).
    | AnyWeapon
    /// Any weapon, with the spellcasting ability for the attack and damage rolls (True Strike).
    | GuidedWeapon

/// What a spell adds to a weapon attack that hits (#405, docs/design/smites.md).
type HitSpell =
    {
        Swing: Swing
        /// Damage on top of the weapon's.
        Extra: SpellDamage option
        /// More of the same dice against a Fiend or an Undead.
        Bane: int
        /// The save the target makes, and the conditions a failure gives.
        Hold: (Ability * Condition list) option
    }

type SpellEffect =
    | SpellAttack of AttackSpell
    | ForcedSave of SaveSpell
    /// The caster strikes with a weapon; on a hit the spell is cast and lands with the blow.
    | OnHit of HitSpell
    /// Damage that always hits, `Rays` darts each dealing the dice (Magic Missile).
    | AutoHit of damage: SpellDamage * darts: int
    /// Hit points regained by each target: the dice, plus the spellcasting modifier when `addModifier`.
    | Healing of dice: Dice * addModifier: bool
    /// The story says what happens; code spends the slot and keeps Concentration.
    | Narrated

/// What a cantrip gains at character levels 5, 11 and 17, or a spell for each slot level above its own.
type Scaling =
    | NoScaling
    | ExtraDice of Dice
    | ExtraRay
    | ExtraTarget

type SpellData =
    { Key: string
      Name: string
      Level: int // 0 = cantrip
      School: School
      CastingTime: CastingTime
      Range: SpellRange
      Duration: Duration
      Concentration: bool
      Ritual: bool
      Classes: string list // SRD class keys whose spell list has it
      Targets: Targets
      Effect: SpellEffect
      Scaling: Scaling }

let private spell key name level school castingTime range duration concentration ritual classes =
    { Key = key
      Name = name
      Level = level
      School = school
      CastingTime = castingTime
      Range = range
      Duration = duration
      Concentration = concentration
      Ritual = ritual
      Classes = classes
      Targets = (if range = Self then SelfOnly else Area) // a Narrated spell may name anyone present
      Effect = Narrated
      Scaling = NoScaling }

/// The rows: key, name, level, school, casting time, range, duration, Concentration, Ritual, classes.
let private rows =
    [ spell "acid-splash" "Acid Splash" 0 Evocation Action (Feet 60) Instantaneous false false [ "sorcerer"; "wizard" ]
      spell
          "chill-touch"
          "Chill Touch"
          0
          Necromancy
          Action
          Touch
          Instantaneous
          false
          false
          [ "sorcerer"; "warlock"; "wizard" ]
      spell
          "dancing-lights"
          "Dancing Lights"
          0
          Illusion
          Action
          (Feet 120)
          (For(Minutes 1))
          true
          false
          [ "bard"; "sorcerer"; "wizard" ]
      spell "druidcraft" "Druidcraft" 0 Transmutation Action (Feet 30) Instantaneous false false [ "druid" ]
      spell "eldritch-blast" "Eldritch Blast" 0 Evocation Action (Feet 120) Instantaneous false false [ "warlock" ]
      spell
          "elementalism"
          "Elementalism"
          0
          Transmutation
          Action
          (Feet 30)
          Instantaneous
          false
          false
          [ "druid"; "sorcerer"; "wizard" ]
      spell "fire-bolt" "Fire Bolt" 0 Evocation Action (Feet 120) Instantaneous false false [ "sorcerer"; "wizard" ]
      spell "guidance" "Guidance" 0 Divination Action Touch (For(Minutes 1)) true false [ "cleric"; "druid" ]
      spell
          "light"
          "Light"
          0
          Evocation
          Action
          Touch
          (For(Hours 1))
          false
          false
          [ "bard"; "cleric"; "sorcerer"; "wizard" ]
      spell
          "mage-hand"
          "Mage Hand"
          0
          Conjuration
          Action
          (Feet 30)
          (For(Minutes 1))
          false
          false
          [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell
          "mending"
          "Mending"
          0
          Transmutation
          (Longer(Minutes 1))
          Touch
          Instantaneous
          false
          false
          [ "bard"; "cleric"; "druid"; "sorcerer"; "wizard" ]
      spell
          "message"
          "Message"
          0
          Transmutation
          Action
          (Feet 120)
          (For(Rounds 1))
          false
          false
          [ "bard"; "druid"; "sorcerer"; "wizard" ]
      spell
          "minor-illusion"
          "Minor Illusion"
          0
          Illusion
          Action
          (Feet 30)
          (For(Minutes 1))
          false
          false
          [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell
          "poison-spray"
          "Poison Spray"
          0
          Necromancy
          Action
          (Feet 30)
          Instantaneous
          false
          false
          [ "druid"; "sorcerer"; "warlock"; "wizard" ]
      spell
          "prestidigitation"
          "Prestidigitation"
          0
          Transmutation
          Action
          (Feet 10)
          (For(Hours 1))
          false
          false
          [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell "produce-flame" "Produce Flame" 0 Conjuration BonusAction Self (For(Minutes 10)) false false [ "druid" ]
      spell
          "ray-of-frost"
          "Ray of Frost"
          0
          Evocation
          Action
          (Feet 60)
          Instantaneous
          false
          false
          [ "sorcerer"; "wizard" ]
      spell "resistance" "Resistance" 0 Abjuration Action Touch (For(Minutes 1)) true false [ "cleric"; "druid" ]
      spell "sacred-flame" "Sacred Flame" 0 Evocation Action (Feet 60) Instantaneous false false [ "cleric" ]
      spell "shillelagh" "Shillelagh" 0 Transmutation BonusAction Self (For(Minutes 1)) false false [ "druid" ]
      spell
          "shocking-grasp"
          "Shocking Grasp"
          0
          Evocation
          Action
          Touch
          Instantaneous
          false
          false
          [ "sorcerer"; "wizard" ]
      spell "sorcerous-burst" "Sorcerous Burst" 0 Evocation Action (Feet 120) Instantaneous false false [ "sorcerer" ]
      spell
          "spare-the-dying"
          "Spare the Dying"
          0
          Necromancy
          Action
          (Feet 15)
          Instantaneous
          false
          false
          [ "cleric"; "druid" ]
      spell "starry-wisp" "Starry Wisp" 0 Evocation Action (Feet 60) Instantaneous false false [ "bard"; "druid" ]
      spell "thaumaturgy" "Thaumaturgy" 0 Transmutation Action (Feet 30) (For(Minutes 1)) false false [ "cleric" ]
      spell
          "true-strike"
          "True Strike"
          0
          Divination
          Action
          Self
          Instantaneous
          false
          false
          [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell "vicious-mockery" "Vicious Mockery" 0 Enchantment Action (Feet 60) Instantaneous false false [ "bard" ]
      spell "alarm" "Alarm" 1 Abjuration (Longer(Minutes 1)) (Feet 30) (For(Hours 8)) false true [ "ranger"; "wizard" ]
      spell
          "animal-friendship"
          "Animal Friendship"
          1
          Enchantment
          Action
          (Feet 30)
          (For(Hours 24))
          false
          false
          [ "bard"; "druid"; "ranger" ]
      spell "bane" "Bane" 1 Enchantment Action (Feet 30) (For(Minutes 1)) true false [ "bard"; "cleric"; "warlock" ]
      spell "bless" "Bless" 1 Enchantment Action (Feet 30) (For(Minutes 1)) true false [ "cleric"; "paladin" ]
      spell "burning-hands" "Burning Hands" 1 Evocation Action Self Instantaneous false false [ "sorcerer"; "wizard" ]
      spell
          "charm-person"
          "Charm Person"
          1
          Enchantment
          Action
          (Feet 30)
          (For(Hours 1))
          false
          false
          [ "bard"; "druid"; "sorcerer"; "warlock"; "wizard" ]
      spell
          "chromatic-orb"
          "Chromatic Orb"
          1
          Evocation
          Action
          (Feet 90)
          Instantaneous
          false
          false
          [ "sorcerer"; "wizard" ]
      spell
          "color-spray"
          "Color Spray"
          1
          Illusion
          Action
          Self
          Instantaneous
          false
          false
          [ "bard"; "sorcerer"; "wizard" ]
      spell "command" "Command" 1 Enchantment Action (Feet 60) Instantaneous false false [ "bard"; "cleric"; "paladin" ]
      spell
          "comprehend-languages"
          "Comprehend Languages"
          1
          Divination
          Action
          Self
          (For(Hours 1))
          false
          true
          [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell
          "create-or-destroy-water"
          "Create or Destroy Water"
          1
          Transmutation
          Action
          (Feet 30)
          Instantaneous
          false
          false
          [ "cleric"; "druid" ]
      spell
          "cure-wounds"
          "Cure Wounds"
          1
          Abjuration
          Action
          Touch
          Instantaneous
          false
          false
          [ "bard"; "cleric"; "druid"; "paladin"; "ranger" ]
      spell
          "detect-evil-and-good"
          "Detect Evil and Good"
          1
          Divination
          Action
          Self
          (For(Minutes 10))
          true
          false
          [ "cleric"; "paladin" ]
      spell
          "detect-magic"
          "Detect Magic"
          1
          Divination
          Action
          Self
          (For(Minutes 10))
          true
          true
          [ "bard"; "cleric"; "druid"; "paladin"; "ranger"; "sorcerer"; "warlock"; "wizard" ]
      spell
          "detect-poison-and-disease"
          "Detect Poison and Disease"
          1
          Divination
          Action
          Self
          (For(Minutes 10))
          true
          true
          [ "cleric"; "druid"; "paladin"; "ranger" ]
      spell
          "disguise-self"
          "Disguise Self"
          1
          Illusion
          Action
          Self
          (For(Hours 1))
          false
          false
          [ "bard"; "sorcerer"; "wizard" ]
      spell
          "dissonant-whispers"
          "Dissonant Whispers"
          1
          Enchantment
          Action
          (Feet 60)
          Instantaneous
          false
          false
          [ "bard" ]
      spell "divine-favor" "Divine Favor" 1 Transmutation BonusAction Self (For(Minutes 1)) false false [ "paladin" ]
      spell "divine-smite" "Divine Smite" 1 Evocation BonusAction Self Instantaneous false false [ "paladin" ]
      spell
          "ensnaring-strike"
          "Ensnaring Strike"
          1
          Conjuration
          BonusAction
          Self
          (For(Minutes 1))
          true
          false
          [ "ranger" ]
      spell "entangle" "Entangle" 1 Conjuration Action (Feet 90) (For(Minutes 1)) true false [ "druid"; "ranger" ]
      spell
          "expeditious-retreat"
          "Expeditious Retreat"
          1
          Transmutation
          BonusAction
          Self
          (For(Minutes 10))
          true
          false
          [ "sorcerer"; "warlock"; "wizard" ]
      spell "faerie-fire" "Faerie Fire" 1 Evocation Action (Feet 60) (For(Minutes 1)) true false [ "bard"; "druid" ]
      spell "false-life" "False Life" 1 Necromancy Action Self Instantaneous false false [ "sorcerer"; "wizard" ]
      spell
          "feather-fall"
          "Feather Fall"
          1
          Transmutation
          Reaction
          (Feet 60)
          (For(Minutes 1))
          false
          false
          [ "bard"; "sorcerer"; "wizard" ]
      spell
          "find-familiar"
          "Find Familiar"
          1
          Conjuration
          (Longer(Hours 1))
          (Feet 10)
          Instantaneous
          false
          true
          [ "wizard" ]
      spell "floating-disk" "Floating Disk" 1 Conjuration Action (Feet 30) (For(Hours 1)) false true [ "wizard" ]
      spell
          "fog-cloud"
          "Fog Cloud"
          1
          Conjuration
          Action
          (Feet 120)
          (For(Hours 1))
          true
          false
          [ "druid"; "ranger"; "sorcerer"; "wizard" ]
      spell "goodberry" "Goodberry" 1 Conjuration Action Self (For(Hours 24)) false false [ "druid"; "ranger" ]
      spell "grease" "Grease" 1 Conjuration Action (Feet 60) (For(Minutes 1)) false false [ "sorcerer"; "wizard" ]
      spell "guiding-bolt" "Guiding Bolt" 1 Evocation Action (Feet 120) (For(Rounds 1)) false false [ "cleric" ]
      spell
          "healing-word"
          "Healing Word"
          1
          Abjuration
          BonusAction
          (Feet 60)
          Instantaneous
          false
          false
          [ "bard"; "cleric"; "druid" ]
      spell "hellish-rebuke" "Hellish Rebuke" 1 Evocation Reaction (Feet 60) Instantaneous false false [ "warlock" ]
      spell "heroism" "Heroism" 1 Enchantment Action Touch (For(Minutes 1)) true false [ "bard"; "paladin" ]
      spell "hex" "Hex" 1 Enchantment BonusAction (Feet 90) (For(Hours 1)) true false [ "warlock" ]
      spell
          "hideous-laughter"
          "Hideous Laughter"
          1
          Enchantment
          Action
          (Feet 30)
          (For(Minutes 1))
          true
          false
          [ "bard"; "warlock"; "wizard" ]
      spell "hunters-mark" "Hunter's Mark" 1 Divination BonusAction (Feet 90) (For(Hours 1)) true false [ "ranger" ]
      spell
          "ice-knife"
          "Ice Knife"
          1
          Conjuration
          Action
          (Feet 60)
          Instantaneous
          false
          false
          [ "druid"; "sorcerer"; "wizard" ]
      spell "identify" "Identify" 1 Divination (Longer(Minutes 1)) Touch Instantaneous false true [ "bard"; "wizard" ]
      spell
          "illusory-script"
          "Illusory Script"
          1
          Illusion
          (Longer(Minutes 1))
          Touch
          (For(Days 10))
          false
          true
          [ "bard"; "warlock"; "wizard" ]
      spell "inflict-wounds" "Inflict Wounds" 1 Necromancy Action Touch Instantaneous false false [ "cleric" ]
      spell
          "jump"
          "Jump"
          1
          Transmutation
          BonusAction
          Touch
          (For(Minutes 1))
          false
          false
          [ "druid"; "ranger"; "sorcerer"; "wizard" ]
      spell
          "longstrider"
          "Longstrider"
          1
          Transmutation
          Action
          Touch
          (For(Hours 1))
          false
          false
          [ "bard"; "druid"; "ranger"; "wizard" ]
      spell "mage-armor" "Mage Armor" 1 Abjuration Action Touch (For(Hours 8)) false false [ "sorcerer"; "wizard" ]
      spell
          "magic-missile"
          "Magic Missile"
          1
          Evocation
          Action
          (Feet 120)
          Instantaneous
          false
          false
          [ "sorcerer"; "wizard" ]
      spell
          "protection-from-evil-and-good"
          "Protection from Evil and Good"
          1
          Abjuration
          Action
          Touch
          (For(Minutes 10))
          true
          false
          [ "cleric"; "druid"; "paladin"; "warlock"; "wizard" ]
      spell
          "purify-food-and-drink"
          "Purify Food and Drink"
          1
          Transmutation
          Action
          (Feet 10)
          Instantaneous
          false
          true
          [ "cleric"; "druid"; "paladin" ]
      spell
          "ray-of-sickness"
          "Ray of Sickness"
          1
          Necromancy
          Action
          (Feet 60)
          Instantaneous
          false
          false
          [ "sorcerer"; "wizard" ]
      spell "sanctuary" "Sanctuary" 1 Abjuration BonusAction (Feet 30) (For(Minutes 1)) false false [ "cleric" ]
      spell "searing-smite" "Searing Smite" 1 Evocation BonusAction Self (For(Minutes 1)) false false [ "paladin" ]
      spell "shield" "Shield" 1 Abjuration Reaction Self (For(Rounds 1)) false false [ "sorcerer"; "wizard" ]
      spell
          "shield-of-faith"
          "Shield of Faith"
          1
          Abjuration
          BonusAction
          (Feet 60)
          (For(Minutes 10))
          true
          false
          [ "cleric"; "paladin" ]
      spell
          "silent-image"
          "Silent Image"
          1
          Illusion
          Action
          (Feet 60)
          (For(Minutes 10))
          true
          false
          [ "bard"; "sorcerer"; "wizard" ]
      spell "sleep" "Sleep" 1 Enchantment Action (Feet 60) (For(Minutes 1)) true false [ "bard"; "sorcerer"; "wizard" ]
      spell
          "speak-with-animals"
          "Speak with Animals"
          1
          Divination
          Action
          Self
          (For(Minutes 10))
          false
          true
          [ "bard"; "druid"; "ranger"; "warlock" ]
      spell
          "thunderwave"
          "Thunderwave"
          1
          Evocation
          Action
          Self
          Instantaneous
          false
          false
          [ "bard"; "druid"; "sorcerer"; "wizard" ]
      spell
          "unseen-servant"
          "Unseen Servant"
          1
          Conjuration
          Action
          (Feet 60)
          (For(Hours 1))
          false
          true
          [ "bard"; "warlock"; "wizard" ]
      spell "acid-arrow" "Acid Arrow" 2 Evocation Action (Feet 90) Instantaneous false false [ "wizard" ]
      spell
          "aid"
          "Aid"
          2
          Abjuration
          Action
          (Feet 30)
          (For(Hours 8))
          false
          false
          [ "bard"; "cleric"; "druid"; "paladin"; "ranger" ]
      spell "alter-self" "Alter Self" 2 Transmutation Action Self (For(Hours 1)) true false [ "sorcerer"; "wizard" ]
      spell
          "animal-messenger"
          "Animal Messenger"
          2
          Enchantment
          Action
          (Feet 30)
          (For(Hours 24))
          false
          true
          [ "bard"; "druid"; "ranger" ]
      spell "arcane-lock" "Arcane Lock" 2 Abjuration Action Touch UntilDispelled false false [ "wizard" ]
      spell
          "arcanists-magic-aura"
          "Arcanist's Magic Aura"
          2
          Illusion
          Action
          Touch
          (For(Hours 24))
          false
          false
          [ "wizard" ]
      spell
          "augury"
          "Augury"
          2
          Divination
          (Longer(Minutes 1))
          Self
          Instantaneous
          false
          true
          [ "cleric"; "druid"; "wizard" ]
      spell "barkskin" "Barkskin" 2 Transmutation BonusAction Touch (For(Hours 1)) false false [ "druid"; "ranger" ]
      spell
          "blindness-deafness"
          "Blindness/Deafness"
          2
          Transmutation
          Action
          (Feet 120)
          (For(Minutes 1))
          false
          false
          [ "bard"; "cleric"; "sorcerer"; "wizard" ]
      spell "blur" "Blur" 2 Illusion Action Self (For(Minutes 1)) true false [ "sorcerer"; "wizard" ]
      spell
          "calm-emotions"
          "Calm Emotions"
          2
          Enchantment
          Action
          (Feet 60)
          (For(Minutes 1))
          true
          false
          [ "bard"; "cleric" ]
      spell
          "continual-flame"
          "Continual Flame"
          2
          Evocation
          Action
          Touch
          UntilDispelled
          false
          false
          [ "cleric"; "druid"; "wizard" ]
      spell
          "darkness"
          "Darkness"
          2
          Evocation
          Action
          (Feet 60)
          (For(Minutes 10))
          true
          false
          [ "sorcerer"; "warlock"; "wizard" ]
      spell
          "darkvision"
          "Darkvision"
          2
          Transmutation
          Action
          Touch
          (For(Hours 8))
          false
          false
          [ "druid"; "ranger"; "sorcerer"; "wizard" ]
      spell
          "detect-thoughts"
          "Detect Thoughts"
          2
          Divination
          Action
          Self
          (For(Minutes 1))
          true
          false
          [ "bard"; "sorcerer"; "wizard" ]
      spell
          "dragons-breath"
          "Dragon's Breath"
          2
          Transmutation
          BonusAction
          Touch
          (For(Minutes 1))
          true
          false
          [ "sorcerer"; "wizard" ]
      spell
          "enhance-ability"
          "Enhance Ability"
          2
          Transmutation
          Action
          Touch
          (For(Hours 1))
          true
          false
          [ "bard"; "cleric"; "druid"; "ranger"; "sorcerer"; "wizard" ]
      spell
          "enlarge-reduce"
          "Enlarge/Reduce"
          2
          Transmutation
          Action
          (Feet 30)
          (For(Minutes 1))
          true
          false
          [ "bard"; "druid"; "sorcerer"; "wizard" ]
      spell "enthrall" "Enthrall" 2 Enchantment Action (Feet 60) (For(Minutes 1)) true false [ "bard"; "warlock" ]
      spell "find-steed" "Find Steed" 2 Conjuration Action (Feet 30) Instantaneous false false [ "paladin" ]
      spell
          "find-traps"
          "Find Traps"
          2
          Divination
          Action
          (Feet 120)
          Instantaneous
          false
          false
          [ "cleric"; "druid"; "ranger" ]
      spell
          "flame-blade"
          "Flame Blade"
          2
          Evocation
          BonusAction
          Self
          (For(Minutes 10))
          true
          false
          [ "druid"; "sorcerer" ]
      spell
          "flaming-sphere"
          "Flaming Sphere"
          2
          Evocation
          Action
          (Feet 60)
          (For(Minutes 1))
          true
          false
          [ "druid"; "sorcerer"; "wizard" ]
      spell
          "gentle-repose"
          "Gentle Repose"
          2
          Necromancy
          Action
          Touch
          (For(Days 10))
          false
          true
          [ "cleric"; "paladin"; "wizard" ]
      spell
          "gust-of-wind"
          "Gust of Wind"
          2
          Evocation
          Action
          Self
          (For(Minutes 1))
          true
          false
          [ "druid"; "ranger"; "sorcerer"; "wizard" ]
      spell "heat-metal" "Heat Metal" 2 Transmutation Action (Feet 60) (For(Minutes 1)) true false [ "bard"; "druid" ]
      spell
          "hold-person"
          "Hold Person"
          2
          Enchantment
          Action
          (Feet 60)
          (For(Minutes 1))
          true
          false
          [ "bard"; "cleric"; "druid"; "sorcerer"; "warlock"; "wizard" ]
      spell
          "invisibility"
          "Invisibility"
          2
          Illusion
          Action
          Touch
          (For(Hours 1))
          true
          false
          [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell "knock" "Knock" 2 Transmutation Action (Feet 60) Instantaneous false false [ "bard"; "sorcerer"; "wizard" ]
      spell
          "lesser-restoration"
          "Lesser Restoration"
          2
          Abjuration
          BonusAction
          Touch
          Instantaneous
          false
          false
          [ "bard"; "cleric"; "druid"; "paladin"; "ranger" ]
      spell "levitate" "Levitate" 2 Transmutation Action (Feet 60) (For(Minutes 10)) true false [ "sorcerer"; "wizard" ]
      spell
          "locate-animals-or-plants"
          "Locate Animals or Plants"
          2
          Divination
          Action
          Self
          Instantaneous
          false
          true
          [ "bard"; "druid"; "ranger" ]
      spell
          "locate-object"
          "Locate Object"
          2
          Divination
          Action
          Self
          (For(Minutes 10))
          true
          false
          [ "bard"; "cleric"; "druid"; "paladin"; "ranger"; "wizard" ]
      spell
          "magic-mouth"
          "Magic Mouth"
          2
          Illusion
          (Longer(Minutes 1))
          (Feet 30)
          UntilDispelled
          false
          true
          [ "bard"; "wizard" ]
      spell
          "magic-weapon"
          "Magic Weapon"
          2
          Transmutation
          BonusAction
          Touch
          (For(Hours 1))
          false
          false
          [ "paladin"; "ranger"; "sorcerer"; "wizard" ]
      spell
          "mind-spike"
          "Mind Spike"
          2
          Divination
          Action
          (Feet 120)
          (For(Hours 1))
          true
          false
          [ "sorcerer"; "warlock"; "wizard" ]
      spell
          "mirror-image"
          "Mirror Image"
          2
          Illusion
          Action
          Self
          (For(Minutes 1))
          false
          false
          [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell
          "misty-step"
          "Misty Step"
          2
          Conjuration
          BonusAction
          Self
          Instantaneous
          false
          false
          [ "sorcerer"; "warlock"; "wizard" ]
      spell "moonbeam" "Moonbeam" 2 Evocation Action (Feet 120) (For(Minutes 1)) true false [ "druid" ]
      spell
          "pass-without-trace"
          "Pass without Trace"
          2
          Abjuration
          Action
          Self
          (For(Hours 1))
          true
          false
          [ "druid"; "ranger" ]
      spell
          "phantasmal-force"
          "Phantasmal Force"
          2
          Illusion
          Action
          (Feet 60)
          (For(Minutes 1))
          true
          false
          [ "bard"; "sorcerer"; "wizard" ]
      spell
          "prayer-of-healing"
          "Prayer of Healing"
          2
          Abjuration
          (Longer(Minutes 10))
          (Feet 30)
          Instantaneous
          false
          false
          [ "cleric"; "paladin" ]
      spell
          "protection-from-poison"
          "Protection from Poison"
          2
          Abjuration
          Action
          Touch
          (For(Hours 1))
          false
          false
          [ "cleric"; "druid"; "paladin"; "ranger" ]
      spell
          "ray-of-enfeeblement"
          "Ray of Enfeeblement"
          2
          Necromancy
          Action
          (Feet 60)
          (For(Minutes 1))
          true
          false
          [ "warlock"; "wizard" ]
      spell "rope-trick" "Rope Trick" 2 Transmutation Action Touch (For(Hours 1)) false false [ "wizard" ]
      spell
          "scorching-ray"
          "Scorching Ray"
          2
          Evocation
          Action
          (Feet 120)
          Instantaneous
          false
          false
          [ "sorcerer"; "wizard" ]
      spell
          "see-invisibility"
          "See Invisibility"
          2
          Divination
          Action
          Self
          (For(Hours 1))
          false
          false
          [ "bard"; "sorcerer"; "wizard" ]
      spell "shatter" "Shatter" 2 Evocation Action (Feet 60) Instantaneous false false [ "bard"; "sorcerer"; "wizard" ]
      spell "shining-smite" "Shining Smite" 2 Transmutation BonusAction Self (For(Minutes 1)) true false [ "paladin" ]
      spell "silence" "Silence" 2 Illusion Action (Feet 120) (For(Minutes 10)) true true [ "bard"; "cleric"; "ranger" ]
      spell
          "spider-climb"
          "Spider Climb"
          2
          Transmutation
          Action
          Touch
          (For(Hours 1))
          true
          false
          [ "sorcerer"; "warlock"; "wizard" ]
      spell
          "spike-growth"
          "Spike Growth"
          2
          Transmutation
          Action
          (Feet 150)
          (For(Minutes 10))
          true
          false
          [ "druid"; "ranger" ]
      spell
          "spiritual-weapon"
          "Spiritual Weapon"
          2
          Evocation
          BonusAction
          (Feet 60)
          (For(Minutes 1))
          true
          false
          [ "cleric" ]
      spell
          "suggestion"
          "Suggestion"
          2
          Enchantment
          Action
          (Feet 30)
          (For(Hours 8))
          true
          false
          [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell "warding-bond" "Warding Bond" 2 Abjuration Action Touch (For(Hours 1)) false false [ "cleric"; "paladin" ]
      spell "web" "Web" 2 Conjuration Action (Feet 60) (For(Hours 1)) true false [ "sorcerer"; "wizard" ]
      spell
          "zone-of-truth"
          "Zone of Truth"
          2
          Enchantment
          Action
          (Feet 60)
          (For(Minutes 10))
          false
          false
          [ "bard"; "cleric"; "paladin" ]
      spell
          "animate-dead"
          "Animate Dead"
          3
          Necromancy
          (Longer(Minutes 1))
          (Feet 10)
          Instantaneous
          false
          false
          [ "cleric"; "wizard" ]
      spell "beacon-of-hope" "Beacon of Hope" 3 Abjuration Action (Feet 30) (For(Minutes 1)) true false [ "cleric" ]
      spell
          "bestow-curse"
          "Bestow Curse"
          3
          Necromancy
          Action
          Touch
          (For(Minutes 1))
          true
          false
          [ "bard"; "cleric"; "wizard" ]
      spell "blink" "Blink" 3 Transmutation Action Self (For(Minutes 1)) false false [ "sorcerer"; "wizard" ]
      spell "call-lightning" "Call Lightning" 3 Conjuration Action (Feet 120) (For(Minutes 10)) true false [ "druid" ]
      spell
          "clairvoyance"
          "Clairvoyance"
          3
          Divination
          (Longer(Minutes 10))
          (Miles 1)
          (For(Minutes 10))
          true
          false
          [ "bard"; "cleric"; "sorcerer"; "wizard" ]
      spell
          "conjure-animals"
          "Conjure Animals"
          3
          Conjuration
          Action
          (Feet 60)
          (For(Minutes 10))
          true
          false
          [ "druid"; "ranger" ]
      spell
          "counterspell"
          "Counterspell"
          3
          Abjuration
          Reaction
          (Feet 60)
          Instantaneous
          false
          false
          [ "sorcerer"; "warlock"; "wizard" ]
      spell
          "create-food-and-water"
          "Create Food and Water"
          3
          Conjuration
          Action
          (Feet 30)
          Instantaneous
          false
          false
          [ "cleric"; "paladin" ]
      spell
          "daylight"
          "Daylight"
          3
          Evocation
          Action
          (Feet 60)
          (For(Hours 1))
          false
          false
          [ "cleric"; "druid"; "paladin"; "ranger"; "sorcerer" ]
      spell
          "dispel-magic"
          "Dispel Magic"
          3
          Abjuration
          Action
          (Feet 120)
          Instantaneous
          false
          false
          [ "bard"; "cleric"; "druid"; "paladin"; "ranger"; "sorcerer"; "warlock"; "wizard" ]
      spell "fear" "Fear" 3 Illusion Action Self (For(Minutes 1)) true false [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell "fireball" "Fireball" 3 Evocation Action (Feet 150) Instantaneous false false [ "sorcerer"; "wizard" ]
      spell "fly" "Fly" 3 Transmutation Action Touch (For(Minutes 10)) true false [ "sorcerer"; "warlock"; "wizard" ]
      spell
          "gaseous-form"
          "Gaseous Form"
          3
          Transmutation
          Action
          Touch
          (For(Hours 1))
          true
          false
          [ "sorcerer"; "warlock"; "wizard" ]
      spell
          "glyph-of-warding"
          "Glyph of Warding"
          3
          Abjuration
          (Longer(Hours 1))
          Touch
          UntilDispelled
          false
          false
          [ "bard"; "cleric"; "wizard" ]
      spell "haste" "Haste" 3 Transmutation Action (Feet 30) (For(Minutes 1)) true false [ "sorcerer"; "wizard" ]
      spell
          "hypnotic-pattern"
          "Hypnotic Pattern"
          3
          Illusion
          Action
          (Feet 120)
          (For(Minutes 1))
          true
          false
          [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell "lightning-bolt" "Lightning Bolt" 3 Evocation Action Self Instantaneous false false [ "sorcerer"; "wizard" ]
      spell
          "magic-circle"
          "Magic Circle"
          3
          Abjuration
          (Longer(Minutes 1))
          (Feet 10)
          (For(Hours 1))
          false
          false
          [ "cleric"; "paladin"; "warlock"; "wizard" ]
      spell
          "major-image"
          "Major Image"
          3
          Illusion
          Action
          (Feet 120)
          (For(Minutes 10))
          true
          false
          [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell
          "mass-healing-word"
          "Mass Healing Word"
          3
          Abjuration
          BonusAction
          (Feet 60)
          Instantaneous
          false
          false
          [ "bard"; "cleric" ]
      spell
          "meld-into-stone"
          "Meld into Stone"
          3
          Transmutation
          Action
          Touch
          (For(Hours 8))
          false
          true
          [ "cleric"; "druid"; "ranger" ]
      spell
          "nondetection"
          "Nondetection"
          3
          Abjuration
          Action
          Touch
          (For(Hours 8))
          false
          false
          [ "bard"; "ranger"; "wizard" ]
      spell
          "phantom-steed"
          "Phantom Steed"
          3
          Illusion
          (Longer(Minutes 1))
          (Feet 30)
          (For(Hours 1))
          false
          true
          [ "wizard" ]
      spell
          "plant-growth"
          "Plant Growth"
          3
          Transmutation
          Action
          (Feet 150)
          Instantaneous
          false
          false
          [ "bard"; "druid"; "ranger" ]
      spell
          "protection-from-energy"
          "Protection from Energy"
          3
          Abjuration
          Action
          Touch
          (For(Hours 1))
          true
          false
          [ "cleric"; "druid"; "ranger"; "sorcerer"; "wizard" ]
      spell
          "remove-curse"
          "Remove Curse"
          3
          Abjuration
          Action
          Touch
          Instantaneous
          false
          false
          [ "cleric"; "paladin"; "warlock"; "wizard" ]
      spell
          "revivify"
          "Revivify"
          3
          Necromancy
          Action
          Touch
          Instantaneous
          false
          false
          [ "cleric"; "druid"; "paladin"; "ranger" ]
      spell "sending" "Sending" 3 Divination Action Unlimited Instantaneous false false [ "bard"; "cleric"; "wizard" ]
      spell
          "sleet-storm"
          "Sleet Storm"
          3
          Conjuration
          Action
          (Feet 150)
          (For(Minutes 1))
          true
          false
          [ "druid"; "sorcerer"; "wizard" ]
      spell "slow" "Slow" 3 Transmutation Action (Feet 120) (For(Minutes 1)) true false [ "bard"; "sorcerer"; "wizard" ]
      spell
          "speak-with-dead"
          "Speak with Dead"
          3
          Necromancy
          Action
          (Feet 10)
          (For(Minutes 10))
          false
          false
          [ "bard"; "cleric"; "wizard" ]
      spell
          "speak-with-plants"
          "Speak with Plants"
          3
          Transmutation
          Action
          Self
          (For(Minutes 10))
          false
          false
          [ "bard"; "druid"; "ranger" ]
      spell "spirit-guardians" "Spirit Guardians" 3 Conjuration Action Self (For(Minutes 10)) true false [ "cleric" ]
      spell
          "stinking-cloud"
          "Stinking Cloud"
          3
          Conjuration
          Action
          (Feet 90)
          (For(Minutes 1))
          true
          false
          [ "bard"; "sorcerer"; "wizard" ]
      spell "tiny-hut" "Tiny Hut" 3 Evocation (Longer(Minutes 1)) Self (For(Hours 8)) false true [ "bard"; "wizard" ]
      spell
          "tongues"
          "Tongues"
          3
          Divination
          Action
          Touch
          (For(Hours 1))
          false
          false
          [ "bard"; "cleric"; "sorcerer"; "warlock"; "wizard" ]
      spell
          "vampiric-touch"
          "Vampiric Touch"
          3
          Necromancy
          Action
          Self
          (For(Minutes 1))
          true
          false
          [ "sorcerer"; "warlock"; "wizard" ]
      spell
          "water-breathing"
          "Water Breathing"
          3
          Transmutation
          Action
          (Feet 30)
          (For(Hours 24))
          false
          true
          [ "druid"; "ranger"; "sorcerer"; "wizard" ]
      spell
          "water-walk"
          "Water Walk"
          3
          Transmutation
          Action
          (Feet 30)
          (For(Hours 1))
          false
          true
          [ "cleric"; "druid"; "ranger"; "sorcerer" ]
      spell "wind-wall" "Wind Wall" 3 Evocation Action (Feet 120) (For(Minutes 1)) true false [ "druid"; "ranger" ] ]

// ---------- effects code resolves ----------

let private hurt count sides damageType =
    { Dice = Dice.d count sides
      Type = damageType
      AddModifier = false }

let private ranged count sides damageType =
    SpellAttack
        { AttackSpell.Damage = hurt count sides damageType
          Rays = 1
          Melee = false
          OnHit = []
          Drain = false }

let private melee count sides damageType =
    SpellAttack
        { AttackSpell.Damage = hurt count sides damageType
          Rays = 1
          Melee = true
          OnHit = []
          Drain = false }

/// A save for damage; `half` on a success when the spell says so.
let private saveFor ability count sides damageType half =
    ForcedSave
        { Ability = ability
          Damage = Some(hurt count sides damageType)
          Half = half
          OnFail = [] }

/// A save against conditions only.
let private saveOr ability conditions =
    ForcedSave
        { Ability = ability
          Damage = None
          Half = false
          OnFail = conditions }

let private more count sides = ExtraDice(Dice.d count sides)

/// A spell that lands with a weapon's hit.
let private onHit swing extra bane hold =
    OnHit
        { Swing = swing
          Extra = extra
          Bane = bane
          Hold = hold }

/// Key, targets, effect and scaling of each spell code resolves, from its SRD description. Choices of damage type
/// (Chromatic Orb, Sorcerous Burst) take the first type listed; riders the engine has no state for (pushes,
/// speed, light, "next attack has Advantage", a second save) are left to the story (docs/rules-cuts.md).
/// `Narrated` rows: spells of Range Self whose text acts on others too, so they may name whom they are cast on (#360).
let private effects: (string * Targets * SpellEffect * Scaling) list =
    [ // Cantrips: damage grows at levels 5, 11 and 17.
      "acid-splash", Area, saveFor Dexterity 1 6 Acid false, more 1 6
      "chill-touch", Creatures 1, melee 1 10 Necrotic, more 1 10
      "eldritch-blast", Creatures 1, ranged 1 10 Force, ExtraRay
      "fire-bolt", Creatures 1, ranged 1 10 Fire, more 1 10
      "poison-spray", Creatures 1, ranged 1 12 Poison, more 1 12
      "produce-flame", Creatures 1, ranged 1 8 Fire, more 1 8
      "ray-of-frost", Creatures 1, ranged 1 8 Cold, more 1 8
      "sacred-flame", Creatures 1, saveFor Dexterity 1 8 Radiant false, more 1 8
      "shocking-grasp", Creatures 1, melee 1 8 Lightning, more 1 8
      "sorcerous-burst", Creatures 1, ranged 1 8 Acid, more 1 8
      "starry-wisp", Creatures 1, ranged 1 8 Radiant, more 1 8
      "true-strike", Creatures 1, onHit GuidedWeapon (Some(hurt 0 6 Radiant)) 0 None, more 1 6
      "vicious-mockery", Creatures 1, saveFor Wisdom 1 6 Psychic false, more 1 6
      // Level 1
      "burning-hands", Area, saveFor Dexterity 3 6 Fire true, more 1 6
      "charm-person", Creatures 1, saveOr Wisdom [ Charmed ], ExtraTarget
      "chromatic-orb", Creatures 1, ranged 3 8 Acid, more 1 8
      "color-spray", Area, saveOr Constitution [ Blinded ], NoScaling
      "cure-wounds", Creatures 1, Healing(Dice.d 2 8, true), more 2 8
      "dissonant-whispers", Creatures 1, saveFor Wisdom 3 6 Psychic true, more 1 6
      "divine-smite", Creatures 1, onHit MeleeOrUnarmed (Some(hurt 2 8 Radiant)) 1 None, more 1 8
      "ensnaring-strike", Creatures 1, onHit AnyWeapon None 0 (Some(Strength, [ Restrained ])), NoScaling
      "entangle", Area, saveOr Strength [ Restrained ], NoScaling
      "guiding-bolt", Creatures 1, ranged 4 6 Radiant, more 1 6
      "healing-word", Creatures 1, Healing(Dice.d 2 4, true), more 2 4
      "hideous-laughter", Creatures 1, saveOr Wisdom [ Prone; Incapacitated ], ExtraTarget
      "inflict-wounds", Creatures 1, saveFor Constitution 2 10 Necrotic true, more 1 10
      "magic-missile",
      Creatures 3,
      AutoHit(
          { hurt 1 4 Force with
              Dice = Dice.d 1 4 |> Dice.plus 1 },
          3
      ),
      ExtraRay
      "ray-of-sickness",
      Creatures 1,
      SpellAttack
          { AttackSpell.Damage = hurt 2 8 Poison
            Rays = 1
            Melee = false
            OnHit = [ Poisoned ]
            Drain = false },
      more 1 8
      "searing-smite", Creatures 1, onHit MeleeOrUnarmed (Some(hurt 1 6 Fire)) 0 None, more 1 6
      "sleep", Area, saveOr Wisdom [ Incapacitated ], NoScaling
      "thunderwave", Area, saveFor Constitution 2 8 Thunder true, more 1 8
      "goodberry", Area, Narrated, NoScaling
      // Level 2
      "detect-thoughts", Creatures 1, Narrated, NoScaling
      "gust-of-wind", Area, Narrated, NoScaling
      "pass-without-trace", Area, Narrated, NoScaling
      "acid-arrow", Creatures 1, ranged 4 4 Acid, more 1 4
      "blindness-deafness", Creatures 1, saveOr Constitution [ Blinded ], ExtraTarget
      "flame-blade",
      Creatures 1,
      SpellAttack
          { AttackSpell.Damage =
              { hurt 3 6 Fire with
                  AddModifier = true }
            Rays = 1
            Melee = true
            OnHit = []
            Drain = false },
      more 1 6
      "flaming-sphere", Creatures 1, saveFor Dexterity 2 6 Fire true, more 1 6
      "hold-person", Creatures 1, saveOr Wisdom [ Paralyzed ], ExtraTarget
      "mind-spike", Creatures 1, saveFor Wisdom 3 8 Psychic true, more 1 8
      "moonbeam", Area, saveFor Constitution 2 10 Radiant true, more 1 10
      "prayer-of-healing", Creatures 5, Healing(Dice.d 2 8, false), more 1 8
      "scorching-ray",
      Creatures 3,
      SpellAttack
          { AttackSpell.Damage = hurt 2 6 Fire
            Rays = 3
            Melee = false
            OnHit = []
            Drain = false },
      ExtraRay
      "shatter", Area, saveFor Constitution 3 8 Thunder true, more 1 8
      "shining-smite", Creatures 1, onHit MeleeOrUnarmed (Some(hurt 2 6 Radiant)) 0 None, more 1 6
      "spiritual-weapon",
      Creatures 1,
      SpellAttack
          { AttackSpell.Damage =
              { hurt 1 8 Force with
                  AddModifier = true }
            Rays = 1
            Melee = true
            OnHit = []
            Drain = false },
      more 1 8
      "web", Area, saveOr Dexterity [ Restrained ], NoScaling
      // Level 3
      "call-lightning", Area, saveFor Dexterity 3 10 Lightning true, more 1 10
      "fear", Area, saveOr Wisdom [ Frightened ], NoScaling
      "fireball", Area, saveFor Dexterity 8 6 Fire true, more 1 6
      "hypnotic-pattern", Area, saveOr Wisdom [ Charmed; Incapacitated ], NoScaling
      "lightning-bolt", Area, saveFor Dexterity 8 6 Lightning true, more 1 6
      "mass-healing-word", Creatures 6, Healing(Dice.d 2 4, true), more 1 4
      "speak-with-plants", Area, Narrated, NoScaling
      "spirit-guardians", Area, saveFor Wisdom 3 8 Radiant true, more 1 8
      "stinking-cloud", Area, saveOr Constitution [ Poisoned ], NoScaling
      "tiny-hut", Area, Narrated, NoScaling
      "vampiric-touch",
      Creatures 1,
      SpellAttack
          { AttackSpell.Damage = hurt 3 6 Necrotic
            Rays = 1
            Melee = true
            OnHit = []
            Drain = true },
      more 1 6 ]

/// Every SRD spell of levels 0 to 3, in level and then name order.
let spells: SpellData list =
    let byKey =
        effects
        |> List.map (fun (key, targets, effect, scaling) -> key, (targets, effect, scaling))
        |> Map.ofList

    rows
    |> List.map (fun row ->
        match byKey.TryFind row.Key with
        | Some(targets, effect, scaling) ->
            { row with
                Targets = targets
                Effect = effect
                Scaling = scaling }
        | None -> row)

let tryFind (key: string) = spells |> List.tryFind (fun spell -> spell.Key = key)

/// The spell is aimed against its targets (#119): a spell attack, a forced save, darts or a blow. Healing and narrated spells
/// are not (a narrated spell's harm, if any, is the story's).
let harms (spell: SpellData) =
    match spell.Effect with
    | SpellAttack _
    | ForcedSave _
    | OnHit _
    | AutoHit _ -> true
    | Healing _
    | Narrated -> false

/// The spell of this key, when it lands with a weapon's hit (#405).
let (|Carried|_|) (key: string) =
    tryFind key
    |> Option.bind (fun spell ->
        match spell.Effect with
        | OnHit hit -> Some(spell, hit)
        | _ -> None)

/// How long a spell lasts from a slot of this level. Hex and Hunter's Mark hold longer from a higher one (#360): "a
/// spell slot of level 2 (up to 4 hours), 3-4 (up to 8 hours), or 5+ (24 hours)", and for the Mark from level 3. The
/// other spells of levels 0 to 3 whose time grows (Bestow Curse, Major Image) are in nobody's picks.
let durationAt (spell: SpellData) (slotLevel: int) =
    match spell.Key, slotLevel with
    | ("hex" | "hunters-mark"), level when level >= 5 -> For(Hours 24)
    | ("hex" | "hunters-mark"), (3 | 4) -> For(Hours 8)
    | "hex", 2 -> For(Hours 4)
    | _ -> spell.Duration

// ---------- class spellcasting (the class features tables) ----------

type CasterKind =
    /// Bard, Cleric, Druid, Sorcerer, Wizard: the full spell-slot table.
    | FullCaster
    /// Paladin, Ranger: slots from level 1, up to level 5 spells.
    | HalfCaster
    /// Warlock: Pact Magic, a few slots all of one level, regained on a Short or Long Rest.
    | PactCaster

type ClassCasting =
    { Class: string
      Ability: Ability
      Kind: CasterKind
      Cantrips: int list // cantrips known at levels 1..20
      Prepared: int list } // prepared spells at levels 1..20

/// Spell slots of levels 1..9 at character levels 1..20 (Bard, Cleric, Druid, Sorcerer and Wizard tables).
let fullSlots: int list list =
    [ [ 2 ]
      [ 3 ]
      [ 4; 2 ]
      [ 4; 3 ]
      [ 4; 3; 2 ]
      [ 4; 3; 3 ]
      [ 4; 3; 3; 1 ]
      [ 4; 3; 3; 2 ]
      [ 4; 3; 3; 3; 1 ]
      [ 4; 3; 3; 3; 2 ]
      [ 4; 3; 3; 3; 2; 1 ]
      [ 4; 3; 3; 3; 2; 1 ]
      [ 4; 3; 3; 3; 2; 1; 1 ]
      [ 4; 3; 3; 3; 2; 1; 1 ]
      [ 4; 3; 3; 3; 2; 1; 1; 1 ]
      [ 4; 3; 3; 3; 2; 1; 1; 1 ]
      [ 4; 3; 3; 3; 2; 1; 1; 1; 1 ]
      [ 4; 3; 3; 3; 3; 1; 1; 1; 1 ]
      [ 4; 3; 3; 3; 3; 2; 1; 1; 1 ]
      [ 4; 3; 3; 3; 3; 2; 2; 1; 1 ] ]

/// Spell slots of levels 1..5 at character levels 1..20 (Paladin and Ranger tables).
let halfSlots: int list list =
    [ [ 2 ]
      [ 2 ]
      [ 3 ]
      [ 3 ]
      [ 4; 2 ]
      [ 4; 2 ]
      [ 4; 3 ]
      [ 4; 3 ]
      [ 4; 3; 2 ]
      [ 4; 3; 2 ]
      [ 4; 3; 3 ]
      [ 4; 3; 3 ]
      [ 4; 3; 3; 1 ]
      [ 4; 3; 3; 1 ]
      [ 4; 3; 3; 2 ]
      [ 4; 3; 3; 2 ]
      [ 4; 3; 3; 3; 1 ]
      [ 4; 3; 3; 3; 1 ]
      [ 4; 3; 3; 3; 2 ]
      [ 4; 3; 3; 3; 2 ] ]

/// Pact Magic (Warlock table): (slots, slot level) at character levels 1..20.
let pactSlots: (int * int) list =
    [ 1, 1
      2, 1
      2, 2
      2, 2
      2, 3
      2, 3
      2, 4
      2, 4
      2, 5
      2, 5
      3, 5
      3, 5
      3, 5
      3, 5
      3, 5
      3, 5
      4, 5
      4, 5
      4, 5
      4, 5 ]

let private fullPrepared = [ 4; 5; 6; 7; 9; 10; 11; 12; 14; 15; 16; 16; 17; 17; 18; 18; 19; 20; 21; 22 ]
let private halfPrepared = [ 2; 3; 4; 5; 6; 6; 7; 7; 9; 9; 10; 10; 11; 11; 12; 12; 14; 14; 15; 15 ]

/// Cantrips known: `first` from level 1, one more at levels 4 and 10.
let private cantrips first =
    List.init 20 (fun index -> first + (if index + 1 >= 4 then 1 else 0) + (if index + 1 >= 10 then 1 else 0))

let casting: ClassCasting list =
    [ { Class = "bard"
        Ability = Charisma
        Kind = FullCaster
        Cantrips = cantrips 2
        Prepared = fullPrepared }
      { Class = "cleric"
        Ability = Wisdom
        Kind = FullCaster
        Cantrips = cantrips 3
        Prepared = fullPrepared }
      { Class = "druid"
        Ability = Wisdom
        Kind = FullCaster
        Cantrips = cantrips 2
        Prepared = fullPrepared }
      { Class = "paladin"
        Ability = Charisma
        Kind = HalfCaster
        Cantrips = List.replicate 20 0
        Prepared = halfPrepared }
      { Class = "ranger"
        Ability = Wisdom
        Kind = HalfCaster
        Cantrips = List.replicate 20 0
        Prepared = halfPrepared }
      { Class = "sorcerer"
        Ability = Charisma
        Kind = FullCaster
        Cantrips = cantrips 4
        Prepared = [ 2; 4; 6; 7; 9; 10; 11; 12; 14; 15; 16; 16; 17; 17; 18; 18; 19; 20; 21; 22 ] }
      { Class = "warlock"
        Ability = Charisma
        Kind = PactCaster
        Cantrips = cantrips 2
        Prepared = [ 2; 3; 4; 5; 6; 7; 8; 9; 10; 10; 11; 11; 12; 12; 13; 13; 14; 14; 15; 15 ] }
      { Class = "wizard"
        Ability = Intelligence
        Kind = FullCaster
        Cantrips = cantrips 3
        Prepared = [ 4; 5; 6; 7; 9; 10; 11; 12; 14; 15; 16; 16; 17; 18; 19; 21; 22; 23; 24; 25 ] } ]

let tryCasting (classKey: string) = casting |> List.tryFind (fun entry -> entry.Class = classKey)

/// The spells code prepares for a class, best first: cantrips, then levelled spells (each taken once the character
/// has slots of its level). The wizard (#13) asks for no spells, so code picks them, like "of your choice" gear
/// (docs/rules-cuts.md): a mix of spells code resolves and the best known narrated ones.
let picks: Map<string, string list * string list> =
    Map.ofList
        [ "bard",
          ([ "vicious-mockery"; "starry-wisp"; "light"; "mage-hand"; "minor-illusion"; "prestidigitation" ],
           [ "healing-word"
             "dissonant-whispers"
             "hideous-laughter"
             "cure-wounds"
             "shatter"
             "hold-person"
             "thunderwave"
             "charm-person"
             "mass-healing-word"
             "hypnotic-pattern"
             "fear"
             "blindness-deafness"
             "invisibility"
             "faerie-fire"
             "sleep"
             "suggestion"
             "dispel-magic" ])
          "cleric",
          ([ "sacred-flame"; "guidance"; "light"; "thaumaturgy"; "spare-the-dying"; "mending" ],
           [ "cure-wounds"
             "guiding-bolt"
             "healing-word"
             "bless"
             "spiritual-weapon"
             "hold-person"
             "inflict-wounds"
             "shield-of-faith"
             "spirit-guardians"
             "mass-healing-word"
             "revivify"
             "prayer-of-healing"
             "lesser-restoration"
             "aid"
             "dispel-magic"
             "command"
             "sanctuary" ])
          "druid",
          ([ "produce-flame"; "starry-wisp"; "guidance"; "druidcraft"; "poison-spray"; "resistance" ],
           [ "cure-wounds"
             "healing-word"
             "entangle"
             "thunderwave"
             "moonbeam"
             "flaming-sphere"
             "faerie-fire"
             "goodberry"
             "call-lightning"
             "hold-person"
             "barkskin"
             "lesser-restoration"
             "dispel-magic"
             "pass-without-trace"
             "speak-with-animals"
             "fog-cloud"
             "revivify" ])
          "paladin",
          ([],
           [ "cure-wounds"
             "bless"
             "divine-smite"
             "shield-of-faith"
             "heroism"
             "command"
             "aid"
             "magic-weapon"
             "lesser-restoration"
             "find-steed"
             "revivify"
             "dispel-magic"
             "searing-smite" ])
          "ranger",
          ([],
           [ "hunters-mark"
             "cure-wounds"
             "entangle"
             "ensnaring-strike"
             "goodberry"
             "barkskin"
             "pass-without-trace"
             "spike-growth"
             "lesser-restoration"
             "conjure-animals"
             "revivify"
             "dispel-magic"
             "speak-with-animals" ])
          "sorcerer",
          ([ "fire-bolt"; "ray-of-frost"; "sorcerous-burst"; "shocking-grasp"; "light"; "mage-hand" ],
           [ "magic-missile"
             "burning-hands"
             "chromatic-orb"
             "scorching-ray"
             "sleep"
             "shatter"
             "hold-person"
             "fireball"
             "lightning-bolt"
             "misty-step"
             "hypnotic-pattern"
             "fear"
             "thunderwave"
             "web"
             "haste"
             "counterspell"
             "mage-armor" ])
          "warlock",
          ([ "eldritch-blast"; "chill-touch"; "mage-hand"; "minor-illusion"; "prestidigitation" ],
           [ "hex"
             "charm-person"
             "hideous-laughter"
             "mind-spike"
             "hold-person"
             "misty-step"
             "vampiric-touch"
             "hypnotic-pattern"
             "fear"
             "darkness"
             "invisibility"
             "counterspell"
             "dispel-magic"
             "suggestion"
             "fly" ])
          "wizard",
          ([ "fire-bolt"; "ray-of-frost"; "mage-hand"; "light"; "shocking-grasp"; "prestidigitation" ],
           [ "magic-missile"
             "sleep"
             "burning-hands"
             "mage-armor"
             "scorching-ray"
             "hold-person"
             "fireball"
             "web"
             "misty-step"
             "lightning-bolt"
             "thunderwave"
             "detect-magic"
             "shatter"
             "hypnotic-pattern"
             "counterspell"
             "fly"
             "identify"
             "invisibility"
             "dispel-magic"
             "haste"
             "chromatic-orb"
             "fear"
             "knock"
             "levitate"
             "tiny-hut" ]) ]
