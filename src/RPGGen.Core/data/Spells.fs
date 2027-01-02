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
    /// Damage that always hits, `darts` darts each dealing the dice (Magic Missile).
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
      Classes: string list // SRD class keys whose spell list has it
      Targets: Targets
      Effect: SpellEffect
      Scaling: Scaling }

let private spell key name level school castingTime range duration concentration classes =
    { Key = key
      Name = name
      Level = level
      School = school
      CastingTime = castingTime
      Range = range
      Duration = duration
      Concentration = concentration
      Classes = classes
      Targets = (if range = Self then SelfOnly else Area) // a Narrated spell may name anyone present
      Effect = Narrated
      Scaling = NoScaling }

/// The rows: key, name, level, school, casting time, range, duration, Concentration, classes.
let private rows =
    [ spell "acid-splash" "Acid Splash" 0 Evocation Action (Feet 60) Instantaneous false [ "sorcerer"; "wizard" ]
      spell
          "chill-touch"
          "Chill Touch"
          0
          Necromancy
          Action
          Touch
          Instantaneous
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
          [ "bard"; "sorcerer"; "wizard" ]
      spell "druidcraft" "Druidcraft" 0 Transmutation Action (Feet 30) Instantaneous false [ "druid" ]
      spell "eldritch-blast" "Eldritch Blast" 0 Evocation Action (Feet 120) Instantaneous false [ "warlock" ]
      spell
          "elementalism"
          "Elementalism"
          0
          Transmutation
          Action
          (Feet 30)
          Instantaneous
          false
          [ "druid"; "sorcerer"; "wizard" ]
      spell "fire-bolt" "Fire Bolt" 0 Evocation Action (Feet 120) Instantaneous false [ "sorcerer"; "wizard" ]
      spell "guidance" "Guidance" 0 Divination Action Touch (For(Minutes 1)) true [ "cleric"; "druid" ]
      spell "light" "Light" 0 Evocation Action Touch (For(Hours 1)) false [ "bard"; "cleric"; "sorcerer"; "wizard" ]
      spell
          "mage-hand"
          "Mage Hand"
          0
          Conjuration
          Action
          (Feet 30)
          (For(Minutes 1))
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
          [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell "produce-flame" "Produce Flame" 0 Conjuration BonusAction Self (For(Minutes 10)) false [ "druid" ]
      spell "ray-of-frost" "Ray of Frost" 0 Evocation Action (Feet 60) Instantaneous false [ "sorcerer"; "wizard" ]
      spell "resistance" "Resistance" 0 Abjuration Action Touch (For(Minutes 1)) true [ "cleric"; "druid" ]
      spell "sacred-flame" "Sacred Flame" 0 Evocation Action (Feet 60) Instantaneous false [ "cleric" ]
      spell "shillelagh" "Shillelagh" 0 Transmutation BonusAction Self (For(Minutes 1)) false [ "druid" ]
      spell "shocking-grasp" "Shocking Grasp" 0 Evocation Action Touch Instantaneous false [ "sorcerer"; "wizard" ]
      spell "sorcerous-burst" "Sorcerous Burst" 0 Evocation Action (Feet 120) Instantaneous false [ "sorcerer" ]
      spell "spare-the-dying" "Spare the Dying" 0 Necromancy Action (Feet 15) Instantaneous false [ "cleric"; "druid" ]
      spell "starry-wisp" "Starry Wisp" 0 Evocation Action (Feet 60) Instantaneous false [ "bard"; "druid" ]
      spell "thaumaturgy" "Thaumaturgy" 0 Transmutation Action (Feet 30) (For(Minutes 1)) false [ "cleric" ]
      spell
          "true-strike"
          "True Strike"
          0
          Divination
          Action
          Self
          Instantaneous
          false
          [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell "vicious-mockery" "Vicious Mockery" 0 Enchantment Action (Feet 60) Instantaneous false [ "bard" ]
      spell "alarm" "Alarm" 1 Abjuration (Longer(Minutes 1)) (Feet 30) (For(Hours 8)) false [ "ranger"; "wizard" ]
      spell
          "animal-friendship"
          "Animal Friendship"
          1
          Enchantment
          Action
          (Feet 30)
          (For(Hours 24))
          false
          [ "bard"; "druid"; "ranger" ]
      spell "bane" "Bane" 1 Enchantment Action (Feet 30) (For(Minutes 1)) true [ "bard"; "cleric"; "warlock" ]
      spell "bless" "Bless" 1 Enchantment Action (Feet 30) (For(Minutes 1)) true [ "cleric"; "paladin" ]
      spell "burning-hands" "Burning Hands" 1 Evocation Action Self Instantaneous false [ "sorcerer"; "wizard" ]
      spell
          "charm-person"
          "Charm Person"
          1
          Enchantment
          Action
          (Feet 30)
          (For(Hours 1))
          false
          [ "bard"; "druid"; "sorcerer"; "warlock"; "wizard" ]
      spell "chromatic-orb" "Chromatic Orb" 1 Evocation Action (Feet 90) Instantaneous false [ "sorcerer"; "wizard" ]
      spell "color-spray" "Color Spray" 1 Illusion Action Self Instantaneous false [ "bard"; "sorcerer"; "wizard" ]
      spell "command" "Command" 1 Enchantment Action (Feet 60) Instantaneous false [ "bard"; "cleric"; "paladin" ]
      spell
          "comprehend-languages"
          "Comprehend Languages"
          1
          Divination
          Action
          Self
          (For(Hours 1))
          false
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
          [ "cleric"; "druid"; "paladin"; "ranger" ]
      spell "disguise-self" "Disguise Self" 1 Illusion Action Self (For(Hours 1)) false [ "bard"; "sorcerer"; "wizard" ]
      spell "dissonant-whispers" "Dissonant Whispers" 1 Enchantment Action (Feet 60) Instantaneous false [ "bard" ]
      spell "divine-favor" "Divine Favor" 1 Transmutation BonusAction Self (For(Minutes 1)) false [ "paladin" ]
      spell "divine-smite" "Divine Smite" 1 Evocation BonusAction Self Instantaneous false [ "paladin" ]
      spell "ensnaring-strike" "Ensnaring Strike" 1 Conjuration BonusAction Self (For(Minutes 1)) true [ "ranger" ]
      spell "entangle" "Entangle" 1 Conjuration Action (Feet 90) (For(Minutes 1)) true [ "druid"; "ranger" ]
      spell
          "expeditious-retreat"
          "Expeditious Retreat"
          1
          Transmutation
          BonusAction
          Self
          (For(Minutes 10))
          true
          [ "sorcerer"; "warlock"; "wizard" ]
      spell "faerie-fire" "Faerie Fire" 1 Evocation Action (Feet 60) (For(Minutes 1)) true [ "bard"; "druid" ]
      spell "false-life" "False Life" 1 Necromancy Action Self Instantaneous false [ "sorcerer"; "wizard" ]
      spell
          "feather-fall"
          "Feather Fall"
          1
          Transmutation
          Reaction
          (Feet 60)
          (For(Minutes 1))
          false
          [ "bard"; "sorcerer"; "wizard" ]
      spell "find-familiar" "Find Familiar" 1 Conjuration (Longer(Hours 1)) (Feet 10) Instantaneous false [ "wizard" ]
      spell "floating-disk" "Floating Disk" 1 Conjuration Action (Feet 30) (For(Hours 1)) false [ "wizard" ]
      spell
          "fog-cloud"
          "Fog Cloud"
          1
          Conjuration
          Action
          (Feet 120)
          (For(Hours 1))
          true
          [ "druid"; "ranger"; "sorcerer"; "wizard" ]
      spell "goodberry" "Goodberry" 1 Conjuration Action Self (For(Hours 24)) false [ "druid"; "ranger" ]
      spell "grease" "Grease" 1 Conjuration Action (Feet 60) (For(Minutes 1)) false [ "sorcerer"; "wizard" ]
      spell "guiding-bolt" "Guiding Bolt" 1 Evocation Action (Feet 120) (For(Rounds 1)) false [ "cleric" ]
      spell
          "healing-word"
          "Healing Word"
          1
          Abjuration
          BonusAction
          (Feet 60)
          Instantaneous
          false
          [ "bard"; "cleric"; "druid" ]
      spell "hellish-rebuke" "Hellish Rebuke" 1 Evocation Reaction (Feet 60) Instantaneous false [ "warlock" ]
      spell "heroism" "Heroism" 1 Enchantment Action Touch (For(Minutes 1)) true [ "bard"; "paladin" ]
      spell "hex" "Hex" 1 Enchantment BonusAction (Feet 90) (For(Hours 1)) true [ "warlock" ]
      spell
          "hideous-laughter"
          "Hideous Laughter"
          1
          Enchantment
          Action
          (Feet 30)
          (For(Minutes 1))
          true
          [ "bard"; "warlock"; "wizard" ]
      spell "hunters-mark" "Hunter's Mark" 1 Divination BonusAction (Feet 90) (For(Hours 1)) true [ "ranger" ]
      spell "ice-knife" "Ice Knife" 1 Conjuration Action (Feet 60) Instantaneous false [ "druid"; "sorcerer"; "wizard" ]
      spell "identify" "Identify" 1 Divination (Longer(Minutes 1)) Touch Instantaneous false [ "bard"; "wizard" ]
      spell
          "illusory-script"
          "Illusory Script"
          1
          Illusion
          (Longer(Minutes 1))
          Touch
          (For(Days 10))
          false
          [ "bard"; "warlock"; "wizard" ]
      spell "inflict-wounds" "Inflict Wounds" 1 Necromancy Action Touch Instantaneous false [ "cleric" ]
      spell
          "jump"
          "Jump"
          1
          Transmutation
          BonusAction
          Touch
          (For(Minutes 1))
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
          [ "bard"; "druid"; "ranger"; "wizard" ]
      spell "mage-armor" "Mage Armor" 1 Abjuration Action Touch (For(Hours 8)) false [ "sorcerer"; "wizard" ]
      spell "magic-missile" "Magic Missile" 1 Evocation Action (Feet 120) Instantaneous false [ "sorcerer"; "wizard" ]
      spell
          "protection-from-evil-and-good"
          "Protection from Evil and Good"
          1
          Abjuration
          Action
          Touch
          (For(Minutes 10))
          true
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
          [ "sorcerer"; "wizard" ]
      spell "sanctuary" "Sanctuary" 1 Abjuration BonusAction (Feet 30) (For(Minutes 1)) false [ "cleric" ]
      spell "searing-smite" "Searing Smite" 1 Evocation BonusAction Self (For(Minutes 1)) false [ "paladin" ]
      spell "shield" "Shield" 1 Abjuration Reaction Self (For(Rounds 1)) false [ "sorcerer"; "wizard" ]
      spell
          "shield-of-faith"
          "Shield of Faith"
          1
          Abjuration
          BonusAction
          (Feet 60)
          (For(Minutes 10))
          true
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
          [ "bard"; "sorcerer"; "wizard" ]
      spell "sleep" "Sleep" 1 Enchantment Action (Feet 60) (For(Minutes 1)) true [ "bard"; "sorcerer"; "wizard" ]
      spell
          "speak-with-animals"
          "Speak with Animals"
          1
          Divination
          Action
          Self
          (For(Minutes 10))
          false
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
          [ "bard"; "warlock"; "wizard" ]
      spell "acid-arrow" "Acid Arrow" 2 Evocation Action (Feet 90) Instantaneous false [ "wizard" ]
      spell
          "aid"
          "Aid"
          2
          Abjuration
          Action
          (Feet 30)
          (For(Hours 8))
          false
          [ "bard"; "cleric"; "druid"; "paladin"; "ranger" ]
      spell "alter-self" "Alter Self" 2 Transmutation Action Self (For(Hours 1)) true [ "sorcerer"; "wizard" ]
      spell
          "animal-messenger"
          "Animal Messenger"
          2
          Enchantment
          Action
          (Feet 30)
          (For(Hours 24))
          false
          [ "bard"; "druid"; "ranger" ]
      spell "arcane-lock" "Arcane Lock" 2 Abjuration Action Touch UntilDispelled false [ "wizard" ]
      spell "arcanists-magic-aura" "Arcanist's Magic Aura" 2 Illusion Action Touch (For(Hours 24)) false [ "wizard" ]
      spell "augury" "Augury" 2 Divination (Longer(Minutes 1)) Self Instantaneous false [ "cleric"; "druid"; "wizard" ]
      spell "barkskin" "Barkskin" 2 Transmutation BonusAction Touch (For(Hours 1)) false [ "druid"; "ranger" ]
      spell
          "blindness-deafness"
          "Blindness/Deafness"
          2
          Transmutation
          Action
          (Feet 120)
          (For(Minutes 1))
          false
          [ "bard"; "cleric"; "sorcerer"; "wizard" ]
      spell "blur" "Blur" 2 Illusion Action Self (For(Minutes 1)) true [ "sorcerer"; "wizard" ]
      spell "calm-emotions" "Calm Emotions" 2 Enchantment Action (Feet 60) (For(Minutes 1)) true [ "bard"; "cleric" ]
      spell
          "continual-flame"
          "Continual Flame"
          2
          Evocation
          Action
          Touch
          UntilDispelled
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
          [ "bard"; "druid"; "sorcerer"; "wizard" ]
      spell "enthrall" "Enthrall" 2 Enchantment Action (Feet 60) (For(Minutes 1)) true [ "bard"; "warlock" ]
      spell "find-steed" "Find Steed" 2 Conjuration Action (Feet 30) Instantaneous false [ "paladin" ]
      spell "find-traps" "Find Traps" 2 Divination Action (Feet 120) Instantaneous false [ "cleric"; "druid"; "ranger" ]
      spell "flame-blade" "Flame Blade" 2 Evocation BonusAction Self (For(Minutes 10)) true [ "druid"; "sorcerer" ]
      spell
          "flaming-sphere"
          "Flaming Sphere"
          2
          Evocation
          Action
          (Feet 60)
          (For(Minutes 1))
          true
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
          [ "druid"; "ranger"; "sorcerer"; "wizard" ]
      spell "heat-metal" "Heat Metal" 2 Transmutation Action (Feet 60) (For(Minutes 1)) true [ "bard"; "druid" ]
      spell
          "hold-person"
          "Hold Person"
          2
          Enchantment
          Action
          (Feet 60)
          (For(Minutes 1))
          true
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
          [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell "knock" "Knock" 2 Transmutation Action (Feet 60) Instantaneous false [ "bard"; "sorcerer"; "wizard" ]
      spell
          "lesser-restoration"
          "Lesser Restoration"
          2
          Abjuration
          BonusAction
          Touch
          Instantaneous
          false
          [ "bard"; "cleric"; "druid"; "paladin"; "ranger" ]
      spell "levitate" "Levitate" 2 Transmutation Action (Feet 60) (For(Minutes 10)) true [ "sorcerer"; "wizard" ]
      spell
          "locate-animals-or-plants"
          "Locate Animals or Plants"
          2
          Divination
          Action
          Self
          Instantaneous
          false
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
          [ "sorcerer"; "warlock"; "wizard" ]
      spell "moonbeam" "Moonbeam" 2 Evocation Action (Feet 120) (For(Minutes 1)) true [ "druid" ]
      spell "pass-without-trace" "Pass without Trace" 2 Abjuration Action Self (For(Hours 1)) true [ "druid"; "ranger" ]
      spell
          "phantasmal-force"
          "Phantasmal Force"
          2
          Illusion
          Action
          (Feet 60)
          (For(Minutes 1))
          true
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
          [ "warlock"; "wizard" ]
      spell "rope-trick" "Rope Trick" 2 Transmutation Action Touch (For(Hours 1)) false [ "wizard" ]
      spell "scorching-ray" "Scorching Ray" 2 Evocation Action (Feet 120) Instantaneous false [ "sorcerer"; "wizard" ]
      spell
          "see-invisibility"
          "See Invisibility"
          2
          Divination
          Action
          Self
          (For(Hours 1))
          false
          [ "bard"; "sorcerer"; "wizard" ]
      spell "shatter" "Shatter" 2 Evocation Action (Feet 60) Instantaneous false [ "bard"; "sorcerer"; "wizard" ]
      spell "shining-smite" "Shining Smite" 2 Transmutation BonusAction Self (For(Minutes 1)) true [ "paladin" ]
      spell "silence" "Silence" 2 Illusion Action (Feet 120) (For(Minutes 10)) true [ "bard"; "cleric"; "ranger" ]
      spell
          "spider-climb"
          "Spider Climb"
          2
          Transmutation
          Action
          Touch
          (For(Hours 1))
          true
          [ "sorcerer"; "warlock"; "wizard" ]
      spell "spike-growth" "Spike Growth" 2 Transmutation Action (Feet 150) (For(Minutes 10)) true [ "druid"; "ranger" ]
      spell "spiritual-weapon" "Spiritual Weapon" 2 Evocation BonusAction (Feet 60) (For(Minutes 1)) true [ "cleric" ]
      spell
          "suggestion"
          "Suggestion"
          2
          Enchantment
          Action
          (Feet 30)
          (For(Hours 8))
          true
          [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell "warding-bond" "Warding Bond" 2 Abjuration Action Touch (For(Hours 1)) false [ "cleric"; "paladin" ]
      spell "web" "Web" 2 Conjuration Action (Feet 60) (For(Hours 1)) true [ "sorcerer"; "wizard" ]
      spell
          "zone-of-truth"
          "Zone of Truth"
          2
          Enchantment
          Action
          (Feet 60)
          (For(Minutes 10))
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
          [ "cleric"; "wizard" ]
      spell "beacon-of-hope" "Beacon of Hope" 3 Abjuration Action (Feet 30) (For(Minutes 1)) true [ "cleric" ]
      spell "bestow-curse" "Bestow Curse" 3 Necromancy Action Touch (For(Minutes 1)) true [ "bard"; "cleric"; "wizard" ]
      spell "blink" "Blink" 3 Transmutation Action Self (For(Minutes 1)) false [ "sorcerer"; "wizard" ]
      spell "call-lightning" "Call Lightning" 3 Conjuration Action (Feet 120) (For(Minutes 10)) true [ "druid" ]
      spell
          "clairvoyance"
          "Clairvoyance"
          3
          Divination
          (Longer(Minutes 10))
          (Miles 1)
          (For(Minutes 10))
          true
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
          [ "bard"; "cleric"; "druid"; "paladin"; "ranger"; "sorcerer"; "warlock"; "wizard" ]
      spell "fear" "Fear" 3 Illusion Action Self (For(Minutes 1)) true [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell "fireball" "Fireball" 3 Evocation Action (Feet 150) Instantaneous false [ "sorcerer"; "wizard" ]
      spell "fly" "Fly" 3 Transmutation Action Touch (For(Minutes 10)) true [ "sorcerer"; "warlock"; "wizard" ]
      spell
          "gaseous-form"
          "Gaseous Form"
          3
          Transmutation
          Action
          Touch
          (For(Hours 1))
          true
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
          [ "bard"; "cleric"; "wizard" ]
      spell "haste" "Haste" 3 Transmutation Action (Feet 30) (For(Minutes 1)) true [ "sorcerer"; "wizard" ]
      spell
          "hypnotic-pattern"
          "Hypnotic Pattern"
          3
          Illusion
          Action
          (Feet 120)
          (For(Minutes 1))
          true
          [ "bard"; "sorcerer"; "warlock"; "wizard" ]
      spell "lightning-bolt" "Lightning Bolt" 3 Evocation Action Self Instantaneous false [ "sorcerer"; "wizard" ]
      spell
          "magic-circle"
          "Magic Circle"
          3
          Abjuration
          (Longer(Minutes 1))
          (Feet 10)
          (For(Hours 1))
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
          [ "cleric"; "druid"; "ranger" ]
      spell "nondetection" "Nondetection" 3 Abjuration Action Touch (For(Hours 8)) false [ "bard"; "ranger"; "wizard" ]
      spell "phantom-steed" "Phantom Steed" 3 Illusion (Longer(Minutes 1)) (Feet 30) (For(Hours 1)) false [ "wizard" ]
      spell
          "plant-growth"
          "Plant Growth"
          3
          Transmutation
          Action
          (Feet 150)
          Instantaneous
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
          [ "cleric"; "druid"; "paladin"; "ranger" ]
      spell "sending" "Sending" 3 Divination Action Unlimited Instantaneous false [ "bard"; "cleric"; "wizard" ]
      spell
          "sleet-storm"
          "Sleet Storm"
          3
          Conjuration
          Action
          (Feet 150)
          (For(Minutes 1))
          true
          [ "druid"; "sorcerer"; "wizard" ]
      spell "slow" "Slow" 3 Transmutation Action (Feet 120) (For(Minutes 1)) true [ "bard"; "sorcerer"; "wizard" ]
      spell
          "speak-with-dead"
          "Speak with Dead"
          3
          Necromancy
          Action
          (Feet 10)
          (For(Minutes 10))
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
          [ "bard"; "druid"; "ranger" ]
      spell "spirit-guardians" "Spirit Guardians" 3 Conjuration Action Self (For(Minutes 10)) true [ "cleric" ]
      spell
          "stinking-cloud"
          "Stinking Cloud"
          3
          Conjuration
          Action
          (Feet 90)
          (For(Minutes 1))
          true
          [ "bard"; "sorcerer"; "wizard" ]
      spell "tiny-hut" "Tiny Hut" 3 Evocation (Longer(Minutes 1)) Self (For(Hours 8)) false [ "bard"; "wizard" ]
      spell
          "tongues"
          "Tongues"
          3
          Divination
          Action
          Touch
          (For(Hours 1))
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
          [ "cleric"; "druid"; "ranger"; "sorcerer" ]
      spell "wind-wall" "Wind Wall" 3 Evocation Action (Feet 120) (For(Minutes 1)) true [ "druid"; "ranger" ] ]

// ---------- effects code resolves ----------

let private hurt count sides damageType =
    { Dice = Dice.d count sides
      Type = damageType
      AddModifier = false }

/// One attack roll at range for the damage.
let private strike (damage: SpellDamage) =
    { AttackSpell.Damage = damage
      Rays = 1
      Melee = false
      OnHit = []
      Drain = false }

let private ranged count sides damageType = SpellAttack(strike (hurt count sides damageType))

let private melee count sides damageType =
    SpellAttack
        { strike (hurt count sides damageType) with
            Melee = true }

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
      // Each that fails is outlined (`CastSpell.laid`, #610).
      "faerie-fire", Area, saveOr Dexterity [], NoScaling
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
          { strike (hurt 2 8 Poison) with
              OnHit = [ Poisoned ] },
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
          { strike
                { hurt 3 6 Fire with
                    AddModifier = true } with
              Melee = true },
      more 1 6
      "flaming-sphere", Creatures 1, saveFor Dexterity 2 6 Fire true, more 1 6
      "hold-person", Creatures 1, saveOr Wisdom [ Paralyzed ], ExtraTarget
      "mind-spike", Creatures 1, saveFor Wisdom 3 8 Psychic true, more 1 8
      "moonbeam", Area, saveFor Constitution 2 10 Radiant true, more 1 10
      "prayer-of-healing", Creatures 5, Healing(Dice.d 2 8, false), more 1 8
      "scorching-ray", Creatures 3, SpellAttack { strike (hurt 2 6 Fire) with Rays = 3 }, ExtraRay
      "shatter", Area, saveFor Constitution 3 8 Thunder true, more 1 8
      "shining-smite", Creatures 1, onHit MeleeOrUnarmed (Some(hurt 2 6 Radiant)) 0 None, more 1 6
      "spiritual-weapon",
      Creatures 1,
      SpellAttack
          { strike
                { hurt 1 8 Force with
                    AddModifier = true } with
              Melee = true },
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
          { strike (hurt 3 6 Necrotic) with
              Melee = true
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

/// The SRD's Ritual spells of levels 1 to 3 ("Action or Ritual" in SRD 5.2.1): cast with no slot, in ten minutes more
/// (`CastSpell.castLanding`).
let rituals =
    set
        [ "alarm"
          "comprehend-languages"
          "detect-magic"
          "detect-poison-and-disease"
          "find-familiar"
          "floating-disk"
          "identify"
          "illusory-script"
          "purify-food-and-drink"
          "speak-with-animals"
          "unseen-servant"
          "animal-messenger"
          "augury"
          "gentle-repose"
          "locate-animals-or-plants"
          "magic-mouth"
          "silence"
          "meld-into-stone"
          "phantom-steed"
          "tiny-hut"
          "water-breathing"
          "water-walk" ]

/// Without the one spell that code refuses, so that no hero is offered it (#360, #610).
let castable (known: Set<string>) = known.Remove "revivify"

/// What a `Narrated` spell does, in one plain line for the hero's sheet (#595): each that code can prepare. Numbers only
/// where code plays them (`CastSpell.laid`, #610). The Resolver is not sent these.
let told: Map<string, string> =
    // What a fight's dice know nothing of.
    let story text = text + " The story tells the rest: it changes no dice."

    Map.ofList
        [ "druidcraft", "A small sign of nature: a flower opens, a breeze stirs, the sky hints at tomorrow."
          "guidance", "Adds 1d4 to one friend's ability checks for a minute."
          "light", "Makes a thing shine like a torch."
          "mage-hand", "A ghostly hand that fetches, opens or moves a light thing from afar."
          "minor-illusion", "A sound or a still image that is not really there."
          "spare-the-dying", "Keeps one who is dying alive: they are stable, and still unconscious."
          "thaumaturgy", "A small wonder: a booming voice, a trembling floor, flames that change colour."
          "prestidigitation", "A small trick: light a candle, clean a coat, chill a drink."
          "mending", "Joins a break or a tear in one thing."
          "resistance", story "A touch that helps a friend to shrug off harm."
          "bless", "For a minute, three friends add 1d4 to their attacks and saving throws."
          "command", story "One word that a creature must obey."
          "detect-magic", "Shows where there is magic close by."
          "faerie-fire", "Outlines in light all who fail a Dexterity saving throw: attacks on them have Advantage."
          "fog-cloud", story "A bank of thick fog that hides all inside it."
          "goodberry", "A handful of berries, each a day's food."
          "heroism",
          "Fills a friend with courage: for a minute, each of their turns in a fight begins with a few temporary hit points."
          "hex",
          "A curse on one creature: each hit by the caster does 1d6 more harm. When it falls, the next one hit is cursed."
          "hunters-mark",
          "Marks one quarry: each hit by the ranger does 1d6 more harm. When it falls, the next one hit is marked."
          "identify", "Tells what a magic thing is and how to use it."
          "mage-armor", "For eight hours, adds 3 to the Armour Class of somebody who wears no armour."
          "sanctuary",
          "For a minute, a foe must pass a Wisdom saving throw to attack one friend, or it turns to another. It ends when that friend attacks, does harm or casts a spell."
          "shield-of-faith", "For ten minutes, adds 2 to one creature's Armour Class."
          "speak-with-animals", "Talk with beasts, and understand them."
          "aid", "Gives three friends 5 temporary hit points; one who has fallen gets up."
          "barkskin", "For an hour, one creature's Armour Class is at least 17."
          "darkness", story "Magical darkness that no common light can pierce."
          "find-steed", story "Calls a loyal spirit in the shape of a steed."
          "invisibility",
          "For an hour, one friend is unseen: attacks on them have Disadvantage, and their own has Advantage. It ends when they attack, do harm or cast a spell."
          "knock", "Opens what is locked, barred or stuck, with a loud knock."
          "lesser-restoration", "Ends one ill effect: blinded, paralysed, poisoned or deafened."
          "levitate", story "Lifts a creature or a thing slowly into the air."
          "magic-weapon", "For an hour, one friend's weapon adds 1 to its attacks and its damage."
          "misty-step", story "A step through silver mist to a place in sight."
          "pass-without-trace", "For an hour, adds 10 to the party's Stealth checks."
          "spike-growth", story "Turns the ground into hidden thorns."
          "suggestion", story "A reasonable-sounding idea that a creature feels it must follow."
          "conjure-animals", story "Calls a pack of spirit animals to help."
          "dispel-magic", story "Ends a spell that is at work on a creature or a thing."
          "fly", story "Gives a creature flight."
          "haste",
          "For a minute, adds 2 to one friend's Armour Class, gives Advantage on Dexterity saving throws, and adds a blow to their attack each turn."
          "tiny-hut", "A dome of force that shelters the party for the night." ]

/// What is seen as each spell is cast, and where it is (#670): one line that the Narrator and the painter's brief are
/// given for a spell cast on a page (`CastsSeen`), so that neither has to guess from the name. Our own words, from the SRD's
/// descriptions. Never a number or a rule.
let looks: Map<string, string> =
    Map.ofList
        [ "acid-splash",
          "A bubble of green acid flies from the caster's fingers and bursts over its target, spattering liquid that fizzes and smokes."
          "chill-touch",
          "Pale grave-cold vapour wraps the caster's hand as it reaches out to touch the target, and frost whitens that spot."
          "dancing-lights",
          "Small glowing orbs float free in the air away from the caster, drifting apart or together and lighting the ground beneath them."
          "druidcraft",
          "A small natural sign appears close by, away from the caster's body: a bud opens, leaves stir, or a tiny weather omen hovers."
          "eldritch-blast",
          "A crackling beam of violet-black energy lances from the caster's outstretched hand straight to a distant target and strikes it."
          "elementalism",
          "A puff of wind, sprinkle of dust, lick of flame or swirl of water stirs in the air a short way from the caster."
          "fire-bolt",
          "A mote of bright fire shoots from the caster's hand across the gap and bursts on the target in sparks."
          "guidance",
          "A faint warm glimmer settles on the brow and shoulders of the companion whom the caster has just touched."
          "light",
          "The touched object shines brightly, as if lit from within, throwing clear coloured light over walls, faces and floor around it."
          "mage-hand",
          "A ghostly, see-through hand, joined to no arm, floats free in the air beside the thing it moves, well away from the caster."
          "mending",
          "Under the caster's fingertips, the edges of a crack or tear draw together until the broken thing is whole again."
          "message",
          "One person across the room tilts an ear as though to a whisper, while the caster murmurs behind a pointing finger."
          "minor-illusion",
          "A small motionless picture of an object appears on the spot chosen, apart from the caster, looking solid but silent and unchanging."
          "poison-spray",
          "A cloud of sickly green mist puffs from the caster's outstretched hand and rolls over the creature a short way off."
          "prestidigitation",
          "A tiny trick happens nearby: a wick lights, a stain vanishes, sparks fizz or a little trinket appears in the caster's palm."
          "produce-flame",
          "A flickering flame rests in the caster's open palm, burning nothing there and casting warm orange light around."
          "ray-of-frost",
          "A thin blue-white beam streaks from the caster's finger to the target, leaving rime where it strikes."
          "resistance",
          "A thin faint sheen of protective light clings to the skin and clothes of the companion the caster touches."
          "sacred-flame",
          "Radiant fire drops from above onto the target where it stands, wrapping it in white-gold light; the caster stays back."
          "shillelagh",
          "The wooden club or staff in the caster's grip takes on green-tinged light, its grain thickening with gnarled, living strength."
          "shocking-grasp",
          "Blue sparks leap along the caster's fingers as the hand touches the target, which jerks amid small forks of lightning."
          "sorcerous-burst",
          "A knot of raw, shifting energy hurtles from the caster's hand and breaks apart against the target in a sudden flare."
          "spare-the-dying",
          "Soft pale light gathers over the fallen one's chest, and their breathing grows steady while they lie still."
          "starry-wisp",
          "A tiny star-bright mote flies from the caster to the target and clings there, leaving it glowing softly."
          "thaumaturgy",
          "Something uncanny happens away from the caster: a door swings, the floor shudders, candle flames turn a strange colour, or a voice booms."
          "true-strike",
          "The weapon in the caster's grip flashes with a keen white gleam as it swings or flies at the foe."
          "vicious-mockery",
          "The caster jeers at a creature some distance off, which flinches and clutches its head; no beam or flame crosses between them."
          "alarm",
          "A faint shimmer passes once over the warded doorway or patch of ground and fades, leaving it looking exactly as before."
          "animal-friendship",
          "Some paces from the caster, a beast lowers its head, ears softening, and gazes calmly their way."
          "bane", "Dim shadowy wisps curl about the heads of the cursed creatures, who falter and look uneasy."
          "bless", "A gentle golden glow settles over the chosen companions, each standing a little straighter."
          "burning-hands",
          "A fan of roaring flame spreads forward from the caster's two outstretched hands, filling the space just in front."
          "charm-person",
          "Smiling as if at an old friend, the person's face softens toward the caster; no light or shape appears."
          "chromatic-orb",
          "A fist-sized sphere of swirling elemental colour forms above the caster's palm and hurtles at the target."
          "color-spray",
          "A dazzling fan of flashing many-coloured light bursts from the caster's hand, washing over everyone just ahead."
          "command",
          "At one sharp word from the caster, a creature stiffens and starts to obey; the air between them stays clear."
          "comprehend-languages",
          "Unfamiliar writing or strange speech suddenly makes sense to the caster, whose face brightens with understanding; the air shows nothing."
          "create-or-destroy-water",
          "Clean water pours into an open vessel or falls as brief rain, or else standing water and fog vanish away."
          "cure-wounds",
          "Warm soft light spreads from the caster's palm where it rests on the hurt one, and cuts and bruises close."
          "detect-evil-and-good",
          "Quite still, the caster searches about with narrowed eyes, sensing what others cannot; nothing new appears anywhere."
          "detect-magic",
          "Faint coloured halos show around enchanted things and creatures, while the caster looks from one to another."
          "detect-poison-and-disease",
          "Food, drink and creatures nearby get an intent, knowing look from the caster; air and objects stay unchanged."
          "disguise-self",
          "The caster's own face, body and clothing now appear to be those of a different person of similar shape."
          "dissonant-whispers",
          "One creature claps hands over its ears and recoils from a sound nobody else hears; the caster murmurs at a distance."
          "divine-favor",
          "A soft holy radiance kindles along the caster's weapon and gauntleted hand as they murmur a brief prayer."
          "divine-smite",
          "Brilliant white-gold light bursts from the caster's weapon at the instant it strikes, flaring across the foe."
          "ensnaring-strike",
          "Thorny green vines erupt where the weapon lands and coil tightly around the struck creature's legs and body."
          "entangle",
          "Thick roots and grasping weeds burst from the ground across a wide patch, twisting around the ankles of those standing there."
          "expeditious-retreat",
          "The caster's legs move with uncanny speed, cloak streaming and dust kicking up behind their heels."
          "faerie-fire",
          "Blue, green or violet light traces the outline of creatures and things in the chosen patch, making them glow in the gloom."
          "false-life", "A dim grey flush passes over the caster, who draws a deep breath and stands looking sturdier."
          "feather-fall",
          "The falling ones slow suddenly and drift gently downward, hair and cloaks floating about them in the air."
          "find-familiar",
          "A small spirit takes the shape of a living animal, appearing on the ground or perch a few steps from the caster."
          "floating-disk",
          "A flat, round, faintly shimmering plate of force hovers at waist height beside the caster, ready to carry a load."
          "fog-cloud",
          "A dense rounded bank of grey fog billows up at a distant spot, swallowing everything inside it from view."
          "goodberry", "A small handful of plump, glossy berries appears in the caster's cupped hand."
          "grease",
          "A slick, glistening coat of grease spreads across a square of floor away from the caster, shining wetly."
          "guiding-bolt",
          "A streak of radiant light flashes from the caster to the foe, which stays haloed in pale glimmering light."
          "healing-word",
          "The caster calls out a word across the distance, and a soft golden light blooms over the wounded companion."
          "hellish-rebuke",
          "Green flames suddenly wreathe the creature that hurt the caster, flaring around it for a moment."
          "heroism", "Chin lifted and eyes bright, the touched companion stands surrounded by a faint warm radiance."
          "hex", "A dim, smoky sigil flickers above the chosen creature while the caster mutters and points from afar."
          "hideous-laughter",
          "The victim doubles over in helpless laughter and topples to the ground, while the caster points from some way off."
          "hunters-mark",
          "The caster fixes a steady, narrowed gaze on one quarry at a distance; no mark that others can see appears on it."
          "ice-knife",
          "A jagged dagger of ice flies from the caster's hand and shatters on the target in a burst of glittering shards."
          "identify",
          "Small glowing symbols drift briefly over the surface of an object that the caster holds close and touches."
          "illusory-script",
          "Fresh ink shimmers faintly on the parchment under the writer's careful strokes, then settles into ordinary-looking letters."
          "inflict-wounds",
          "Dark smoky energy coils round the caster's hand as it presses against the target, which recoils in pain."
          "jump",
          "The touched creature crouches and springs in one enormous leap, sailing high over gaps and obstacles."
          "longstrider",
          "One tap on a companion's leg, and that companion strides off with a long, light, brisk, tireless pace."
          "mage-armor",
          "A translucent skin of faintly glowing force settles close around the touched person, over their ordinary clothes."
          "magic-missile",
          "Glowing darts of bluish force leap from the caster's fingertips, curve through the air and slam into their targets."
          "protection-from-evil-and-good",
          "A faint, clear ward of holy light turns slowly around the companion the caster has touched."
          "purify-food-and-drink",
          "A brief clean shimmer runs through the food and drink set nearby, leaving it fresh and wholesome to look at."
          "ray-of-sickness",
          "A greenish ray of foul energy shoots from the caster's hand and strikes the target, which turns pale and queasy."
          "sanctuary",
          "A soft, barely visible veil of pale light surrounds the protected one, standing apart from the caster."
          "searing-smite",
          "The weapon flares with orange fire as it hits, and flames keep licking over the struck creature."
          "shield",
          "The barrier itself cannot be seen; a blow or missile stops short in empty air just before the caster."
          "shield-of-faith",
          "A shimmering field of silvery light surrounds the chosen companion, following every movement they make."
          "silent-image",
          "A lifelike picture of an object or creature stands where the caster chose, apart from them, moving without any sound."
          "sleep",
          "The targets' eyelids droop, their knees give way and they slump down drowsily where they stand, some way from the caster."
          "speak-with-animals",
          "The caster crouches and exchanges chirps, grunts or soft sounds with a beast, both plainly attentive to each other."
          "thunderwave",
          "A booming shockwave rushes outward from the caster, hurling dust, loose things and nearby creatures away."
          "unseen-servant",
          "Nobody is visible: an object lifts, a cloth wipes or a door opens by itself, a short way from the caster."
          "acid-arrow",
          "A gleaming green arrow of acid streaks from the caster's hand and splashes over the target, hissing and smoking."
          "aid",
          "A warm surge of light passes over the chosen companions, who stand taller with renewed colour in their faces."
          "alter-self",
          "The caster's body visibly changes: gills and webbed fingers, natural claws, or a wholly different face and frame."
          "animal-messenger",
          "Head cocked at the caster's hand, a tiny beast listens intently, then scurries or flutters away on its errand."
          "arcane-lock",
          "Glowing lines run briefly round the edges of the touched door, lid or window as it seals shut."
          "arcanists-magic-aura",
          "A faint ripple crosses the thing or person under the caster's passing hand and leaves no visible change."
          "augury",
          "Marked sticks, bones or cards lie scattered on the ground while the caster bends over them, reading how they fell."
          "barkskin",
          "Rough brown bark spreads over the touched creature's skin, covering arms, neck and cheeks in a woody hide."
          "blindness-deafness",
          "The victim blinks with clouded eyes or clutches at useless ears, groping about, far from the caster."
          "blur",
          "The caster's own body wavers and smears in outline, hard to fix the eye upon while standing in place."
          "calm-emotions",
          "Raised fists lower and tense faces relax among a group some distance off, as a hush settles over them."
          "continual-flame",
          "A bright, heatless flame springs from the touched object and burns steadily without blackening or consuming it."
          "darkness",
          "A great ball of solid black fills a space, swallowing all light and hiding whatever stands inside it."
          "darkvision", "Eyes that the caster has just touched open wide and calmly search the deepest shadows."
          "detect-thoughts",
          "The caster gazes hard at another's face, brow furrowed in concentration, while nothing visible passes between them."
          "dragons-breath",
          "The touched creature opens its mouth and breathes out a broad cone of fire, frost, lightning, acid or poison."
          "enhance-ability",
          "A brief glow of vigour sweeps over the touched creature, who suddenly moves and stands with striking new assurance."
          "enlarge-reduce",
          "The chosen creature or object swells a whole size larger, or shrinks a size smaller, with whatever it wears."
          "enthrall",
          "The onlookers turn toward the speaking caster and stare, wholly absorbed, heedless of everything else around them."
          "find-steed",
          "A large, noble mount spirit appears on open ground near the caster, solid, alert and ready to be ridden."
          "find-traps",
          "The caster scans floors and walls with a wary, knowing look; no glow or outline appears on anything."
          "flame-blade",
          "A curved blade made entirely of fire burns in the caster's free hand, shedding fierce light around them."
          "flaming-sphere",
          "A rolling ball of fire, nearly as tall as a person, sits on the ground apart from the caster, scorching where it passes."
          "gentle-repose",
          "A calm, fresh, peaceful look comes over the still body at the caster's touch, as though untouched by time."
          "gust-of-wind",
          "A fierce straight blast of wind roars from the caster, flattening grass, whipping cloaks and pushing creatures back."
          "heat-metal",
          "A metal object some way off glows red-hot, and whoever holds or wears it writhes and tries to fling it down."
          "hold-person",
          "The victim freezes rigid mid-motion, eyes wide and limbs locked, while the caster reaches toward them from afar."
          "invisibility",
          "The touched creature vanishes from sight together with everything it carries, leaving only footprints and disturbed dust."
          "knock", "A loud rap booms from the barred or locked thing the caster points at, and its bolts slide back."
          "lesser-restoration",
          "Cool light passes over the ailing one, whose eyes clear and stiff limbs loosen beneath the caster's hand."
          "levitate",
          "A creature or object rises straight up off the ground and hangs in mid-air, unsupported, below the caster's raised hand."
          "locate-animals-or-plants",
          "With closed eyes the caster turns, then points firmly in one direction, with nothing visible to guide them."
          "locate-object",
          "The caster turns slowly on the spot and then points the way toward the thing sought, sensing it unseen."
          "magic-mouth",
          "A mouth shape ripples once across the surface of an object as the caster speaks closely to it, then hides."
          "magic-weapon", "A steady bluish sheen runs along the touched weapon from grip to tip and lingers there."
          "mind-spike",
          "The target winces and grips its temples as if stabbed by thought; no visible blow or bolt reaches it."
          "mirror-image",
          "Three identical copies of the caster shift and overlap around them, copying every gesture so the real one is hidden."
          "misty-step", "A puff of silvery mist swallows the caster, who steps out of another puff some distance away."
          "moonbeam",
          "A tall silvery column of moonlight shines down onto one patch of ground, well apart from the caster."
          "pass-without-trace",
          "Soft shadow and hush gather about the caster's companions, whose steps leave no prints behind them."
          "phantasmal-force",
          "The victim stares and flails at something that only it can see; the spot looks empty to everyone else."
          "prayer-of-healing",
          "The caster kneels praying among the wounded for a long while, and gentle light gradually rests on each of them."
          "protection-from-poison",
          "Clean pale light washes briefly over the veins and skin of a companion under the caster's touch."
          "ray-of-enfeeblement",
          "A murky beam of draining energy shoots from the caster to the foe, whose shoulders sag and grip weakens."
          "rope-trick",
          "A rope stands straight up by itself, its top vanishing into an unseen opening in the empty air above."
          "scorching-ray", "Separate lances of orange fire stream from the caster's hand to strike one foe or several."
          "see-invisibility",
          "The caster's eyes gleam faintly and follow ghostly, see-through shapes that other people cannot make out."
          "shatter",
          "A sudden ringing crash erupts at a point away from the caster, cracking stone, glass and wood around it."
          "shining-smite",
          "The weapon strikes with a burst of radiance, and the struck creature stays lit brightly from head to foot."
          "silence",
          "A wide invisible sphere of utter quiet settles away from the caster: mouths move and things fall without any sound."
          "spider-climb",
          "The touched creature walks up a wall or across a ceiling on hands and feet, clinging without any rope."
          "spike-growth",
          "Hard thorns and sharp points sprout across a wide stretch of ground, hidden among the ordinary earth and plants."
          "spiritual-weapon",
          "A glowing spectral weapon floats by itself in the air near the foe, held by no hand, far from the caster."
          "suggestion",
          "The caster speaks softly and earnestly to someone, who nods thoughtfully and turns to do as asked."
          "warding-bond",
          "A thin thread of pale light briefly links the matching rings worn by the caster and one companion."
          "web",
          "Thick sticky white strands stretch between walls, floor and anything nearby, filling a large space away from the caster."
          "zone-of-truth",
          "A space looks entirely unchanged, though people inside it hesitate, mouths half open, before answering honestly."
          "animate-dead",
          "Old bones or a lifeless body near the caster stir, rise jerkily upright and stand waiting for orders."
          "beacon-of-hope",
          "A warm dawn-coloured radiance rests on the chosen companions, whose faces lift with fresh resolve."
          "bestow-curse",
          "The caster's hand, trailing dark vapour, touches the victim, over whom a dim shadow settles and stays."
          "blink",
          "The caster suddenly winks out of sight, leaving bare floor, and later reappears close to where they stood."
          "call-lightning",
          "A low dark storm cloud gathers high overhead, and a fork of lightning strikes down to the ground beneath it."
          "clairvoyance",
          "The caster sits with eyes closed and head tilted, watching or hearing a far place that nobody here can see."
          "conjure-animals",
          "A large, translucent pack of spirit beasts appears on open ground away from the caster, prowling and shimmering together."
          "counterspell",
          "The caster thrusts out a hand at another spellcaster, whose gathering magic sputters, breaks into sparks and dies."
          "create-food-and-water",
          "Plain hearty food and clean filled containers of water appear on the ground or table near the caster."
          "daylight", "A huge globe of bright sunlight bursts out from a chosen spot, driving away shadows all around."
          "dispel-magic",
          "The caster gestures at a magical effect some way off, which frays into drifting motes and is gone."
          "fear",
          "The creatures in front of the caster recoil with wide eyes, dropping what they hold and scrambling away from dreadful phantoms."
          "fireball",
          "A bright streak darts from the caster's finger to a far point and blossoms into a huge roaring burst of flame."
          "fly",
          "The touched creature rises from the ground and soars freely through the air, clothes rippling, with no wings."
          "gaseous-form",
          "The touched creature, with all it carries, turns into a drifting, shapeless cloud of mist hovering above the floor."
          "glyph-of-warding",
          "The caster traces a glowing symbol on a surface or inside a book, and the lines fade almost out of sight."
          "haste",
          "The touched or chosen creature moves in a swift blur, faint after-images trailing behind each quick motion."
          "hypnotic-pattern",
          "Twisting, weaving ribbons of brilliant colour hang in the air far off, and those nearby stare, dazed and motionless."
          "lightning-bolt",
          "A blinding straight line of lightning rips forward from the caster's outstretched hand through everything in its path."
          "magic-circle",
          "Glowing runes form a wide ring on the floor, with a faint upright shimmer rising from its edge."
          "major-image",
          "A large, convincing scene or creature stands apart from the caster, moving, sounding and smelling as if truly there."
          "mass-healing-word",
          "Small soft lights bloom over several wounded companions at a distance as the caster calls out once."
          "meld-into-stone",
          "The caster steps into a block or face of stone and disappears within it, leaving the rock smooth."
          "nondetection",
          "Glittering dust sprinkled over the touched person or thing settles, fades and leaves no visible sign."
          "phantom-steed",
          "A saddled, shadowy, faintly see-through horse stands on the ground near the caster, ready to gallop."
          "plant-growth",
          "Grass, shrubs and vines surge up thick and tall over a wide area, choking every path through it."
          "protection-from-energy",
          "A thin coloured sheen matching fire, frost, lightning, acid or thunder spreads over the touched creature."
          "remove-curse",
          "A dark haze lifts off the afflicted one or object and disperses as the caster's hand rests there."
          "revivify",
          "Golden light floods into the dead one's chest beneath the caster's pressed hands, and they draw a sudden breath."
          "sending",
          "Speaking quietly into empty air with a faraway look, the caster tilts their head as though hearing a reply."
          "sleet-storm",
          "Freezing rain and sleet lash down inside a wide tall column away from the caster, icing the ground."
          "slow",
          "The chosen creatures move sluggishly, each step and swing dragging, while everything around them goes on at normal speed."
          "speak-with-dead",
          "The still corpse's lips part and move as it answers, eyes blank, while the caster questions it from close by."
          "speak-with-plants",
          "Nearby leaves, stems and branches bend and rustle toward the caster, moving without any wind as they reply."
          "spirit-guardians",
          "Glowing ghostly spirits wheel all around the caster at arm's reach and beyond, moving wherever the caster goes."
          "stinking-cloud",
          "A thick rounded cloud of yellow vapour fills a distant space, and those inside retch and stagger."
          "tiny-hut",
          "A smooth dome of force, opaque from outside, stands over the resting party and the caster inside it."
          "tongues", "Strangers' faces light up in understanding as the touched companion speaks to them fluently."
          "vampiric-touch",
          "Shadow wreathes the caster's gripping hand, and dim red-black wisps flow from the foe back along that arm."
          "water-breathing",
          "Bubbles rise around the chosen companions as they stand or swim underwater, breathing calmly after the caster's touch."
          "water-walk",
          "Across the surface of water or mud walk the chosen companions, feet resting on top without sinking."
          "wind-wall",
          "A tall, wide curtain of rushing wind rises from the ground, visible by the leaves, dust and grit whirling upward." ]

/// Told spells whose work code does (`CastSpell.laid`): a boon, a curse, a mending.
let played =
    set
        [ "aid"
          "barkskin"
          "bless"
          "guidance"
          "haste"
          "heroism"
          "hex"
          "hunters-mark"
          "invisibility"
          "lesser-restoration"
          "mage-armor"
          "magic-weapon"
          "pass-without-trace"
          "sanctuary"
          "shield-of-faith"
          "spare-the-dying" ]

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

/// Curses that the caster lays on a foe. They only change numbers, so `harms` does not know them.
let curses = set [ "hex"; "hunters-mark" ]

/// Told spells that are cast against somebody.
let private toldHarms =
    set
        [ "bane"
          "bestow-curse"
          "calm-emotions"
          "enthrall"
          "heat-metal"
          "phantasmal-force"
          "ray-of-enfeeblement"
          "slow" ]

/// Cast for the party, and not against somebody.
let isBoon (spell: SpellData) = not (harms spell || toldHarms.Contains spell.Key)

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

/// The spells a class always has prepared, each from a class level (SRD 5.2.1 "Always-Prepared Spells": such a spell
/// "doesn't count against the number of spells on that list", #404): Druidic, Paladin's Smite, Faithful Steed and Favored
/// Enemy. None of them is in `picks`. The others in the SRD come from a subclass or are above spell level 3.
let alwaysPrepared: Map<string, (int * string) list> =
    Map.ofList
        [ "druid", [ 1, "speak-with-animals" ]
          "paladin", [ 2, "divine-smite"; 5, "find-steed" ]
          "ranger", [ 1, "hunters-mark" ] ]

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
             "fog-cloud" ])
          "paladin",
          ([],
           [ "cure-wounds"
             "bless"
             "shield-of-faith"
             "heroism"
             "searing-smite"
             "aid"
             "magic-weapon"
             "lesser-restoration"
             "dispel-magic"
             "command" ])
          "ranger",
          ([],
           [ "cure-wounds"
             "entangle"
             "ensnaring-strike"
             "goodberry"
             "barkskin"
             "pass-without-trace"
             "spike-growth"
             "lesser-restoration"
             "conjure-animals"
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
