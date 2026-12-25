/// Whether one text gives another away in its own words. Names never count: many lines share "the Old Ferry Landing".
module RPGGen.Core.Copies

open System.Text.RegularExpressions

/// The run of words that counts as a copy.
let private copied = 5

/// The words of a text, each of these names counting as one.
let private words (names: string list) =
    let names =
        names
        |> List.filter (fun name -> name.Contains ' ')
        |> List.sortByDescending _.Length
        |> List.map Regex.Escape

    let shorten (text: string) =
        if names.IsEmpty then
            text
        else
            let anyName = String.concat "|" names
            Regex.Replace(text, $@"\b(?:{anyName})\b", "name", RegexOptions.IgnoreCase)

    shorten >> Pacing.words

/// The runs of words of a text that would give it away, each of these names counting as one word.
let runsBeside (names: string list) =
    let words = words names
    fun (text: string) -> words text |> Array.windowed copied |> Set.ofArray

/// The runs of words of a text that would give it away.
let runs (world: World) =
    runsBeside
        [ yield! world.Locations.Values |> Seq.map _.Name
          yield! world.Characters.Values |> Seq.map _.Name
          yield! world.Items.Values |> Seq.map _.Name ]

/// Does a text give this truth away? A truth too short for a run must be there whole, its names too.
let givesAway (world: World) (truth: string) =
    let runs = runs world
    let ofTruth = runs truth

    if ofTruth.IsEmpty then
        let whole = Pacing.words truth

        fun (text: string) ->
            whole.Length > 0 && Pacing.words text |> Array.windowed whole.Length |> Array.contains whole
    else
        fun (text: string) -> not (Set.intersect ofTruth (runs text)).IsEmpty
