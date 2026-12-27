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

/// A faction (a guild, a cult): a node in the web of links (#226).
[<Struct>]
type FactionId = FactionId of string

/// A promise to the party (#245): "<promiser id>-<n>".
[<Struct>]
type PromiseId = PromiseId of string

/// Someone here outside the party who could tend a wound (#250, `Care.healers`): a character's id.
[<Struct>]
type HealerId = HealerId of string

/// Where a new character or place goes: "here" (the party's location after earlier ops) or a location id.
/// A plain string in JSON, so the model writes it as naturally as it writes any id (Phase 1 finding: a mixed
/// string-or-object union biased Gemma toward the bare string under grammar-constrained decoding).
[<Struct>]
type Place = Place of string

/// Where a thing goes: "here" (on the ground at the party's location), or the id of a location, a character
/// (they carry it) or a container item (it goes inside). Ids are unique across kinds, so one string is enough.
[<Struct>]
type Destination = Destination of string

/// Whose plan a notebook clock is, as the plotter writes it (#30): "nobody" (a danger no one owns) or the id of a living
/// non-player. One string with its own enum, like Place: an optional id would leave a clock with no valid shape in a
/// world with no non-players yet (Engine `Schema.fs`: an empty enum drops whatever holds it).
[<Struct>]
type OwnerId = OwnerId of string

/// Who answers the party on a page (#379, `Replies`): the id of someone here outside the party who can talk, or "nobody".
[<Struct>]
type ReplierId = ReplierId of string

/// Whom an attack is aimed at, in the attack question (#180, `AttackChoice`): the id of someone here other than the
/// attacker, or "NOBODY". Its own type, so its enum is not the Interpreter's every-character list.
[<Struct>]
type AttackTargetId = AttackTargetId of string

/// What an attack is made with, in the attack question (#180): the id of one of the attacker's own held weapons, or
/// "IMPROVISED" or "UNARMED".
[<Struct>]
type WieldId = WieldId of string

/// What a check is made against, as the Interpreter writes it (#135, docs/design/sticky-dcs.md): the id of a person or
/// a thing that is here, or of the place an exit leads to. Its own id type with its own list (Engine `Schema.Ids`):
/// only what the player's words name or what already holds a DC, so most turns have none and their schema has no
/// such field.
[<Struct>]
type ObstacleId = ObstacleId of string

// ---------- Role ids (docs/combat-rounds.md §5, §6) ----------
// A schema gives every field of one id type the same enum, so a fight's model-facing types use one wrapper per role,
// each with its own list (Engine `Schema.Ids.forFight`). Code maps them back to CharacterId / LocationId.

/// One turn of a round page as code names it in the Resolver's request (#210): the turn-taker's id, or the round's end.
[<Struct>]
type TurnId = TurnId of string

/// A party member in the fight who can act this round.
[<Struct>]
type MemberId = MemberId of string

/// A combatant on the other side from whoever gives the order, still standing in the fight.
[<Struct>]
type TargetId = TargetId of string

/// An exit from the party's place, as the players see it (never a hidden one): the id of the place it leads to.
[<Struct>]
type ExitId = ExitId of string

/// Anyone in the fight's order who is here and not dead, on either side: whom a spell may be aimed at (a foe, an ally
/// to heal, the caster).
[<Struct>]
type FighterId = FighterId of string

/// The key of a class feature a party member can ask to use this turn (#27; `Features.usable`, "second-wind"). One
/// list per call, not per member: a schema gives every field of one id type the same enum; code refuses a feature the
/// actor does not have.
[<Struct>]
type FeatureId = FeatureId of string

/// An SRD spell key ("fire-bolt") that a party member who can act knows (#119). One list per call, not per caster: a
/// schema gives every field of one id type the same enum; `CastSpell.cast` refuses a spell the actor does not know.
[<Struct>]
type SpellId = SpellId of string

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

module Slug =
    let private ok (symbol: char) = (symbol >= 'a' && symbol <= 'z') || (symbol >= '0' && symbol <= '9')

    /// "The Old Mill!" -> "the-old-mill"
    let ofName (name: string) =
        let chars =
            name.Trim().ToLowerInvariant()
            |> Seq.map (fun symbol -> if ok symbol then symbol else '-')
            |> Seq.toArray

        String(chars).Split('-', StringSplitOptions.RemoveEmptyEntries) |> String.concat "-"

    /// What two names of one place share.
    let ofPlace (name: string) = (ofName name).Split '-' |> Array.filter ((<>) "the") |> String.concat "-"

    /// The one rule for two names of one place: "the customs house" is the Customs House. Numbers count: "Vault 2" is not
    /// "Vault".
    let samePlace (first: string) (second: string) = ofPlace first <> "" && ofPlace first = ofPlace second

    /// Whether `name` is `whole` and one of these words (#560). All the other words must be the same: "Cave Interior" is no
    /// part of the Cave Mouth.
    let private isWith (partWords: string list) (whole: string) (name: string) =
        let words (text: string) =
            (ofName text).Split '-'
            |> List.ofArray
            |> List.filter (fun word -> not (List.contains word [ "the"; "of"; "to"; "" ]))

        let parts, rest = words name |> List.partition (fun word -> List.contains word partWords)

        parts.Length = 1 && not rest.IsEmpty && rest = words whole

    /// "The Gull Interior", "Inside the Gull": the Gull.
    let isInsideOf = isWith [ "interior"; "inside" ]

    /// "Edge of the Pine Woods": a part of the Pine Woods to somebody who stands in them.
    let isEdgeOf = isWith [ "edge"; "entrance"; "doorway" ]

    /// Names of things and people that pages made as places, by their last word (#560). Each was read on the saved places;
    /// a word that could be an inn's name (lantern, key, barrel) is left out.
    let private things =
        set
            [ "crate"
              "crates"
              "satchel"
              "ledger"
              "chest"
              "corpse"
              "body"
              "footprint"
              "footprints"
              "guard"
              "sentry"
              "patrol"
              "messenger"
              "figure"
              "creature"
              "stalker" ]

    /// "Customs House Ledger", "The Shadowy Figure": no place. "Behind the Crate" is one.
    let isThing (name: string) =
        let words = (ofName name).Split '-' |> List.ofArray

        things.Contains(List.last words)
        && not (
            words
            |> List.exists (fun word ->
                List.contains word [ "behind"; "under"; "beneath"; "beside"; "inside"; "near"; "by" ])
        )

    /// A valid id: non-empty, at most 40 chars, [a-z0-9] runs joined by single hyphens.
    /// The longest id allowed.
    let maxLength = 40

    let isValid (candidate: string) =
        candidate.Length > 0 && candidate.Length <= maxLength && ofName candidate = candidate

    /// The slug cut to `length` characters at most, with no hyphen left at the end.
    let private cut (length: int) (slug: string) =
        if slug.Length <= length then slug else slug.Substring(0, length).TrimEnd '-'

    /// Ids that are never minted: "here" is the party's place in ops (a place, a destination), so an entity named
    /// "Here" gets "here-2" (#157).
    let private reserved = set [ "here" ]

    /// The first of slug, slug-2, slug-3 ... not in `taken`, each cut to fit `maxLength` with its suffix
    /// (a stat-block NPC's gear is named "<gear> <owner>", which can run long: 8 Dec, 42 characters).
    let unique (isTaken: string -> bool) (slug: string) =
        let taken candidate = reserved.Contains candidate || isTaken candidate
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
    let faction (FactionId id) = id
    let promise (PromiseId id) = id
    let ofHealer (HealerId id) = CharacterId id
    let ofMember (MemberId id) = CharacterId id
    let turn (TurnId id) = id
    let ofTarget (TargetId id) = CharacterId id
    let ofExit (ExitId id) = LocationId id
    let obstacle (ObstacleId id) = id
    let ofFighter (FighterId id) = CharacterId id
    let feature (FeatureId key) = key
    let spell (SpellId key) = key
