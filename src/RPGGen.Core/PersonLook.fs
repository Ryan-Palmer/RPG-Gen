/// How a person the DM's arc made looks on any day (#258, docs/design/revealed-look.md §7): closed choices and a few
/// short fields, with none for what they are doing, feeling or holding. A short field can still hold a page's moment, but
/// nothing asks for it. The look writer answers a `Draft`; `text` is the one line that is stored, read and drawn.
module RPGGen.Core.PersonLook

open System
open System.Text.RegularExpressions

/// Who the eye sees. `Person`: one person, their sex not known. `Band`: several people under one name. `Creature`: no people of the world (an animated armour).
[<RequireQualifiedAccess>]
type Who =
    | Woman
    | Man
    | Girl
    | Boy
    | Person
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

/// The writer's answer. `Kind`: what a Creature or an Other people is ("wolf", "tabaxi"), else "none". `Hair` (a beard too), `Clothes` and `Mark` (one lasting feature) are a few words, or "none".
type Draft =
    { Who: Who
      People: People
      Kind: string
      Age: Age
      Build: Build
      Hair: string
      Clothes: string
      Mark: string }

/// The most words of a short field that are kept.
let maxWords = 12

/// The start of a part that says there is nothing to say ("none to see", "no beard", "not given").
let private nothing =
    Regex(@"^(none|no|not|nothing|unknown|unseen|n/?a)\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

let private wordCount (words: string) = words.Split(' ').Length

/// A short field as part of the line: its comma-separated parts without those that say nothing, as many as fit in
/// `maxWords`. None when nothing is left.
let private field (written: string) : string option =
    let parts =
        Regex.Replace(written, @"\s+", " ").Split([| ','; ';' |])
        |> Array.toList
        |> List.map _.Trim(' ', '.')
        |> List.filter (fun part -> part <> "" && not (nothing.IsMatch part))

    let fitting =
        parts
        |> List.scan (fun total part -> total + wordCount part) 0
        |> List.tail
        |> List.takeWhile (fun total -> total <= maxWords)
        |> List.length

    match List.truncate fitting parts with
    | [] -> None
    | kept -> Some(String.concat ", " kept)

/// The people in a word, None when there is nothing to say: Human goes unsaid, as in Illustrate's own words for a people.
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

/// None for Average: nothing to draw.
let private buildWord (build: Build) =
    match build with
    | Build.Average -> None
    | named -> Some((string named).ToLowerInvariant())

/// "dwarves", "half-elves", "goblins".
let private many (people: string) = if people.EndsWith 'f' then people.TrimEnd 'f' + "ves" else people + "s"

/// "An old dwarf woman", "A boy", "A band of goblins", "A grey wolf". A girl's or a boy's age is in the word; a band has
/// no one age, nor is a creature's asked for. An error when a creature or an unlisted people has no kind: the look would
/// not say what they are.
let private whoWords (draft: Draft) : Result<string, string> =
    let kind =
        field draft.Kind
        |> Option.map (fun kind -> Regex.Replace(kind, @"^(an?|the)\s+", "", RegexOptions.IgnoreCase))

    let people = if draft.People.IsOther then kind else peopleWord draft.People
    let named (noun: string) = Option.toList people @ [ noun ] |> String.concat " "
    let aged noun = $"{ageWord draft.Age} {named noun}"

    let phrase =
        match draft.Who with
        | Who.Creature -> kind |> Option.orElse people |> Option.map Ok |> Option.defaultValue (Error "a creature")
        | _ when draft.People.IsOther && kind.IsNone -> Error "a people not on the list"
        | Who.Woman -> Ok(aged "woman")
        | Who.Man -> Ok(aged "man")
        | Who.Person -> Ok(aged "person")
        | Who.Girl -> Ok(named "girl")
        | Who.Boy -> Ok(named "boy")
        | Who.Band ->
            let members = if draft.People.IsOther then people else Option.map many people
            Ok $"""band of {members |> Option.defaultValue "people"}"""

    phrase
    |> Result.mapError (fun what -> $"the look does not say what kind of creature or people it is ({what})")
    |> Result.map (fun phrase ->
        if "aeiou".Contains(Char.ToLowerInvariant phrase[0]) then $"An {phrase}" else $"A {phrase}")

/// The look in one line ("An old dwarf woman, stout, grey braids, a patched sea coat, a scar over one eye."), or why it
/// is no look.
let text (draft: Draft) : Result<string, string> =
    whoWords draft
    |> Result.map (fun who ->
        let rest = buildWord draft.Build :: ([ draft.Hair; draft.Clothes; draft.Mark ] |> List.map field)
        String.concat ", " (who :: List.choose id rest) + ".")
