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
    let private ok (c: char) = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')

    /// "The Old Mill!" -> "the-old-mill"
    let ofName (name: string) =
        let chars =
            name.Trim().ToLowerInvariant()
            |> Seq.map (fun c -> if ok c then c else '-')
            |> Seq.toArray

        String(chars).Split('-', StringSplitOptions.RemoveEmptyEntries) |> String.concat "-"

    /// A valid id: non-empty, at most 40 chars, [a-z0-9] runs joined by single hyphens.
    let isValid (s: string) =
        s.Length > 0 && s.Length <= 40 && ofName s = s

    /// The first of slug, slug-2, slug-3 ... not in `taken`.
    let unique (taken: string -> bool) (slug: string) =
        if not (taken slug) then
            slug
        else
            Seq.initInfinite (fun i -> $"{slug}-{i + 2}") |> Seq.find (taken >> not)

module Id =
    let character (CharacterId s) = s
    let item (ItemId s) = s
    let location (LocationId s) = s
    let quest (QuestId s) = s

    let entity =
        function
        | Character(CharacterId s)
        | Item(ItemId s)
        | Location(LocationId s)
        | Quest(QuestId s) -> s
