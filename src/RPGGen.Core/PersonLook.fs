/// How a person the DM's arc made looks on any day (#258, docs/design/revealed-look.md §7): closed choices and a few
/// short fields, with none for what they are doing, feeling or holding, so a page's moment has nowhere to go. The look
/// writer answers a `Draft`; `text` is the one line that is stored, read and drawn.
module RPGGen.Core.PersonLook

open System

/// Who the eye sees. `Band`: several people under one name. `Creature`: no people of the world (an animated armour).
[<RequireQualifiedAccess>]
type Who =
    | Woman
    | Man
    | Girl
    | Boy
    | Band
    | Creature

[<RequireQualifiedAccess>]
type People =
    | Human
    | Dwarf
    | Elf
    | HalfElf
    | Halfling
    | Gnome
    | Orc
    | HalfOrc
    | Goblin
    | Hobgoblin
    | Kobold
    | Dragonborn
    | Tiefling
    | Goliath
    | Other

[<RequireQualifiedAccess>]
type Age =
    | Young
    | MiddleAged
    | Old

[<RequireQualifiedAccess>]
type Build =
    | Small
    | Slight
    | Tall
    | Sturdy
    | Stout
    | Average

/// The writer's answer. `Hair` (a beard too), `Clothes` and `Mark` (one lasting feature) are a few words, or "none".
type Draft =
    { Who: Who
      People: People
      Age: Age
      Build: Build
      Hair: string
      Clothes: string
      Mark: string }

/// Human goes unsaid, as in Illustrate's own words for a people.
let private peopleWord (people: People) =
    match people with
    | People.Human
    | People.Other -> None
    | People.HalfElf -> Some "half-elf"
    | People.HalfOrc -> Some "half-orc"
    | named -> Some((string named).ToLowerInvariant())

let private ageWord (age: Age) =
    match age with
    | Age.Young -> "young"
    | Age.MiddleAged -> "middle-aged"
    | Age.Old -> "old"

let private buildWord (build: Build) =
    match build with
    | Build.Average -> "of average build"
    | named -> (string named).ToLowerInvariant()

/// "an old dwarf woman", "a boy", "a goblin band". A girl's or a boy's age is in the word; a band has no one age.
let private whoWords (draft: Draft) =
    let people = peopleWord draft.People |> Option.toList

    let words =
        match draft.Who with
        | Who.Woman -> ageWord draft.Age :: people @ [ "woman" ]
        | Who.Man -> ageWord draft.Age :: people @ [ "man" ]
        | Who.Girl -> people @ [ "girl" ]
        | Who.Boy -> people @ [ "boy" ]
        | Who.Band when people.IsEmpty -> [ "band of people" ]
        | Who.Band -> people @ [ "band" ]
        | Who.Creature -> people @ [ "creature" ]

    let phrase = String.concat " " words
    if "aeiou".Contains phrase[0] then $"An {phrase}" else $"A {phrase}"

/// A short field as part of the line, None when the writer had nothing for it.
let private part (field: string) =
    match field.Trim().TrimEnd('.', ',', ';').Trim() with
    | "" -> None
    | words when words.Equals("none", StringComparison.OrdinalIgnoreCase) -> None
    | words -> Some words

/// The look in one line: "An old dwarf woman, stout, grey braids, a patched sea coat, a scar over one eye."
let text (draft: Draft) : string =
    whoWords draft
    :: buildWord draft.Build
    :: ([ draft.Hair; draft.Clothes; draft.Mark ] |> List.choose part)
    |> String.concat ", "
    |> fun line -> line + "."
