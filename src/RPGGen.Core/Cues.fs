/// Word cues in the player's text: cheap tests that decide whether a side question is worth asking.
module RPGGen.Core.Cues

open System.Text.RegularExpressions

/// Matches any of `words` as a whole word, in any case. An entry may be a regex fragment ("keeps?", "carr\w*").
let wholeWords (words: string list) =
    let alternatives = String.concat "|" words
    Regex(@"\b(" + alternatives + @")\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// Words that can mark an object as someone's own, or say who holds it (the object check's copy call).
let ownership =
    wholeWords
        [ "his"
          "her"
          "their"
          "my"
          "its"
          "with"
          "using"
          @"carr\w*"
          "keeps?"
          "holds?"
          "has"
          "had" ]

/// Words for the speaker: the player speaking as one party member ("I climb while Bram holds the rope").
let firstPerson = wholeWords [ "I"; "me"; "my"; "myself" ] // not "mine": a mine cart

/// .NET keeps only 15 patterns of the static `Regex` methods, and the rules build one for each name and word: past that,
/// every call reads its pattern anew. Each program calls this once as it starts.
let keepPatterns () = Regex.CacheSize <- 2000

/// Words in double quotes (straight or curly) are someone's spoken line, not the player's own voice.
let private quoted = Regex("\"[^\"]*\"|“[^”]*”", RegexOptions.CultureInvariant)

/// The text with every quoted line blanked out: `Bram says "I will hold it"` is not the player speaking as I.
let outsideQuotes (text: string) = quoted.Replace(text, " ")

/// Only the quoted lines.
let insideQuotes (text: string) = quoted.Matches text |> Seq.map _.Value |> String.concat " "

/// A line opened with one kind of mark and closed, as speech is, with the other: `'Go!"` or `"Go!'`.
let private crossed =
    Regex(
        """(?<![\w'"])(?:'(?<says>(?:[^'"\n]|(?<=\w)'(?=\w))+[.,!?…])"|"(?<says>(?:[^'"\n]|(?<=\w)'(?=\w))+[.,!?…])'(?![\w'"]))""",
        RegexOptions.CultureInvariant
    )

let private sentenceEnd = Regex(@"[.!?…]\s+", RegexOptions.CultureInvariant)

/// "said Mira", "she whispers": what stands after a spoken line, and is none.
let private tag =
    Regex(
        @"^\s*(?:\w+\s+)?(?:says?|said|asks?|asked|shouts?|shouted|whispers?|whispered|repl(?:y|ies|ied)|cries|cried|calls?|called|mutters?|muttered)\b",
        RegexOptions.CultureInvariant ||| RegexOptions.IgnoreCase
    )

/// The player's words with a slip in the marks of a spoken line put right (#672), so that the line is still heard as one:
/// two kinds of mark on one line, or a line that is closed and was never opened. Straight double marks only; words whose
/// marks are in pairs are left as they are, and so is a line that is never closed, since nobody knows where it ends.
let mendQuotes (text: string) =
    let marksIn (part: string) = part |> Seq.filter ((=) '"') |> Seq.length

    let paired =
        crossed.Replace(
            text,
            fun (found: Match) ->
                if marksIn (text.Substring(0, found.Index)) % 2 = 0 then
                    "\"" + found.Groups["says"].Value + "\""
                else
                    found.Value
        )

    let pieces = paired.Split '"'

    // Pieces 0, 2, 4... stand outside the marks: one that runs right up to its mark, with no space, was a line.
    let orphan =
        if marksIn paired % 2 = 0 then
            None
        else
            [ 0..2 .. pieces.Length - 2 ]
            |> List.tryFind (fun index ->
                let piece = pieces[index]

                piece <> ""
                && (System.Char.IsLetter piece[piece.Length - 1] || ".,!?…".Contains piece[piece.Length - 1]))

    match orphan with
    | None -> paired
    | Some index ->
        let piece = pieces[index]

        let start =
            sentenceEnd.Matches piece
            |> Seq.map (fun found -> found.Index + found.Length)
            |> Seq.filter (fun after -> after < piece.Length)
            |> Seq.tryLast
            |> Option.defaultValue (piece.Length - piece.TrimStart().Length)

        let mended =
            // Only who said the last line stands before the mark: the mark is one too many.
            if tag.IsMatch(piece.Substring start) then
                piece
            else
                $"{piece.Substring(0, start)}\"{piece.Substring start}\""

        String.concat "\"" (Array.truncate index pieces)
        + (if index = 0 then "" else "\"")
        + mended
        + String.concat "\"" (Array.skip (index + 1) pieces)

/// "I, Mira, ...", "I'm Mira", "I am Mira": the one word right after the speaker introduces themself (to be tested
/// for a name). Only the next word: "I'm helping Bram up" does not make the speaker Bram.
let private introduction =
    Regex(@"\bI(?:\s*,|['’]m|\s+am)\s+([A-Za-z][\w-]*)", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// The word after each place the speaker says who they are.
let introductions (text: string) = introduction.Matches text |> Seq.map _.Groups[1].Value |> List.ofSeq

/// Words that speak for the whole party rather than one member.
let group =
    wholeWords
        [ "we"
          "us"
          "our"
          "they"
          "them"
          "everyone"
          "everybody"
          "all"
          "together"
          "party"
          "both"
          "others"
          "rest" ]

/// This pronoun does something of its own ("and she shoots it", "while he holds the rope"), rather than being talked about
/// ("whether he is lying", "unless she steps aside").
let doer (subject: string) =
    Regex(
        $@"(?:^|[.;,]|\b(?:and|then|but|while))\s*\b{subject}\b(?!['’])",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Words that could mean a rest (the rest check).
let rest =
    wholeWords
        [ "rest"
          "rests"
          "resting"
          "sleep"
          "sleeps"
          "sleeping"
          "slept"
          "camp"
          "camping"
          "night"
          "overnight"
          "dawn"
          "morning"
          "sunrise"
          "breath"
          "breather"
          "bed"
          "beds"
          "bunk"
          "bunks"
          "turn in"
          "turns in" ]

let private watch =
    Regex(
        @"\b(?:watch(?:es|ing)?|guards|(?:stands?|standing|keeps?|keeping|on|mounts?)\s+guard|lookout|look-out|sentry|awake|sits?\s+up)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Somebody lies down, or the watches of a night are shared out.
let private liesDown =
    Regex(
        @"\b(?:sleeps?|sleeping|rests?|resting|camps?|camping|beds?|bunks?|turns?\s+in|in\s+turns|(?:takes?|taking)\s+turns|(?:first|second|third|last|two|three)\s+watch(?:es)?)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Somebody stays awake while others may sleep: "Bram takes the first watch and we sleep" (docs/design/night-watch.md). Not a night that they
/// all sit through: "Bram keeps his watch while Mira nurses Elara through the night".
let isWatchedSleep (text: string) = watch.IsMatch text && liesDown.IsMatch text

/// The words of a text, lower case: runs of letters and digits ("Guard's" gives "guard" and "s").
let words (text: string) = Regex.Matches(text.ToLowerInvariant(), @"[\p{L}0-9]+") |> Seq.map _.Value |> Set.ofSeq

/// Words of a name that never name anyone on their own ("The Chapel Keeper" is not named by every "the").
let private notNaming =
    set [ "the"; "and"; "of"; "a"; "an"; "in"; "on"; "at"; "by"; "to"; "from"; "with"; "for" ]

/// Words of a name that describe, not identify: an age, a size, a colour, a look ("Old" Tam, "Young" Pell). Many
/// things share them ("the old tree"), so they name someone only when nothing else in the name can (#157).
let private modifiers =
    set
        [ "old"
          "young"
          "elder"
          "new"
          "big"
          "little"
          "small"
          "large"
          "tall"
          "short"
          "great"
          "grand"
          "dark"
          "pale"
          "grey"
          "gray"
          "black"
          "white"
          "red"
          "green"
          "blue"
          "brown"
          "golden"
          "lone"
          "lost"
          "wise"
          "poor"
          "good"
          "mad" ]

/// Is this a word that describes and does not name ("Old", "Black")?
let describes (word: string) = modifiers.Contains(word.ToLowerInvariant())

/// The pattern for `word` not touching a character of `letters` (a regex character-class body) on either side. The
/// variants differ only in which characters count as part of a word: lower case with "-" (`wordPattern`), lower case
/// and digits ("oil" in "oil-lamp"), or both cases.
let boundedPattern (letters: string) (word: string) =
    $"(?<![{letters}])"
    + (Regex.Escape(Text.straighten word)).Replace("'", Text.apostrophe)
    + $"(?![{letters}])"

/// The pattern for `word` as a whole token in lower-case text (not inside "pipe" or "old-tam").
let wordPattern (word: string) = boundedPattern "a-z0-9-" word

/// The text (lower case) holds `word` as a whole token.
let hasWord (word: string) (lower: string) = Regex.IsMatch(lower, wordPattern word)

/// The words of a name that identify it, as the name writes them: 3+ letters, not "the", "and" or "of", and not a
/// describing word ("Old" Tam) unless the name has nothing else ("Salt Ledger" gives "Salt" and "Ledger"). A name with no
/// other word that long keeps its short ones ("Bo", "Old Bo").
let namingWords (name: string) =
    let written =
        Regex.Matches(name, @"[\p{L}0-9]+")
        |> Seq.map _.Value
        |> Seq.filter (fun word -> not (notNaming.Contains(word.ToLowerInvariant())))
        |> List.ofSeq

    let distinctive = written |> List.filter (fun word -> not (modifiers.Contains(word.ToLowerInvariant())))
    let naming = if distinctive.IsEmpty then written else distinctive
    let long = naming |> List.filter (fun word -> word.Length >= 3)

    if long.IsEmpty then naming else long

/// Whose it is, in a name: "Fenn's Quarterstaff" is named by "quarterstaff", never by "Fenn".
let owner = Regex(@"\b\w+['’]s\b", RegexOptions.CultureInvariant)

/// `namingWords` without the owner's: "Vane's Clerk" is named by "Clerk", for Vane is somebody else.
let ownNamingWords (name: string) =
    match namingWords (owner.Replace(name, " ")) with
    | [] -> namingWords name
    | own -> own

/// Does the text name someone with this name and id: the id, or a name word of 3+ letters as a whole word, or
/// its plural ("the guards" names a Customs Guard)? Whole words, so "old" in "told" or "rat" in "crate" names
/// nobody (8 Dec: Old Tam, attacked by a forced target). A describing word ("old") does not name someone while
/// the name has another word: "the old tree" is not Old Tam, "Tam" and "Old Tam" are (#157).
let namesSomeone (name: string) (id: string) (text: string) =
    let found = words text

    // The id as a whole token ("old-tam", not "pip" in "pipe").
    hasWord id (text.ToLowerInvariant())
    || ownNamingWords (name.ToLowerInvariant())
       |> List.exists (fun word ->
           found.Contains word
           // Al is no ale.
           || (word.Length >= 3 && (found.Contains(word + "s") || found.Contains(word + "es"))))

/// Why an act at somebody whom its words do not name is refused: it says what the player aimed at. The person whom the model
/// had to pick from its list is not told: they said nothing of them.
let nobodyMeant (intent: string) = $"nobody here is its target ({intent})"

/// A thing's name without its owner's.
let ownName (item: Item) = owner.Replace(item.Name, " ")

/// Does the text name this thing, by any word of its name that is not its owner's?
let namesThing (text: string) (item: Item) = namesSomeone (ownName item) (Id.item item.Id) text

/// Words about poison ("draws the poison out", "the poisoned guard"): Lay on Hands then ends the Poisoned condition
/// rather than healing (#27).
let poison = Regex(@"\b(?:poison|venom)", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)
