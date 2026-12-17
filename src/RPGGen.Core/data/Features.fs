/// Class feature data from the System Reference Document 5.2.1 by Wizards of the Coast LLC
/// (https://www.dndbeyond.com/srd), licensed under CC-BY-4.0 (https://creativecommons.org/licenses/by/4.0/).
/// The class features of levels 1 to 3 that code plays (#27), the levels each class gains them at, and the columns of
/// the class feature tables that size their uses (Rages, Rage Damage, Second Wind, Focus Points, Martial Arts, Bardic
/// Die, Channel Divinity, Wild Shape, Favored Enemy, Sneak Attack). Transcribed by hand from the class descriptions;
/// tests in Core.Tests pin the columns against the text. Features left out are in docs/rules-cuts.md. F# data like
/// Srd.fs: typed, no IO in Core.
module RPGGen.Core.Features

/// A class feature code plays. Uses are `Resource`s named by `poolName`; using one is `UseFeature.useFeature`.
type Feature =
    | Rage
    | UnarmoredDefense
    | DangerSense
    | BardicInspiration
    | JackOfAllTrades
    | ChannelDivinity
    | WildShape
    | SecondWind
    | ActionSurge
    | TacticalMind
    | MartialArts
    | MonksFocus
    | UncannyMetabolism
    | LayOnHands
    | PaladinsSmite
    | FavoredEnemy
    | SneakAttack
    | InnateSorcery
    | MagicalCunning
    | ArcaneRecovery

/// The level each class gains each feature at (the class feature tables, levels 1 to 3). Subclass features are not
/// played: no subclass is chosen (docs/rules-cuts.md).
let gained: (string * int * Feature) list =
    [ "barbarian", 1, Rage
      "barbarian", 1, UnarmoredDefense
      "barbarian", 2, DangerSense
      "bard", 1, BardicInspiration
      "bard", 2, JackOfAllTrades
      "cleric", 2, ChannelDivinity
      "druid", 2, WildShape
      "fighter", 1, SecondWind
      "fighter", 2, ActionSurge
      "fighter", 2, TacticalMind
      "monk", 1, MartialArts
      "monk", 1, UnarmoredDefense
      "monk", 2, MonksFocus
      "monk", 2, UncannyMetabolism
      "paladin", 1, LayOnHands
      "paladin", 2, PaladinsSmite
      "paladin", 3, ChannelDivinity
      "ranger", 1, FavoredEnemy
      "rogue", 1, SneakAttack
      "sorcerer", 1, InnateSorcery
      "warlock", 2, MagicalCunning
      "wizard", 1, ArcaneRecovery ]

/// Whether a class has a feature at a level.
let has (classKey: string option) (level: int) (feature: Feature) =
    match classKey with
    | None -> false
    | Some key -> gained |> List.exists (fun (owner, from, owned) -> owner = key && owned = feature && level >= from)

let private atLevel (table: int list) (level: int) = table[max 1 (min 20 level) - 1]

// ---------- the class table columns, levels 1 to 20 ----------

/// Barbarian Features: Rages.
let rages = [ 2; 2; 3; 3; 3; 4; 4; 4; 4; 4; 4; 5; 5; 5; 5; 5; 6; 6; 6; 6 ]

/// Barbarian Features: Rage Damage.
let rageDamage = [ 2; 2; 2; 2; 2; 2; 2; 2; 3; 3; 3; 3; 3; 3; 3; 4; 4; 4; 4; 4 ]

/// Fighter Features: Second Wind.
let secondWind = [ 2; 2; 2; 3; 3; 3; 3; 3; 3; 4; 4; 4; 4; 4; 4; 4; 4; 4; 4; 4 ]

/// Monk Features: Martial Arts (the die's sides).
let martialArts = [ 6; 6; 6; 6; 8; 8; 8; 8; 8; 8; 10; 10; 10; 10; 10; 10; 12; 12; 12; 12 ]

/// Bard Features: Bardic Die (sides).
let bardicDie = [ 6; 6; 6; 6; 8; 8; 8; 8; 8; 10; 10; 10; 10; 10; 12; 12; 12; 12; 12; 12 ]

/// Cleric Features: Channel Divinity.
let clericChannelDivinity = [ 0; 2; 2; 2; 2; 3; 3; 3; 3; 3; 3; 3; 3; 3; 3; 3; 3; 4; 4; 4 ]

/// Paladin Features: Channel Divinity.
let paladinChannelDivinity = [ 0; 0; 2; 2; 2; 2; 2; 2; 2; 2; 3; 3; 3; 3; 3; 3; 3; 3; 3; 3 ]

/// Druid Features: Wild Shape.
let wildShape = [ 0; 2; 2; 2; 2; 3; 3; 3; 3; 3; 3; 3; 3; 3; 3; 3; 4; 4; 4; 4 ]

/// Ranger Features: Favored Enemy (free casts of Hunter's Mark).
let favoredEnemy = [ 2; 2; 2; 2; 3; 3; 3; 3; 4; 4; 4; 4; 5; 5; 5; 5; 6; 6; 6; 6 ]

/// Rogue Features: Sneak Attack, the number of d6s (1d6 at level 1, one more every odd level).
let sneakAttackDice (level: int) = (max 1 (min 20 level) + 1) / 2

/// Monk Features: Focus Points (none at level 1, then the Monk level).
let focusPoints (level: int) = if level >= 2 then min 20 level else 0

/// Action Surge: one use, two from level 17.
let actionSurges (level: int) = if level >= 17 then 2 else 1

let rageDamageAt level = atLevel rageDamage level
let martialArtsDie level = atLevel martialArts level
let bardicDieAt level = atLevel bardicDie level

// ---------- uses as Resources ----------

/// The Resource names of the feature-use pools.
module Pools =
    let rage = "rage"
    let bardicInspiration = "bardic-inspiration"
    let channelDivinity = "channel-divinity"
    let wildShape = "wild-shape"
    let secondWind = "second-wind"
    let actionSurge = "action-surge"
    let focusPoints = "focus-points"
    let uncannyMetabolism = "uncanny-metabolism"
    let layOnHands = "lay-on-hands"
    let paladinsSmite = "paladins-smite"
    let favoredEnemy = "favored-enemy"
    let innateSorcery = "innate-sorcery"
    let magicalCunning = "magical-cunning"
    let arcaneRecovery = "arcane-recovery"

/// The Resource name holding a feature's uses. Channel Divinity is one pool for the cleric and the paladin.
let poolName =
    function
    | Rage -> Some Pools.rage
    | BardicInspiration -> Some Pools.bardicInspiration
    | ChannelDivinity -> Some Pools.channelDivinity
    | WildShape -> Some Pools.wildShape
    | SecondWind -> Some Pools.secondWind
    | ActionSurge -> Some Pools.actionSurge
    | MonksFocus -> Some Pools.focusPoints
    | UncannyMetabolism -> Some Pools.uncannyMetabolism
    | LayOnHands -> Some Pools.layOnHands
    | PaladinsSmite -> Some Pools.paladinsSmite
    | FavoredEnemy -> Some Pools.favoredEnemy
    | InnateSorcery -> Some Pools.innateSorcery
    | MagicalCunning -> Some Pools.magicalCunning
    | ArcaneRecovery -> Some Pools.arcaneRecovery
    | UnarmoredDefense
    | DangerSense
    | JackOfAllTrades
    | TacticalMind
    | MartialArts
    | SneakAttack -> None

/// How many uses a feature gives and when they come back, for a class at a level (Charisma sizes Bardic
/// Inspiration). None for a feature with no uses or one the class lacks at that level.
let uses (classKey: string) (level: int) (abilities: AbilityScores) (feature: Feature) : Resource option =
    let pool size recharge =
        if size > 0 then
            Some
                { Current = size
                  Max = size
                  Recharge = recharge }
        else
            None

    if not (has (Some classKey) level feature) then
        None
    else
        match feature with
        | Rage -> pool (atLevel rages level) OneOnShortRest
        // "a number of times equal to your Charisma modifier (minimum of once)"; Font of Inspiration (level 5) brings
        // them back on a Short Rest too.
        | BardicInspiration ->
            pool (max 1 (Rules.modifier abilities.Cha)) (if level >= 5 then OnShortRest else OnLongRest)
        | ChannelDivinity ->
            let table = if classKey = "paladin" then paladinChannelDivinity else clericChannelDivinity
            pool (atLevel table level) OneOnShortRest
        | WildShape -> pool (atLevel wildShape level) OneOnShortRest
        | SecondWind -> pool (atLevel secondWind level) OneOnShortRest
        | ActionSurge -> pool (actionSurges level) OnShortRest
        | MonksFocus -> pool (focusPoints level) OnShortRest
        | UncannyMetabolism -> pool 1 OnLongRest
        // "a total number of Hit Points equal to five times your Paladin level"
        | LayOnHands -> pool (5 * min 20 level) OnLongRest
        | PaladinsSmite -> pool 1 OnLongRest
        | FavoredEnemy -> pool (atLevel favoredEnemy level) OnLongRest
        | InnateSorcery -> pool 2 OnLongRest
        | MagicalCunning -> pool 1 OnLongRest
        | ArcaneRecovery -> pool 1 OnLongRest
        | UnarmoredDefense
        | DangerSense
        | JackOfAllTrades
        | TacticalMind
        | MartialArts
        | SneakAttack -> None

/// Every feature-use pool a class has at a level, full.
let pools (classKey: string) (level: int) (abilities: AbilityScores) : Map<string, Resource> =
    gained
    |> List.map (fun (_, _, feature) -> feature)
    |> List.distinct
    |> List.choose (fun feature ->
        match poolName feature, uses classKey level abilities feature with
        | Some name, Some resource -> Some(name, resource)
        | _ -> None)
    |> Map.ofList

// ---------- features a player can ask for (#27; docs/design/class-features.md) ----------

/// When in a turn a feature is used (SRD 5.2.1).
type Timing =
    /// A Bonus Action: played beside the member's action in a round.
    | BonusAction
    /// An action (Divine Spark and Turn Undead are Magic actions): it is the member's action that round.
    | FullAction

/// Whom a use is aimed at.
type Aim =
    /// Nobody: the user's own.
    | Self
    /// Another creature (Bardic Inspiration, Divine Spark).
    | Another
    /// A creature, the user when none is given (Lay on Hands).
    | Anyone
    /// A foe to strike (Flurry of Blows).
    | Foe

/// A way of using a feature that the model may ask for by `Key`. `Cue` is a regular expression for the player's words
/// that name it (lower case, whole words); `Classes` narrows a feature two classes share (Channel Divinity).
/// `Unmistakable` is the part of the cue that can only mean the feature, so code refuses it for a member who lacks
/// the feature (#177, `ClassFeatures.refuseLacking`); None where the cue is also plain English ("flies into a rage",
/// "a second wind", "inspires", "a flurry of blows"), which the Interpreter is left to read.
type Usable =
    { Key: string
      Name: string
      Feature: Feature
      Classes: string list
      Timing: Timing
      Aim: Aim
      Cue: string
      Unmistakable: string option }

let private channelCue = @"channel(?:s|ing)?\s+(?:\w+\s+)?divinity"

/// Channel Divinity as a use, in any tense ("channeled", "channelling"), for the feature check alone: the model's cue
/// (`channelCue`) is unchanged, so no request changes.
let private channelUsed = @"channel(?:s|ed|led|ing|ling)?\s+(?:\w+\s+)?divinity"

/// A verb that uses a feature, then up to three words ("calls a divine spark", "sends his holy divine spark", "opens
/// her divine sense"): "sees a divine spark in the child's eyes" and "has a divine sense that" are not uses.
let private useVerb =
    @"(?:call(?:s|ed|ing)?|send(?:s|ing)?|sent|us(?:e|es|ed|ing)|channel(?:s|ed|led|ing|ling)?|invok(?:e|es|ed|ing)"
    + @"|summon(?:s|ed|ing)?|hurl(?:s|ed|ing)?|open(?:s|ed|ing)?)\s+(?:\w+\s+){0,3}?"

/// Turn Undead with its user as the subject: "turns undead", "turned undead", or "turn undead" after "I", "we" or "to"
/// ("tries to turn undead"). Not after a modal ("fears Bram will turn undead").
let private turningUndead = @"(?:turns|turning|turned|(?<=\b(?:I|we|to)\s+)turn)\s+undead"

/// Patient Defense as a use: after "uses", "spends (focus on)", "takes" or "falls back on", up to three words between.
/// "Settles into a patient defense" is a stance anyone may take (Ryan, 13 Dec: a rogue's is the Interpreter's).
let private patientDefenseUsed =
    @"(?:us(?:e|es|ed|ing)|spend(?:s|ing)?|spent|tak(?:e|es|ing)|took|fall(?:s|ing)?\s+back\s+on|fell\s+back\s+on)"
    + @"\s+(?:\w+\s+){0,3}?patient\s+defen[cs]e"

/// The words a clause break starts with: a lazy run of words may not cross one.
let private inClause = @"(?:(?!\b(?:and|then|while|but|as)\b)[^,.!?;:])*?"

/// Lay on Hands, for the feature check: the SRD's own words in any tense ("laid on hands"; not "laying on hands and
/// knees"), or both hands laid on someone "by faith" in the same clause (the `faith` group: `ClassFeatures.lacking`
/// leaves it to the Interpreter for a member who can heal by a spell, Ryan 13 Dec). Hands laid on "to heal" or "to
/// mend" are first aid as often ("lays both hands on Mira's wound to heal it"), so they are left to the Interpreter.
let private layingOnCue =
    @"(?:lay(?:s|ing)?|laid)\s+on\s+(?:of\s+)?hands(?!\s+and\s+(?:knees|feet))"
    + $@"|(?<faith>(?:lay(?:s|ing)?|laid)\s+(?:\w+\s+)?hands\s+(?:on|upon)\b{inClause}\bby\s+faith)"

/// The features the model may ask for: the seven of #27 that are used, with Channel Divinity's and Monk's Focus's
/// options (Sneak Attack is applied by code). Bonus Action or action from each feature's SRD 5.2.1 text.
let usable: Usable list =
    let entry key name feature classes timing aim cue unmistakable =
        { Key = key
          Name = name
          Feature = feature
          Classes = classes
          Timing = timing
          Aim = aim
          Cue = cue
          Unmistakable = unmistakable }

    [ entry "rage" "Rage" Rage [] BonusAction Self @"rages?|raging|enrage[sd]?" None
      entry "second-wind" "Second Wind" SecondWind [] BonusAction Self @"second\s+wind" None
      entry
          "bardic-inspiration"
          "Bardic Inspiration"
          BardicInspiration
          []
          BonusAction
          Another
          @"bardic|inspir(?:e|es|ed|ing|ation)"
          (Some @"bardic\s+inspiration")
      entry
          "lay-on-hands"
          "Lay on Hands"
          LayOnHands
          []
          BonusAction
          Anyone
          @"lay(?:s|ing)?\s+(?:on\s+(?:of\s+)?hands|(?:\w+\s+)?hands?\s+(?:on|upon))"
          (Some layingOnCue)
      entry
          "divine-spark"
          "Divine Spark"
          ChannelDivinity
          [ "cleric" ]
          FullAction
          Another
          $@"divine\s+spark|{channelCue}"
          (Some $@"{useVerb}divine\s+spark(?!\s+of\b)|{channelUsed}")
      entry
          "turn-undead"
          "Turn Undead"
          ChannelDivinity
          [ "cleric" ]
          FullAction
          Self
          $@"turn(?:s|ing)?\s+(?:back\s+)?(?:the\s+)?undead|{channelCue}"
          (Some $@"{turningUndead}|{channelUsed}")
      entry
          "divine-sense"
          "Divine Sense"
          ChannelDivinity
          [ "paladin" ]
          BonusAction
          Self
          $@"divine\s+sense|{channelCue}"
          (Some $@"{useVerb}divine\s+sense|{channelUsed}")
      entry "flurry-of-blows" "Flurry of Blows" MonksFocus [] BonusAction Foe @"flurry" None
      entry
          "patient-defense"
          "Patient Defense"
          MonksFocus
          []
          BonusAction
          Self
          @"patient\s+defen[cs]e"
          (Some patientDefenseUsed)
      entry
          "step-of-the-wind"
          "Step of the Wind"
          MonksFocus
          []
          BonusAction
          Self
          @"step\s+of\s+the\s+wind"
          (Some @"step\s+of\s+the\s+wind") ]

let tryUsable (key: string) = usable |> List.tryFind (fun entry -> entry.Key = key)

/// Whether a class at a level can use this (the class has the feature, and it is that class's option).
let canUse (classKey: string option) (level: int) (entry: Usable) =
    has classKey level entry.Feature
    && (entry.Classes.IsEmpty || classKey |> Option.exists (fun key -> List.contains key entry.Classes))

/// Whether a Resource name is a feature-use pool (spent by using the feature, never by an op).
let isPool (name: string) = gained |> List.exists (fun (_, _, feature) -> poolName feature = Some name)
