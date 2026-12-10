namespace RPGGen.Core

/// Minutes since the story began.
[<Struct>]
type GameTime = GameTime of int

type AbilityScores =
    { Str: int
      Dex: int
      Con: int
      Int: int
      Wis: int
      Cha: int }

type Hp = { Current: int; Max: int; Temp: int }

/// Alive and well, down at 0 HP (unconscious; death saves arrive in Phase 5), or dead. Characters are never removed.
type Life =
    | Alive
    | Down
    | Dead

type CharacterKind =
    | PlayerCharacter
    | NonPlayer

/// An attack line as a stat block gives it (NPCs; PCs' attacks come from their weapons).
type AttackProfile =
    { Name: string
      ToHit: int
      Damage: Dice
      DamageType: DamageType
      Ranged: bool }

/// A character sheet. `Visual` is frozen at creation: it feeds every illustration prompt, so it never drifts.
type Character =
    {
        Id: CharacterId
        Name: string
        Kind: CharacterKind
        Concept: string // "a wary halfling rogue who owes the thieves' guild"
        Visual: string
        Description: string // current, may change ("her cloak is torn")
        Class: string option // SRD class key, e.g. "rogue"; None for most NPCs
        Level: int
        Xp: int
        Abilities: AbilityScores
        SkillProficiencies: Set<Skill>
        Expertise: Set<Skill> // double proficiency (rogues; SRD stat blocks such as the wolf's Perception +5)
        SaveProficiencies: Set<Ability>
        Hp: Hp
        HitDie: int // sides: 6, 8, 10 or 12
        HitDice: Resource
        Attacks: AttackProfile list // from a stat block; empty for PCs
        StatBlock: string option // the SRD stat-block key an NPC was made from (fight XP, multiattack); missing = None
        ArmorClass: int // derived from equipment and recomputed by code
        Conditions: Map<Condition, GameTime option> // expiry, if any
        Exhaustion: int // 0..6
        Life: Life
        Attitude: Attitude // toward the party; PCs are Friendly
        Location: LocationId
        Resources: Map<string, Resource>
        Equipped: Set<ItemId>
        Gold: int // in copper pieces, shown as gp/sp/cp
        Tags: Set<string>
        /// The SRD spell keys (Spells.fs) a caster knows or has prepared, cantrips included; None for a non-caster
        /// (and in logs written before #24). Spell slots are `Resources` ("spell-slots-1", "pact-slots").
        Spells: Set<string> option
        /// The spell this character holds by Concentration, if any (SRD 5.2.1: one at a time).
        Concentration: Concentration option
        /// Class features in effect (#27): a Rage, Innate Sorcery, a Bardic Inspiration die held. None or empty: none
        /// (logs written before #27 read as None).
        Active: ActiveFeature list option
    }

/// A class feature in effect on a character (#27, SRD 5.2.1). Its numbers are derived from the sheet when used.
and FeatureEffect =
    /// Barbarian Rage: Resistance to Bludgeoning, Piercing and Slashing damage, Rage Damage on Strength attacks,
    /// Advantage on Strength checks and saves, no spells and no Concentration.
    | Raging
    /// Holding a Bardic Inspiration die (its sides) from a bard: rolled and added to a failed D20 Test, then spent.
    | Inspired of sides: int * from: CharacterId
    /// Sorcerer Innate Sorcery: +1 spell save DC and Advantage on spell attack rolls.
    | InnateSorcery

/// A feature in effect and when it runs out (None: until something ends it). Started in a fight, it also ends after
/// round `EndsAfterRound`, since the clock does not move during rounds (None outside a fight).
and ActiveFeature =
    { Feature: FeatureEffect
      Ends: GameTime option
      EndsAfterRound: int option }

/// A condition a Concentration spell imposed, which ends when the Concentration does.
and HeldCondition =
    { Bearer: CharacterId
      Effect: Condition }

/// A spell held by Concentration: its key, when its duration runs out (None: until it is broken) and what it holds.
and Concentration =
    {
        Spell: string
        Until: GameTime option
        /// Cast in a fight: the round after which its duration is up (the clock does not move during rounds).
        EndsAfterRound: int option
        Holds: HeldCondition list
    }

type Holder =
    | InLocation of LocationId
    | HeldBy of CharacterId
    | InContainer of ItemId

type ItemKind =
    | Weapon of key: string // SRD weapon key, e.g. "shortsword"
    | Armor of key: string // SRD armour key, e.g. "chain-mail", "shield"
    | Gear
    | Treasure of valueCp: int

type Item =
    { Id: ItemId
      Name: string
      Kind: ItemKind
      Description: string
      Holder: Holder
      Quantity: int
      Tags: Set<string> }

type Exit =
    { To: LocationId
      Label: string // "the narrow stair down", shown and spoken
      Tags: Set<string> } // "locked", "hidden"

type Location =
    { Id: LocationId
      Name: string
      Description: string
      Visual: string // frozen like a character's
      Exits: Exit list
      Tags: Set<string> }

type QuestStatus =
    | Active
    | Completed of outcome: string
    | Failed of outcome: string

type Quest =
    { Id: QuestId
      Title: string
      Goal: string
      Notes: string list // newest last
      Status: QuestStatus }

/// Written at creation and placed in every prompt: genre, tone, how magic works, limits.
type WorldBible =
    { Title: string
      Genre: string
      Tone: string
      Magic: string
      Limits: string // what can't happen in this world
      ArtStyle: string } // fixed for the whole story

/// The DM's hidden notes (Phase 6 fills these; the shape is here so the log never needs migrating).
type ProgressClock =
    { Name: string
      Segments: int
      Filled: int }

type DmNotebook =
    { Secrets: string list
      Agendas: Map<CharacterId, string>
      Clocks: ProgressClock list }

// ---------- Combat (Phase 5, docs/combat-rounds.md §4) ----------
// All combat state lives in events (Events.fs: FightBegan .. FightEnded), so tearing out a page or forking a story
// mid-fight replays it exactly. One fight at a time, in the party's place; one page is one round.

/// Whose side a combatant fights on. NPC allies are Party (they arrive in a later ticket).
type Side =
    | PartySide
    | FoeSide

/// Distance from the party (a non-party combatant only; the party is one group). docs/combat-rounds.md §8.4.
type Zone =
    | Close // within reach: melee works; ranged attacks have Disadvantage
    | Near // a move away: a melee attack first closes the distance
    | Far // ranged only, at Disadvantage (long range)

type Combatant =
    { Id: CharacterId
      Side: Side
      Initiative: int // the total; the page keeps the roll
      Zone: Zone option } // None for party members

/// A condition that ends at the end of a round, not at a minute of game time (§8.3).
type RoundTimer =
    { Who: CharacterId
      Condition: Condition
      EndsAfterRound: int }

/// A downed party member's death saves so far, each 0..3 (§8.1).
type DeathSaves = { Successes: int; Failures: int }

/// A fight in progress.
type Combat =
    { Round: int // the round the next page plays
      Order: Combatant list // initiative order, highest first
      Timers: RoundTimer list
      DeathSaves: Map<CharacterId, DeathSaves> // Down party members only
      StartedOnPage: int }

/// How a combatant leaves a fight that goes on without them.
[<RequireQualifiedAccess>]
type LeftHow =
    | Fled
    | Yielded

/// How a fight ends. Won: every foe is down, dead or no longer hostile. Fled: the party left by a Flee order.
/// Routed: no foe stands here, but one is still alive and hostile somewhere else (no XP). PartyFell: D3, Ryan's call.
[<RequireQualifiedAccess>]
type FightEnd =
    | Won
    | Fled
    | Surrendered
    | PartyFell
    | Routed

type World =
    {
        Bible: WorldBible
        Characters: Map<CharacterId, Character>
        Items: Map<ItemId, Item>
        Locations: Map<LocationId, Location>
        Quests: Map<QuestId, Quest>
        Party: CharacterId list // the player characters, in sheet order
        PartyLocation: LocationId
        Facts: Map<string, string> // generic escape hatch: "bridge-state" -> "burned"
        Lore: string list // canon notes, newest last
        Clock: GameTime
        /// Seconds past the clock's minute (0-59): pages shorter than a minute add up here (#1).
        Seconds: int
        Weather: string
        Notebook: DmNotebook
        Combat: Combat option
    }

module World =
    let minutes (GameTime elapsed) = elapsed

    let tryCharacter id (world: World) = world.Characters |> Map.tryFind id
    let tryItem id (world: World) = world.Items |> Map.tryFind id
    let tryLocation id (world: World) = world.Locations |> Map.tryFind id
    let tryQuest id (world: World) = world.Quests |> Map.tryFind id

    /// Everyone at the party's location (party members first).
    let present (world: World) =
        let here =
            world.Characters
            |> Map.values
            |> Seq.filter (fun character -> character.Location = world.PartyLocation)

        let party, others =
            here |> Seq.toList |> List.partition (fun character -> character.Kind = PlayerCharacter)

        party @ others

    let itemsHeldBy id (world: World) =
        world.Items |> Map.values |> Seq.filter (fun item -> item.Holder = HeldBy id) |> Seq.toList

    let itemsAt id (world: World) =
        world.Items |> Map.values |> Seq.filter (fun item -> item.Holder = InLocation id) |> Seq.toList

    let idTaken (world: World) (slug: string) =
        world.Characters.ContainsKey(CharacterId slug)
        || world.Items.ContainsKey(ItemId slug)
        || world.Locations.ContainsKey(LocationId slug)
        || world.Quests.ContainsKey(QuestId slug)

/// Class features in effect on a character (#27).
module Active =
    /// Two effects of the same kind (a character has at most one of each: one Rage, one Bardic die).
    let sameKind (first: FeatureEffect) (second: FeatureEffect) =
        match first, second with
        | Raging, Raging
        | InnateSorcery, InnateSorcery
        | Inspired _, Inspired _ -> true
        | _ -> false

    let all (character: Character) = character.Active |> Option.defaultValue []

    /// The character's features in effect, without any of this kind.
    let without (effect: FeatureEffect) (character: Character) =
        all character |> List.filter (fun held -> not (sameKind held.Feature effect))

    /// The feature of this kind in effect, if any.
    let tryFind (effect: FeatureEffect) (character: Character) =
        all character |> List.tryFind (fun held -> sameKind held.Feature effect)

    let has (effect: FeatureEffect) (character: Character) = (tryFind effect character).IsSome
