namespace RPGGen.Core

open System

/// Stable ids are lower-case slugs ("mira", "old-mill"). The model refers to entities by id; names can repeat, ids cannot.
[<Struct>]
type CharacterId = CharacterId of string

[<Struct>]
type ItemId = ItemId of string

[<Struct>]
type LocationId = LocationId of string

[<Struct>]
type QuestId = QuestId of string

/// Where a new character or place goes: "here" (the party's location after earlier ops) or a location id.
/// A plain string in JSON, so the model writes it as naturally as it writes any id (Phase 1 finding: a mixed
/// string-or-object union biased Gemma toward the bare string under grammar-constrained decoding).
[<Struct>]
type Place = Place of string

/// Where MoveParty takes the party (#137): the id of a place, or "new", the place created latest earlier in the same
/// answer (its id is made from its name when it is applied, so the model cannot name it). One string with its own
/// enum, like Place, so a new place can be entered by MoveParty as well as by PartyEntersNow (#131 b took MoveParty
/// away where the party's place was the only one; the model then moved an NPC and made the place without entering).
[<Struct>]
type NextPlace = NextPlace of string

module NextPlace =
    /// The word for the place created earlier in the same answer.
    let created = "new"

    /// The words a new id may not take: "here" (Place, Destination) and "new" (NextPlace) mean something else there.
    let reserved = set [ "here"; created ]

/// Where a thing goes: "here" (on the ground at the party's location), or the id of a location, a character
/// (they carry it) or a container item (it goes inside). Ids are unique across kinds, so one string is enough.
[<Struct>]
type Destination = Destination of string

/// Whose plan a notebook clock is, as the plotter writes it (#30): "nobody" (a danger no one owns) or the id of a living
/// non-player. One string with its own enum, like Place: an optional id would leave a clock with no valid shape in a
/// world with no non-players yet (Engine `Schema.fs`: an empty enum drops whatever holds it).
[<Struct>]
type OwnerId = OwnerId of string

// ---------- Role ids (docs/combat-rounds.md §5, §6) ----------
// A schema gives every field of one id type the same enum, so a fight's model-facing types use one wrapper per role,
// each with its own list (Engine `Schema.Ids.forFight`). Code maps them back to CharacterId / LocationId.

/// A party member in the fight who can act this round.
[<Struct>]
type MemberId = MemberId of string

/// A foe in the fight who can act this round.
[<Struct>]
type FoeId = FoeId of string

/// A combatant on the other side from whoever gives the order, still standing in the fight.
[<Struct>]
type TargetId = TargetId of string

/// An exit from the party's place, as the players see it (never a hidden one): the id of the place it leads to.
[<Struct>]
type ExitId = ExitId of string

/// The name of one of this fight's foes' stat-block attack lines ("Bite", "Scimitar").
[<Struct>]
type AttackName = AttackName of string

/// A union case the model never writes: stored and played by code, left out of every generated model schema
/// (Engine `Schema.fs`). Keeps the exploration schemas byte-identical when combat cases join a stored union.
[<AttributeUsage(AttributeTargets.All, AllowMultiple = false)>]
type ModelHiddenAttribute() =
    inherit Attribute()

/// Anything that can carry tags or have its description updated.
type EntityRef =
    | Character of id: CharacterId
    | Item of id: ItemId
    | Location of id: LocationId
    | Quest of id: QuestId

/// What UpdateDescription may change (#131, #137): a person or a thing. Its JSON is EntityRef's. A place keeps its
/// description and a quest's goal is the story's, so those two cases are model-hidden: they remain so that stored logs
/// holding a refused op still read, and Decide refuses a place as before.
[<RequireQualifiedAccess>]
type Described =
    | Character of id: CharacterId
    | Item of id: ItemId
    | [<ModelHidden>] Location of id: LocationId
    | [<ModelHidden>] Quest of id: QuestId

    member this.Entity =
        match this with
        | Character id -> EntityRef.Character id
        | Item id -> EntityRef.Item id
        | Location id -> EntityRef.Location id
        | Quest id -> EntityRef.Quest id

    static member ofEntity(entity: EntityRef) =
        match entity with
        | EntityRef.Character id -> Character id
        | EntityRef.Item id -> Item id
        | EntityRef.Location id -> Location id
        | EntityRef.Quest id -> Quest id

module Slug =
    let private ok (symbol: char) = (symbol >= 'a' && symbol <= 'z') || (symbol >= '0' && symbol <= '9')

    /// "The Old Mill!" -> "the-old-mill"
    let ofName (name: string) =
        let chars =
            name.Trim().ToLowerInvariant()
            |> Seq.map (fun symbol -> if ok symbol then symbol else '-')
            |> Seq.toArray

        String(chars).Split('-', StringSplitOptions.RemoveEmptyEntries) |> String.concat "-"

    /// A valid id: non-empty, at most 40 chars, [a-z0-9] runs joined by single hyphens.
    /// The longest id allowed.
    let maxLength = 40

    let isValid (candidate: string) =
        candidate.Length > 0 && candidate.Length <= maxLength && ofName candidate = candidate

    /// The slug cut to `length` characters at most, with no hyphen left at the end.
    let private cut (length: int) (slug: string) =
        if slug.Length <= length then slug else slug.Substring(0, length).TrimEnd '-'

    /// The first of slug, slug-2, slug-3 ... not in `taken`, each cut to fit `maxLength` with its suffix
    /// (a stat-block NPC's gear is named "<gear> <owner>", which can run long: 8 Dec, 42 characters).
    let unique (taken: string -> bool) (slug: string) =
        let first = cut maxLength slug

        if not (taken first) then
            first
        else
            Seq.initInfinite (fun index ->
                let suffix = $"-{index + 2}"
                cut (maxLength - suffix.Length) slug + suffix)
            |> Seq.find (taken >> not)

module Id =
    let character (CharacterId id) = id
    let item (ItemId id) = id
    let location (LocationId id) = id
    let quest (QuestId id) = id
    let ofMember (MemberId id) = CharacterId id
    let ofFoe (FoeId id) = CharacterId id
    let ofTarget (TargetId id) = CharacterId id
    let ofExit (ExitId id) = LocationId id
    let attackName (AttackName name) = name

    let entity =
        function
        | Character(CharacterId id)
        | Item(ItemId id)
        | Location(LocationId id)
        | Quest(QuestId id) -> id
