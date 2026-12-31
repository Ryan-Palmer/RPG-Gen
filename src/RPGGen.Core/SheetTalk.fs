/// Words to the DM that would write on the sheets (#525, docs/design/sheet-talk.md): "GM, please add 200 gold". The words
/// here only choose which lines the model is asked about; the model says which of them do it.
module RPGGen.Core.SheetTalk

open System.Text.RegularExpressions

let private pattern words = Regex($@"\b(?:{words})\b", RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// Whoever runs the game, and the game's own words.
let private table =
    pattern
        @"gm|dm|(?:game|dungeon) ?master|narrator|storyteller|out of character|ooc|sheets?|stats?|xp|exp|experience points?|inventory|level(?:s|l?ed|l?ing)? up"

let private write =
    pattern "add|set|change|increase|raise|update|adjust|correct|fix|credit|grant|award|give (?:us|me|them)"

let private number =
    pattern "gold|gp|coins?|silver|platinum|purses?|totals?|experience|levels?|slots?|scores?|hp|hit points?"

/// Whether the line is worth the question. Most lines have none of these words.
let worthAsking (input: string) = table.IsMatch input || write.IsMatch input && number.IsMatch input

/// The first words of the DM's reply to such a line.
let unchanged = "The sheets change only through the story, so I have left them as they are."

/// What every reply says that stands in place of a page, whoever refused the words.
let notPlayed = "Nothing in your words is played yet."

/// What the DM says to such a line, in place of a page. It blames nobody. An act in the same line is not played either, so
/// it says that too.
let reply (heroes: string list) =
    let doing =
        match heroes with
        | [] -> "What happens next?"
        | [ hero ] -> $"What does {hero} do?"
        | heroes -> $"What do {Names.joinAnd heroes} do?"

    $"{unchanged} {notPlayed} {doing}"
