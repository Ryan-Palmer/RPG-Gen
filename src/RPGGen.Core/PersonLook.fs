/// How a person the DM's arc made looks on any day (#258, docs/design/revealed-look.md §7): closed choices and a few
/// short fields, with none for what they are doing, feeling or holding. A short field can still hold a page's moment, but
/// nothing asks for it. The look writer answers a `Draft`; `text` is the one line that is stored, read and drawn.
module RPGGen.Core.PersonLook

open System
open System.Text.RegularExpressions

/// Who the eye sees. Whether an adult is a woman, a man or a person is their pronouns' to say (#311), never the writer's.
/// `Band`: several people under one name. `Creature`: no people of the world (an animated armour).
[<RequireQualifiedAccess>]
type Who =
    | Adult
    | Child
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

/// One lasting mark of face or body: a closed list, since every moment that got into a look sat in a free one (§7). The
/// kinds the saved pages give (§8), and a few ordinary ones.
[<RequireQualifiedAccess>]
type Mark =
    | CloudedEyes
    | MissingEye
    | MissingEar
    | MissingHand
    | ScarredFace
    | CrookedNose
    | WeatheredSkin
    | Freckles
    | Tattoo
    | NoMark

/// The writer's answer. `Kind`: what a Creature or an Other people is ("wolf", "tabaxi"), else "none". `Hair` (a beard too) and `Clothes` are a few words, or "none".
type Draft =
    { Who: Who
      People: People
      Kind: string
      Age: Age
      Build: Build
      Hair: string
      Clothes: string
      Mark: Mark }

/// The most words of a short field that are kept.
let private maxWords = 12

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

/// Several creatures in one kind ("wolves", "ghosts of drowned men"; not "suit of bones", "cyclops"): no article.
let private several =
    Regex(
        @"^(?:(?!\b(?:of|with|in)\b).)*(?:(?<!s|u|i|clop)s|\b(?:wo)?men|\bmice)(?:\s+(?:of|with|in)\b.*)?$",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Words that start with a vowel but not with its sound ("a unicorn").
let private consonantSound =
    Regex(@"^(eu|uni(?!n|m)|one\b)", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

let private withArticle (phrase: string) =
    if several.IsMatch phrase then
        $"{Char.ToUpperInvariant phrase[0]}{phrase[1..]}"
    elif "aeiou".Contains(Char.ToLowerInvariant phrase[0]) && not (consonantSound.IsMatch phrase) then
        $"An {phrase}"
    else
        $"A {phrase}"

/// The noun for one person of these pronouns, grown or not. None (a log before #311) reads as the word for anyone.
let noun (pronouns: Pronouns option) (child: bool) =
    match pronouns, child with
    | Some Pronouns.She, false -> "woman"
    | Some Pronouns.She, true -> "girl"
    | Some Pronouns.He, false -> "man"
    | Some Pronouns.He, true -> "boy"
    | (Some(Pronouns.They | Pronouns.It) | None), false -> "person"
    | (Some(Pronouns.They | Pronouns.It) | None), true -> "child"

/// "An old dwarf woman", "A boy", "A band of goblins", "A grey wolf". A child's age is in the word; a band has
/// no one age, nor is a creature's asked for. An error when a creature or an unlisted people has no kind: the look would
/// not say what they are.
let private whoWords (pronouns: Pronouns option) (draft: Draft) : Result<string, string> =
    let kind =
        field draft.Kind
        |> Option.map (fun kind -> Regex.Replace(kind, @"^(an?|the)\s+", "", RegexOptions.IgnoreCase))

    let people = if draft.People.IsOther then kind else peopleWord draft.People

    // "ghostly woman" already has the noun.
    let named (noun: string) =
        match people with
        | Some words when Regex.IsMatch(words, $@"\b{noun}$", RegexOptions.IgnoreCase) -> words
        | _ -> Option.toList people @ [ noun ] |> String.concat " "

    let phrase =
        match draft.Who with
        | Who.Creature -> kind |> Option.orElse people |> Option.map Ok |> Option.defaultValue (Error "a creature")
        | _ when draft.People.IsOther && kind.IsNone -> Error "a people not on the list"
        | Who.Adult -> Ok $"{ageWord draft.Age} {named (noun pronouns false)}"
        | Who.Child -> Ok(named (noun pronouns true))
        | Who.Band ->
            let members = if draft.People.IsOther then people else Option.map many people
            Ok $"""band of {members |> Option.defaultValue "people"}"""

    phrase
    |> Result.mapError (fun what -> $"the look does not say what kind of creature or people it is ({what})")
    |> Result.map withArticle

let private markWords (mark: Mark) =
    match mark with
    | Mark.CloudedEyes -> Some "clouded eyes"
    | Mark.MissingEye -> Some "one eye missing"
    | Mark.MissingEar -> Some "one ear missing"
    | Mark.MissingHand -> Some "one hand missing"
    | Mark.ScarredFace -> Some "a scarred face"
    | Mark.CrookedNose -> Some "a crooked nose"
    | Mark.WeatheredSkin -> Some "weathered skin"
    | Mark.Freckles -> Some "freckles"
    | Mark.Tattoo -> Some "a tattoo"
    | Mark.NoMark -> None

let private lowerFirst (words: string) = $"{Char.ToLowerInvariant words[0]}{words[1..]}"

/// Words that already say the field is about hair.
let private hairWords =
    Regex(
        @"\b(hair\w*|beard\w*|braid\w*|plait\w*|curls|waves|(dread)?locks|tresses|bald\w*|shaven|shaved|stubble|goatee|moustache|whiskers|mane|ponytail|topknot|bun)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Words that say where the hair is, so they follow it: "hair hidden under a hood".
let private placed =
    Regex(@"\b(under|beneath|in|into|with|by|at|to)\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// "short, dark and unkempt" as "short, dark and unkempt hair"; a creature may have fur or feathers instead.
let private hairPart (who: Who) (words: string) =
    if who.IsCreature || hairWords.IsMatch words then words
    elif placed.IsMatch words then "hair " + lowerFirst words
    else words + " hair"

/// "No hair" as a part of its own is an answer, bald; "no hair visible" is not.
let private noHair =
    Regex(@"(?<=^|[,;])\s*no hair\s*(?=$|[,;.])", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// The look in one line ("An old dwarf woman, stout, grey braids, a patched sea coat, a scarred face."), or why it
/// is no look: one person without hair or clothes to draw is refused (a band or a creature may have neither).
let text (pronouns: Pronouns option) (draft: Draft) : Result<string, string> =
    let onePerson = not (draft.Who.IsBand || draft.Who.IsCreature)
    let hairAnswer = if onePerson then noHair.Replace(draft.Hair, "bald") else draft.Hair
    let hair = field hairAnswer |> Option.map (hairPart draft.Who >> lowerFirst)
    let clothes = field draft.Clothes |> Option.map lowerFirst

    match whoWords pronouns draft with
    | Error problem -> Error problem
    | Ok _ when onePerson && hair.IsNone -> Error "the look has no hair, nor says the head is bald"
    | Ok _ when onePerson && clothes.IsNone -> Error "the look has no clothes"
    | Ok who ->
        let rest = [ buildWord draft.Build; hair; clothes; markWords draft.Mark ] |> List.choose id
        Ok(String.concat ", " (who :: rest) + ".")
