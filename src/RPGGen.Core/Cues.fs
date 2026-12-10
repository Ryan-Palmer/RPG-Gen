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

/// Words in double quotes (straight or curly) are someone's spoken line, not the player's own voice.
let private quoted = Regex("\"[^\"]*\"|“[^”]*”", RegexOptions.CultureInvariant)

/// The text with every quoted line blanked out: `Bram says "I will hold it"` is not the player speaking as I.
let outsideQuotes (text: string) = quoted.Replace(text, " ")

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
          "beds" ]

/// The words of a text, lower case: runs of letters and digits ("Guard's" gives "guard" and "s").
let words (text: string) = Regex.Matches(text.ToLowerInvariant(), "[a-z0-9]+") |> Seq.map _.Value |> Set.ofSeq

/// Words of a name that never name anyone on their own ("The Chapel Keeper" is not named by every "the").
let private notNaming = set [ "the"; "and"; "of" ]

/// Does the text name someone with this name and id: the id, or any name word of 3+ letters as a whole word,
/// or its plural ("the guards" names a Customs Guard)? Whole words, so "old" in "told" or "rat" in "crate"
/// names nobody (8 Dec: Old Tam, attacked by a forced target).
let namesSomeone (name: string) (id: string) (text: string) =
    let found = words text

    // The id as a whole token ("old-tam", not "pip" in "pipe").
    Regex.IsMatch(text.ToLowerInvariant(), @"(?<![a-z0-9-])" + Regex.Escape id + @"(?![a-z0-9-])")
    || words name
       |> Set.exists (fun word ->
           word.Length >= 3
           && not (notNaming.Contains word)
           && (found.Contains word || found.Contains(word + "s") || found.Contains(word + "es")))

/// Words about poison ("draws the poison out", "the poisoned guard"): Lay on Hands then ends the Poisoned condition
/// rather than healing (#27).
let poison = Regex(@"\b(?:poison|venom)", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)
