/// What the page tells of a foe who gives way (#570, docs/design/danger-ends.md): code's own sentences, and the
/// Resolver's note. Core (Dangers.fs) decides who gives way, how and why.
module RPGGen.Engine.DangerPrompts

open RPGGen.Core

/// Code's sentences for the foes who gave way, by what they do. `world`: any state that has them.
let told (world: World) (reason: Dangers.Reason) (foes: (CharacterId * Dangers.Yields) list) =
    let because =
        match reason with
        | Dangers.Reason.Won -> "What the party did works. "
        | Dangers.Reason.Before
        | Dangers.Reason.Hidden
        | Dangers.Reason.Elsewhere -> ""

    let kindOf =
        function
        | Dangers.Yields.StandsDown -> 0
        | Dangers.Yields.Goes _ -> 1
        | Dangers.Yields.LosesThem _ -> 2
        | Dangers.Yields.HangsBack -> 3
        | Dangers.Yields.HoldsBack -> 4

    foes
    |> List.groupBy (snd >> kindOf)
    |> List.map (fun (_, group) ->
        let distinct = group |> List.map (fst >> Slice.name world) |> List.distinct
        // Two foes may have one name.
        let isEvery = distinct.Length = 1 && group.Length > 1
        let names = if isEvery then $"Every {distinct.Head}" else Names.joinAnd distinct
        let verb one many = if distinct.Length = 1 then one else many

        match snd group.Head with
        | Dangers.Yields.StandsDown when reason.IsElsewhere ->
            $"""{names} {verb "wants" "want"} something else here than a fight, and {verb "gives" "give"} up the threat."""
        | Dangers.Yields.StandsDown ->
            $"""{names} {verb "gives" "give"} up the threat and will not attack the party."""
        | Dangers.Yields.Goes _ -> $"""{names} {verb "turns" "turn"} away from the party and {verb "is" "are"} gone."""
        | Dangers.Yields.LosesThem _ ->
            $"""{names} {verb "finds" "find"} nobody, {verb "goes" "go"} away and {verb "is" "are"} gone."""
        | Dangers.Yields.HangsBack -> $"""{names} {verb "hangs" "hang"} back and will not attack the party."""
        | Dangers.Yields.HoldsBack ->
            $"""{names} {verb "wants" "want"} something else here than a fight, and {verb "does" "do"} not attack.""")
    |> String.concat " "
    |> fun sentences -> if sentences = "" then "" else because + sentences

/// The Resolver's note on a page whose danger ends so, instead of the danger's own line (NotebookPrompts).
let note (world: World) (reason: Dangers.Reason) =
    match told world reason (Dangers.yielding world reason) with
    | "" -> ""
    | sentence ->
        $"\n\nTHE DANGER ENDS ON THIS PAGE. First let the party's action happen. No blow lands, and nobody attacks the party. Then code ends your beat with this: \"{sentence}\" Lead up to it, and do not say it yourself."
