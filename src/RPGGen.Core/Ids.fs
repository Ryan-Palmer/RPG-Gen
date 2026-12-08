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

/// Where a thing goes: "here" (on the ground at the party's location), or the id of a location, a character
/// (they carry it) or a container item (it goes inside). Ids are unique across kinds, so one string is enough.
[<Struct>]
type Destination = Destination of string

/// Anything that can carry tags or have its description updated.
type EntityRef =
    | Character of id: CharacterId
    | Item of id: ItemId
    | Location of id: LocationId
    | Quest of id: QuestId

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

    let entity =
        function
        | Character(CharacterId id)
        | Item(ItemId id)
        | Location(LocationId id)
        | Quest(QuestId id) -> id
