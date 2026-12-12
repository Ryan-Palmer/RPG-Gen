/// The image checklist (docs/evals.md § 3): a character's text (Illustrate.looks) split by code into the attributes
/// the image judge is asked about, one at a time. No model: the same text always gives the same list. A change to
/// these rules is a metric change (a commit of its own, before anything it scores).
module RPGGen.Eval.Checklist

open System
open System.Text.RegularExpressions

/// At most this many attributes per character (the first ones, in text order).
let maxAttributes = 8

let private articles = set [ "a"; "an"; "the" ]

/// Dropped from the front of an attribute.
let private leading = set [ "a"; "an"; "the"; "its"; "his"; "her"; "their" ]

/// Nouns that end in "ing" (an -ing word is otherwise a verb: a pose, a motion, a look).
let private ingNouns =
    set
        [ "clothing"
          "earring"
          "string"
          "carving"
          "painting"
          "binding"
          "lining"
          "padding"
          "stocking"
          "building"
          "ceiling"
          "morning"
          "evening" ]

/// -ing words that hold or wear something: what follows can be drawn.
let private holdingWords =
    set [ "holding"; "carrying"; "gripping"; "clutching"; "wielding"; "wearing"; "bearing" ]

let private prepositions =
    set
        [ "from"
          "through"
          "behind"
          "at"
          "with"
          "into"
          "out"
          "over"
          "across"
          "in"
          "on"
          "under"
          "along"
          "toward"
          "towards"
          "around"
          "by"
          "of"
          "past"
          "up"
          "down"
          "beside"
          "near" ]

/// Words before which a piece is cut, the rest dropped: the figure is said to be hard to see.
let private hidingWords = set [ "partially"; "obscured"; "hidden"; "half-hidden" ]

/// Smells and sounds cannot be drawn.
let private sensory =
    Regex(@"\b(smell|scent|stench|reek|odour|odor|sound|noise|voice)(s|es|ed|ing)?\b", RegexOptions.IgnoreCase)

let private wordsOf (text: string) = text.Split(' ', StringSplitOptions.RemoveEmptyEntries) |> List.ofArray

let private bare (word: string) = word.Trim(''', '"', '(', ')').ToLowerInvariant()

/// A word of six or more letters ending in "ing" that is not a noun on the list.
let isIngWord (word: string) =
    let lower = bare word
    lower.Length >= 6 && lower.EndsWith "ing" && not (ingNouns.Contains lower)

let private firstWord (text: string) = wordsOf text |> List.tryHead |> Option.map bare |> Option.defaultValue ""

/// After an -ing word, these make it a verb ("rowing silently", "carrying a lantern", "smelling of brine");
/// before a noun it is an adjective ("glowing eyes", "trembling hands").
let private verbFollowers = set [ "a"; "an"; "the"; "his"; "her"; "its"; "their"; "very" ]

/// The text starts with an -ing word used as a verb: one followed by nothing, a preposition, an article or
/// possessive, "very" or an -ly word.
let private startsWithIng (text: string) =
    match wordsOf text |> List.map bare with
    | [ first ] -> isIngWord first
    | first :: next :: _ ->
        isIngWord first && (prepositions.Contains next || verbFollowers.Contains next || next.EndsWith "ly")
    | [] -> false

/// Rule 2: the comma clauses of a sentence, and the trailing phrase that starts at the first clause opening with an
/// -ing word (it runs to the end of the sentence, commas included).
let private clauses (sentence: string) =
    let parts =
        sentence.Split(',') |> Array.map _.Trim() |> Array.filter (fun part -> part <> "") |> List.ofArray

    match parts |> List.tryFindIndex startsWithIng with
    | Some index -> List.take index parts, Some(String.Join(", ", List.skip index parts))
    | None -> parts, None

/// Ends in "a", "an" or "the" and one word ("A large", "a man in a damp").
let private endsInArticleAndWord (clause: string) =
    match List.rev (wordsOf clause) with
    | _ :: article :: _ -> articles.Contains(bare article)
    | _ -> false

/// Rule 3: a clause that ends in an article and one word joins the next (the comma was between two adjectives),
/// unless the next starts with an article of its own.
[<TailCall>]
let rec private joinAdjectives (done': string list) (clauses: string list) =
    match clauses with
    | first :: second :: rest when endsInArticleAndWord first && not (articles.Contains(firstWord second)) ->
        joinAdjectives done' ($"{first} {second}" :: rest)
    | first :: rest -> joinAdjectives (first :: done') rest
    | [] -> List.rev done'

/// Rule 5: cut at a relative clause or a hiding word (the rest dropped), and before an -ing word followed by a
/// preposition (the rest becomes its own piece).
let private cut (piece: string) =
    let relative = Regex.Split(piece, @"\s(?:that|which|who)\s", RegexOptions.IgnoreCase)[0]
    let words = wordsOf relative
    let visible = words |> List.takeWhile (fun word -> not (hidingWords.Contains(bare word)))

    let pose =
        visible
        |> List.pairwise
        |> List.tryFindIndex (fun (word, next) -> isIngWord word && prepositions.Contains(bare next))

    match pose with
    | Some 0
    | None -> [ String.Join(" ", visible) ]
    | Some index -> [ String.Join(" ", List.take index visible); String.Join(" ", List.skip index visible) ]

/// Split at " and " when both sides have at least two words.
let private splitAnd (piece: string) =
    Regex.Split(piece, @"\s+and\s+")
    |> List.ofArray
    |> List.fold
        (fun (pieces: string list) part ->
            match pieces with
            | last :: earlier when (wordsOf last).Length < 2 || (wordsOf part).Length < 2 ->
                $"{last} and {part}" :: earlier
            | _ -> part :: pieces)
        []
    |> List.rev

/// Long outer garments (rule 10, #114): what is worn under one of them is hidden.
let private longGarments =
    set
        [ "robe"
          "robes"
          "cloak"
          "cloaks"
          "coat"
          "coats"
          "gown"
          "gowns"
          "cassock"
          "cassocks"
          "habit"
          "habits" ]

let private overDelimiter = Regex(@"^\s+over\s+an?\s+$", RegexOptions.IgnoreCase)

let private lastWord (text: string) = wordsOf text |> List.tryLast |> Option.map bare |> Option.defaultValue ""

/// Rule 10 (#114): the piece after "X over a(n)" is dropped when X ends in a long outer garment ("sea-grey robes over a
/// chain shirt" -> "sea-grey robes"); a shorter garment keeps it ("breastplate over a blue tunic" -> both).
/// `parts` alternates piece, delimiter, piece, ... as `Regex.Split` with a captured delimiter gives them.
[<TailCall>]
let rec private withoutHidden (kept: string list) (parts: string list) =
    match parts with
    | piece :: delimiter :: _ :: rest when overDelimiter.IsMatch delimiter && longGarments.Contains(lastWord piece) ->
        // The hidden piece goes; the garment stays, and whatever follows is split as before.
        withoutHidden kept (piece :: rest)
    | piece :: _ :: rest -> withoutHidden (piece :: kept) rest
    | [ piece ] -> List.rev (piece :: kept)
    | [] -> List.rev kept

/// Rule 4: split at " with ", " in a(n) ", " over a(n) ", then at " and ".
let private splitPieces (piece: string) =
    Regex.Split(piece, @"(\s+(?:with|in an?|over an?)\s+)", RegexOptions.IgnoreCase)
    |> List.ofArray
    |> withoutHidden []
    |> List.collect splitAnd

/// Rule 8: no leading article or possessive.
[<TailCall>]
let rec private stripLeading (words: string list) =
    match words with
    | first :: rest when leading.Contains(bare first) -> stripLeading rest
    | _ -> words

let private tidy (piece: string) = String.Join(" ", stripLeading (wordsOf piece)).Trim(' ', ',', ':', '"')

/// Rule 6: a piece that starts with an -ing word is kept only when that word holds or wears something.
let private drawable (piece: string) = not (startsWithIng piece) || holdingWords.Contains(firstWord piece)

/// Relative size: not judgeable from one picture (docs/evals.md "Size words"). Build words (stocky, broad) stay.
let private sizeWords =
    set [ "tall"; "short"; "massive"; "huge"; "towering"; "tiny"; "giant"; "enormous"; "small" ]

/// Goes with a size word in front of it ("very tall").
let private intensifiers = set [ "very"; "extremely"; "unusually"; "exceptionally" ]

/// Nouns that make the words before them a description of the body (not of a thing held or worn).
let private buildNouns = set [ "frame"; "build"; "stature" ]

let private bodyNouns =
    set
        [ "man"
          "woman"
          "boy"
          "girl"
          "child"
          "person"
          "elf"
          "dwarf"
          "halfling"
          "gnome"
          "human"
          "orc"
          "goblin"
          "figure"
          "silhouette"
          "shape"
          "creature"
          "beast"
          "wolf" ]
    |> Set.union buildNouns

/// Rule 9: a size word at the start of an attribute is dropped when the attribute describes a body (its head noun,
/// the last word before the first preposition, is a person or creature noun). "tall woman" -> "woman"; "short
/// sword" and "short copper-red hair" stay. Nothing left, or only a build noun, gives "".
let private withoutSize (attribute: string) =
    let words = wordsOf attribute
    let isSizeOrIntensifier word = sizeWords.Contains(bare word) || intensifiers.Contains(bare word)

    let rest = words |> List.skipWhile isSizeOrIntensifier |> List.skipWhile (fun word -> bare word = "and")

    let head =
        rest
        |> List.takeWhile (fun word -> not (prepositions.Contains(bare word)))
        |> List.tryLast
        |> Option.map bare

    // An intensifier alone ("very old man") is not a size word: the run in front must hold one.
    let hasSizeWord =
        words |> List.takeWhile isSizeOrIntensifier |> List.exists (bare >> sizeWords.Contains)

    match hasSizeWord, head with
    | true, _ when List.isEmpty rest -> ""
    | true, Some noun when bodyNouns.Contains noun ->
        match rest with
        | [ only ] when buildNouns.Contains(bare only) -> ""
        | _ -> String.Join(" ", rest)
    | _ -> attribute

/// Face and hair, and small things worn or on the hands (docs/evals.md "Portrait-only attributes", rules 1 and 2).
let private detailWords =
    set
        [ "eye"
          "eyes"
          "eyebrow"
          "eyebrows"
          "freckle"
          "freckles"
          "scar"
          "scars"
          "mole"
          "moles"
          "nose"
          "mouth"
          "lips"
          "teeth"
          "beard"
          "beards"
          "moustache"
          "mustache"
          "sideburns"
          "hair"
          "hairline"
          "braid"
          "braids"
          "locks"
          "tattoo"
          "tattoos"
          "finger"
          "fingers"
          "ring"
          "rings"
          "earring"
          "earrings"
          "pendant"
          "necklace"
          "amulet"
          "brooch"
          "badge"
          "buckle" ]

/// Rule 3: worn at a place on the body that a pose can hide ("at her hip", "across his back"), or slung, sheathed
/// or strapped.
let private position =
    Regex(
        @"\b(?:(?:at|on|across)\s+(?:the|his|her|their|its)\s+(?:hip|belt|side|waist|back)|slung|sheathed|strapped)\b",
        RegexOptions.IgnoreCase
    )

/// A small or facial attribute, asked on the character's portrait only and not on pages (docs/evals.md
/// "Portrait-only attributes"). A whole-word match, so "ring" is not in "earring" or "string".
let portraitOnly (attribute: string) =
    let words = Regex.Split(attribute.ToLowerInvariant(), @"[^a-z]+")
    words |> Array.exists detailWords.Contains || position.IsMatch attribute

/// The attributes of a character's text, in text order (docs/evals.md § 3, rules 1-10).
let attributes (text: string) : string list =
    Regex.Split(text, @"[.;!?]")
    |> List.ofArray
    |> List.map _.Trim()
    |> List.filter (fun sentence -> sentence <> "")
    |> List.collect (fun sentence ->
        let leadingClauses, trailing = clauses sentence
        let trailing = trailing |> Option.filter drawable |> Option.toList
        joinAdjectives [] leadingClauses @ trailing)
    |> List.collect cut
    |> List.collect splitPieces
    |> List.filter drawable
    |> List.filter (sensory.IsMatch >> not)
    |> List.map tidy
    |> List.map withoutSize
    |> List.filter (fun piece -> piece <> "")
    |> List.distinctBy _.ToLowerInvariant()
    |> List.truncate maxAttributes
