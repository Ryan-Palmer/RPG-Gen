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
    { Id: CharacterId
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
      ArmorClass: int // derived from equipment and recomputed by code
      Conditions: Map<Condition, GameTime option> // expiry, if any
      Exhaustion: int // 0..6
      Life: Life
      Attitude: Attitude // toward the party; PCs are Friendly
      Location: LocationId
      Resources: Map<string, Resource>
      Equipped: Set<ItemId>
      Gold: int // in copper pieces, shown as gp/sp/cp
      Tags: Set<string> }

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
    { Name: string; Segments: int; Filled: int }

type DmNotebook =
    { Secrets: string list
      Agendas: Map<CharacterId, string>
      Clocks: ProgressClock list }

/// A combat in progress (Phase 5). One page is one round.
type Combat =
    { Round: int
      Order: CharacterId list // initiative order
      Initiative: Map<CharacterId, int> }

type World =
    { Bible: WorldBible
      Characters: Map<CharacterId, Character>
      Items: Map<ItemId, Item>
      Locations: Map<LocationId, Location>
      Quests: Map<QuestId, Quest>
      Party: CharacterId list // the player characters, in sheet order
      PartyLocation: LocationId
      Facts: Map<string, string> // generic escape hatch: "bridge-state" -> "burned"
      Lore: string list // canon notes, newest last
      Clock: GameTime
      Weather: string
      Notebook: DmNotebook
      Combat: Combat option }

module World =
    let minutes (GameTime m) = m

    let tryCharacter id (w: World) = w.Characters |> Map.tryFind id
    let tryItem id (w: World) = w.Items |> Map.tryFind id
    let tryLocation id (w: World) = w.Locations |> Map.tryFind id
    let tryQuest id (w: World) = w.Quests |> Map.tryFind id

    /// Everyone at the party's location (party members first).
    let present (w: World) =
        let here = w.Characters |> Map.values |> Seq.filter (fun c -> c.Location = w.PartyLocation)
        let party, others = here |> Seq.toList |> List.partition (fun c -> c.Kind = PlayerCharacter)
        party @ others

    let itemsHeldBy id (w: World) =
        w.Items |> Map.values |> Seq.filter (fun i -> i.Holder = HeldBy id) |> Seq.toList

    let itemsAt id (w: World) =
        w.Items |> Map.values |> Seq.filter (fun i -> i.Holder = InLocation id) |> Seq.toList

    let idTaken (w: World) (slug: string) =
        w.Characters.ContainsKey(CharacterId slug)
        || w.Items.ContainsKey(ItemId slug)
        || w.Locations.ContainsKey(LocationId slug)
        || w.Quests.ContainsKey(QuestId slug)
