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
