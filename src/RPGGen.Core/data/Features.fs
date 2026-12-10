/// Class feature data from the System Reference Document 5.2.1 by Wizards of the Coast LLC
/// (https://www.dndbeyond.com/srd), licensed under CC-BY-4.0 (https://creativecommons.org/licenses/by/4.0/).
/// The class features of levels 1 to 3 that code plays (#27), the levels each class gains them at, and the columns of
/// the class feature tables that size their uses (Rages, Rage Damage, Second Wind, Focus Points, Martial Arts, Bardic
/// Die, Channel Divinity, Wild Shape, Favored Enemy, Sneak Attack). Transcribed by hand from the class descriptions;
/// tests in Core.Tests pin the columns against the text. Features left out are in docs/rules-cuts.md. F# data like
/// Srd.fs: typed, no IO in Core.
module RPGGen.Core.Features

/// A class feature code plays. Uses are `Resource`s named by `poolName`; using one is `Decide.useFeature`.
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
