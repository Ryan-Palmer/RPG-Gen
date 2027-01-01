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

/// `words` with no accents and no apostrophes, for names of places and people as different hands write them.
let plainWords (text: string) =
    let unaccented =
        (straighten text).Normalize(System.Text.NormalizationForm.FormD)
        |> String.filter (fun symbol ->
            symbol <> '\''
            && System.Globalization.CharUnicodeInfo.GetUnicodeCategory symbol
               <> System.Globalization.UnicodeCategory.NonSpacingMark)

    words unaccented

/// The words with a capital first letter, as a sentence begins.
let capital (words: string) = if words = "" then "" else words.Substring(0, 1).ToUpperInvariant() + words.Substring 1

/// "SleightOfHand" -> "Sleight of Hand": a case's name as words.
let spaced (caseName: string) =
    let words =
        caseName
        |> Seq.mapi (fun index letter ->
            if index > 0 && System.Char.IsUpper letter then $" {letter}" else string letter)
        |> String.concat ""

    words.Replace(" Of ", " of ") // "of" stays lower case; other words keep their capital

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

/// A sum of money and its coin ("ten gold", "10 gp", "a silver piece"; not "a silver ring").
let private sum =
    System.Text.RegularExpressions.Regex(
        @"\b(?:(?<count>"
        + number
        + @")\s*(?<coin>copper|silver|electrum|gold|platinum|cp|sp|ep|gp|pp)\b|an?\s+(?<coin>copper|silver|electrum|gold|platinum)\s+(?:piece|coin))",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
    )

/// Every sum the text names, in gold, in the order of the text: smaller coin counts as gold, rounded up (#329).
let sumsInOrder (text: string) : int list =
    sum.Matches text
    |> Seq.choose (fun found ->
        let count = if found.Groups["count"].Success then numberOf found.Groups["count"].Value else Some 1

        let gold count =
            match System.Char.ToLowerInvariant found.Groups["coin"].Value[0] with
            | 'p' -> count * 10
            | 'g' -> count
            | 'e' -> (count + 1) / 2
            | 's' -> (count + 9) / 10
            | _ -> (count + 99) / 100

        count |> Option.map gold)
    |> Seq.toList

/// The different sums of `sumsInOrder`.
let sums (text: string) = sumsInOrder text |> Set.ofList

/// Some words on one line: every run of white space (line breaks of any kind too) is one space, so a field cannot add
/// lines of its own to a request.
let oneLine (text: string) =
    System.String.Join(" ", text.Split(([||]: char[]), System.StringSplitOptions.RemoveEmptyEntries))
