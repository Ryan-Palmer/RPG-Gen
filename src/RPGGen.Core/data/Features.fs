/// Class feature data from the System Reference Document 5.2.1 by Wizards of the Coast LLC
/// (https://www.dndbeyond.com/srd), licensed under CC-BY-4.0 (https://creativecommons.org/licenses/by/4.0/).
/// The class features of levels 1 to 3 that code plays (#27) and those of level 5 (#600, #610), the levels each class gains them at, and the columns of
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
    | ExtraAttack
    | RecklessAttack
    | CunningAction
    | SteadyAim
    | UncannyDodge
    | DeflectAttacks
    | StunningStrike

/// The level each class gains each feature at (the class feature tables). Subclass features are not
/// played: no subclass is chosen (docs/rules-cuts.md).
let gained: (string * int * Feature) list =
    [ "barbarian", 1, Rage
      "barbarian", 1, UnarmoredDefense
      "barbarian", 2, DangerSense
      "barbarian", 2, RecklessAttack
      "barbarian", 5, ExtraAttack
      "bard", 1, BardicInspiration
      "bard", 2, JackOfAllTrades
      "cleric", 2, ChannelDivinity
      "druid", 2, WildShape
      "fighter", 1, SecondWind
      "fighter", 2, ActionSurge
      "fighter", 2, TacticalMind
      "fighter", 5, ExtraAttack
      "monk", 1, MartialArts
      "monk", 1, UnarmoredDefense
      "monk", 2, MonksFocus
      "monk", 2, UncannyMetabolism
      "monk", 3, DeflectAttacks
      "monk", 5, ExtraAttack
      "monk", 5, StunningStrike
      "paladin", 1, LayOnHands
      "paladin", 2, PaladinsSmite
      "paladin", 3, ChannelDivinity
      "paladin", 5, ExtraAttack
      "ranger", 1, FavoredEnemy
      "ranger", 5, ExtraAttack
      "rogue", 1, SneakAttack
      "rogue", 2, CunningAction
      "rogue", 3, SteadyAim
      "rogue", 5, UncannyDodge
      "sorcerer", 1, InnateSorcery
      "warlock", 2, MagicalCunning
      "wizard", 1, ArcaneRecovery ]

/// Whether a class has a feature at a level.
let has (classKey: string option) (level: int) (feature: Feature) =
    match classKey with
    | None -> false
    | Some key -> gained |> List.exists (fun (owner, from, owned) -> owner = key && owned = feature && level >= from)

/// Whether a class gets an Ability Score Improvement at this level (#600): 4, 8, 12 and 16, a fighter also 6 and 14, a
/// rogue also 10. The Epic Boon of level 19 is a feat, and there are none here.
let improvesAt (classKey: string option) (level: int) =
    match classKey, level with
    | Some _, (4 | 8 | 12 | 16)
    | Some "fighter", (6 | 14)
    | Some "rogue", 10 -> true
    | _ -> false

/// A feature that nobody can use here (docs/rules-cuts.md, #27).
let unplayed (feature: Feature) =
    match feature with
    | WildShape -> true
    | _ -> false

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
let private actionSurges (level: int) = if level >= 17 then 2 else 1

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
    | MonksFocus
    | StunningStrike -> Some Pools.focusPoints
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
    | ExtraAttack
    | RecklessAttack
    | CunningAction
    | SteadyAim
    | UncannyDodge
    | DeflectAttacks
    | SneakAttack -> None

/// How many uses a feature gives and when they come back, for a class at a level (Charisma sizes Bardic
/// Inspiration). None for a feature with no uses or one the class lacks at that level.
let private uses (classKey: string) (level: int) (abilities: AbilityScores) (feature: Feature) : Resource option =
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
        | ExtraAttack
        | RecklessAttack
        | CunningAction
        | SteadyAim
        | UncannyDodge
        | DeflectAttacks
        // Paid from the Monk's Focus.
        | StunningStrike
        | SneakAttack -> None

/// A feature's name, and what it does for this class at this level in one plain line for the hero's sheet (#595).
let told (classKey: string) (level: int) (feature: Feature) : string * string =
    let noRules = "This game has no rules for it."

    match feature with
    | Rage ->
        "Rage",
        $"Strength blows do {rageDamageAt level} more damage, feats of Strength come easier, and blades, blows, bites and arrows do half harm. It lasts ten minutes, with no spells, and cannot start in heavy armour."
    | UnarmoredDefense when classKey = "monk" ->
        "Unarmored Defense", "With no armour and no shield, Wisdom adds to Armour Class."
    | UnarmoredDefense -> "Unarmored Defense", "With no armour, Constitution adds to Armour Class."
    | DangerSense -> "Danger Sense", "Advantage on Dexterity saving throws."
    | BardicInspiration ->
        "Bardic Inspiration",
        $"Gives a friend a d{bardicDieAt level}, which adds to the next check that they fail, or to a save against a danger that is no spell and no breath. It lasts an hour."
    | JackOfAllTrades -> "Jack of All Trades", "A little skill in everything: half proficiency where there is none."
    | ChannelDivinity when classKey = "paladin" ->
        "Channel Divinity", "Divine Sense: feel what is holy or unholy near by."
    | ChannelDivinity ->
        "Channel Divinity",
        "Divine Spark heals a friend or burns a foe. Turn Undead holds back the undead that fail a saving throw, for a minute or until they are hurt"
        + (if level >= 5 then ", and burns them." else ".")
    | WildShape -> "Wild Shape", noRules
    | SecondWind -> "Second Wind", "Regains 1d10 hit points and one more for each level, and still leaves time to act."
    | ActionSurge ->
        "Action Surge", "In a fight, one more act in the same turn: strike again, or strike and try something."
    | ExtraAttack ->
        "Extra Attack",
        "In a fight, two blows with each attack, but only one with a crossbow or with a lone weapon that is thrown. When the first fells a foe, the second goes at another in reach."
    | TacticalMind ->
        "Tactical Mind", "A use of Second Wind adds 1d10 to a failed check. It is spent only when that turns the check."
    | MartialArts ->
        "Martial Arts",
        $"With no armour and no shield, bare hands do 1d{martialArtsDie level} damage, by Strength or Dexterity, and add a blow to each turn's attack."
    | MonksFocus ->
        "Monk's Focus",
        "In a fight, each point gives Flurry of Blows (two extra strikes in place of one; ask for it in your own words), Patient Defense (harder to hit) or Step of the Wind (away with no parting blow)."
    | UncannyMetabolism ->
        "Uncanny Metabolism", "When a fight begins with Focus spent, all of it comes back, with some hit points."
    | LayOnHands -> "Lay on Hands", "Heals by touch, from this store of hit points. Five of them end a poisoning."
    | PaladinsSmite -> "Paladin's Smite", "Casts Divine Smite without a slot."
    | FavoredEnemy -> "Favored Enemy", "Casts Hunter's Mark without a slot."
    | SneakAttack ->
        "Sneak Attack",
        $"{sneakAttackDice level}d6 more damage, once a turn, with a dagger, a rapier or the like, or a bow. It needs Advantage, or a friend beside the foe and no Disadvantage."
    | InnateSorcery ->
        "Innate Sorcery", "For a minute, spell attacks have Advantage and spells are harder to resist by one."
    | MagicalCunning -> "Magical Cunning", "A quiet minute of ritual brings back half the pact slots."
    | RecklessAttack ->
        "Reckless Attack",
        "Strike with Advantage, by Strength. Until the next turn, attacks on the barbarian have Advantage too."
    | CunningAction -> "Cunning Action", "Leaves a fight with no parting blow, whatever else they did that turn."
    | SteadyAim -> "Steady Aim", "Stands still to take aim: Advantage on the next blow of the turn."
    | UncannyDodge -> "Uncanny Dodge", "The first hit in each round does half its harm."
    | DeflectAttacks ->
        "Deflect Attacks",
        $"The first hit in each round by a weapon, a claw or a fist does 1d10 less harm, and less again by Dexterity and level ({level})."
    | StunningStrike ->
        "Stunning Strike", "Spends Focus on a hit: a foe that fails its save is stunned until the monk's next turn."
    | ArcaneRecovery -> "Arcane Recovery", "The first short rest after a slot is spent brings some slots back."

/// Features of the SRD's levels 1 to 5 that nobody has here (docs/rules-cuts.md), by the names a player may ask about.
/// Not Scholar, Druidic or Thieves' Cant: those words are the story's too.
let notInGame =
    [ "Fighting Style"
      "Weapon Mastery"
      "Primal Knowledge"
      "Fast Movement"
      "Divine Order"
      "Primal Order"
      "Wild Companion"
      "Wild Resurgence"
      "Tactical Shift"
      "Unarmored Movement"
      "Slow Fall"
      "Faithful Steed"
      "Deft Explorer"
      "Cunning Strike"
      "Font of Magic"
      "Sorcery Points"
      "Metamagic"
      "Sorcerous Restoration"
      "Eldritch Invocations"
      "Memorize Spell"
      "Ritual Adept"
      "Subclass"
      "Feats" ]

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
    /// No action of its own (Action Surge): played beside the member's action, and a Bonus Action too.
    | NoAction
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
type Usable =
    { Key: string
      Name: string
      Feature: Feature
      Classes: string list
      Timing: Timing
      Aim: Aim
      Cue: string }

let private channelCue = @"channel(?:s|ing)?\s+(?:\w+\s+)?divinity"

/// The features the model may ask for: the seven of #27 that are used, with Channel Divinity's and Monk's Focus's
/// options (Sneak Attack is applied by code). Bonus Action or action from each feature's SRD 5.2.1 text.
let usable: Usable list =
    let entry key name feature classes timing aim cue =
        { Key = key
          Name = name
          Feature = feature
          Classes = classes
          Timing = timing
          Aim = aim
          Cue = cue }

    [ entry "rage" "Rage" Rage [] BonusAction Self @"rages?|raging|enrage[sd]?"
      entry "second-wind" "Second Wind" SecondWind [] BonusAction Self @"second\s+wind"
      entry "action-surge" "Action Surge" ActionSurge [] NoAction Self @"action\s+surg(?:e|es|ing)"
      entry "reckless-attack" "Reckless Attack" RecklessAttack [] NoAction Foe @"reckless(?:ly)?"
      entry
          "steady-aim"
          "Steady Aim"
          SteadyAim
          []
          BonusAction
          Foe
          @"steady\s+aim|(?:tak(?:e|es|ing)|stead(?:y|ies|ying))\s+(?:\w+\s+){0,2}aim"
      entry "stunning-strike" "Stunning Strike" StunningStrike [] NoAction Foe @"stun(?:s|ning)?"
      entry "innate-sorcery" "Innate Sorcery" InnateSorcery [] BonusAction Self @"innate\s+sorcery"
      entry "magical-cunning" "Magical Cunning" MagicalCunning [] FullAction Self @"magical\s+cunning"
      entry
          "bardic-inspiration"
          "Bardic Inspiration"
          BardicInspiration
          []
          BonusAction
          Another
          @"bardic|inspir(?:e|es|ed|ing|ation)"
      entry
          "lay-on-hands"
          "Lay on Hands"
          LayOnHands
          []
          BonusAction
          Anyone
          @"lay(?:s|ing)?\s+(?:on\s+(?:of\s+)?hands|(?:\w+\s+)?hands?\s+(?:on|upon))"
      entry
          "divine-spark"
          "Divine Spark"
          ChannelDivinity
          [ "cleric" ]
          FullAction
          Another
          $@"divine\s+spark|{channelCue}"
      entry
          "turn-undead"
          "Turn Undead"
          ChannelDivinity
          [ "cleric" ]
          FullAction
          Self
          $@"turn(?:s|ing)?\s+(?:back\s+)?(?:the\s+)?undead|{channelCue}"
      entry "divine-sense" "Divine Sense" ChannelDivinity [ "paladin" ] BonusAction Self $@"divine\s+sense|{channelCue}"
      entry "flurry-of-blows" "Flurry of Blows" MonksFocus [] BonusAction Foe @"flurry"
      entry "patient-defense" "Patient Defense" MonksFocus [] BonusAction Self @"patient\s+defen[cs]e"
      entry "step-of-the-wind" "Step of the Wind" MonksFocus [] BonusAction Self @"step\s+of\s+the\s+wind" ]

/// Used with a blow, and nothing by itself (#610).
let isWithBlow (entry: Usable) =
    match entry.Feature with
    | RecklessAttack
    | SteadyAim
    | StunningStrike -> true
    | _ -> false

let tryUsable (key: string) = usable |> List.tryFind (fun entry -> entry.Key = key)

/// Whether a class at a level can use this (the class has the feature, and it is that class's option).
let canUse (classKey: string option) (level: int) (entry: Usable) =
    has classKey level entry.Feature
    && (entry.Classes.IsEmpty || classKey |> Option.exists (fun key -> List.contains key entry.Classes))

/// Whether a Resource name is a feature-use pool (spent by using the feature, never by an op).
let isPool (name: string) = gained |> List.exists (fun (_, _, feature) -> poolName feature = Some name)
