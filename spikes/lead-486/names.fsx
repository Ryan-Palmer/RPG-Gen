// The five-page marks' own search for a place's name (five-score.fsx), on purpose not the product's rule. Load only.
open System
open RPGGen.Core

/// What a player can read of a page: its narration, its line in the journal and the DM's answers.
let private readable (page: Page) =
    page.Narration :: page.Summary :: (page.Asides |> Option.defaultValue [] |> List.map _.Answer)

let private straight (text: string) = text.Replace('\u2019', '\'')

let private bare (name: string) =
    if name.StartsWith("The ", StringComparison.Ordinal) then name.Substring 4 else name

/// The name stands in the text as whole words.
let rec private wholeFrom (at: int) (comparison: StringComparison) (name: string) (text: string) =
    match text.IndexOf(name, at, comparison) with
    | -1 -> false
    | found ->
        let after = found + name.Length
        let free index = index < 0 || index >= text.Length || not (Char.IsLetterOrDigit text[index])
        (free (found - 1) && free after) || wholeFrom (found + 1) comparison name text

let private search comparison (page: Page) (name: string) =
    readable page |> List.exists (straight >> wholeFrom 0 comparison (straight (bare name)))

/// The name as a name: with its capitals.
let names page name = search StringComparison.Ordinal page name

/// The same words in any case: "the fish market".
let namesAnyCase page name = search StringComparison.OrdinalIgnoreCase page name
