/// Text shared by every matcher: one place that decides what a word is, so a curly apostrophe never splits one (#217).
module RPGGen.Core.Text

open System.Text.RegularExpressions

/// The text with curly apostrophes (’ ‘) made straight, so "Mira’s" and "Mira's" are the same text to every matcher.
let straighten (text: string) = text.Replace('’', '\'').Replace('‘', '\'')

/// A regex fragment matching one apostrophe of either kind, for a pattern written with a straight one.
let apostrophe = "['’‘]"

let private wordToken = Regex(@"[a-z']*[a-z][a-z']*", RegexOptions.CultureInvariant)

/// The lower-cased words of a text: letters and apostrophes, either kind ("mira's", "don't"). A quote mark alone is no word.
let words (text: string) = wordToken.Matches(straighten (text.ToLowerInvariant())) |> Seq.map _.Value |> Seq.toArray

/// Coin in words: gold, silver or copper, whichever is whole.
let money (cp: int) =
    if cp % 100 = 0 then $"{cp / 100} gp"
    elif cp % 10 = 0 then $"{cp / 10} sp"
    else $"{cp} cp"

/// Number words a distance or a price may be written in.
let private numberWords =
    Map
        [ "one", 1
          "two", 2
          "three", 3
          "four", 4
          "five", 5
          "six", 6
          "seven", 7
          "eight", 8
          "nine", 9
          "ten", 10
          "eleven", 11
          "twelve", 12
          "thirteen", 13
          "fourteen", 14
          "fifteen", 15
          "sixteen", 16
          "seventeen", 17
          "eighteen", 18
          "nineteen", 19
          "twenty", 20
          "thirty", 30
          "forty", 40
          "fifty", 50
          "sixty", 60
          "seventy", 70
          "eighty", 80
          "ninety", 90
          "hundred", 100 ]

/// A regex fragment matching a number in figures or in one or two words: "40", "1,500", "forty-five", "two hundred".
let number =
    let word = "(?:" + String.concat "|" numberWords.Keys + ")"
    @"(?:\d[\d,]*|" + word + "(?:[- ]" + word + ")?)"

/// What a `number` says: "forty-five" is 45, "two hundred" is 200, "hundred" (of "a hundred") is 100.
let numberOf (written: string) =
    match System.Int32.TryParse(written.Replace(",", "")) with
    | true, value -> Some value
    | _ ->
        written.ToLowerInvariant().Split([| '-'; ' ' |], System.StringSplitOptions.RemoveEmptyEntries)
        |> Array.map numberWords.TryFind
        |> Array.fold (Option.map2 (fun total part -> if part = 100 then max 1 total * part else total + part)) (Some 0)
