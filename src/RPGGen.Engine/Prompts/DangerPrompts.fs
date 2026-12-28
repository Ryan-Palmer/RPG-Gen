/// What the page tells of a foe who gives way (#570, docs/design/danger-ends.md): code's own sentences, and the
/// Resolver's note. Core (Dangers.fs) decides who gives way, how and why.
module RPGGen.Engine.DangerPrompts

open RPGGen.Core
open RPGGen.Core.Dangers

/// The forms of the sentence for foes of one temper who give way so. Each is true whatever the state is: no weapon, no
/// place, no cause that code does not know. `names`: who; `verb`: the word for one, or for many.
let private forms
    (reason: Reason)
    (temper: Srd.Temperament)
    (how: Yields)
    (names: string)
    (verb: string -> string -> string)
    =
    let backs = verb "backs" "back"
    let isAre = verb "is" "are"
    let goes = verb "goes" "go"

    match how, reason, temper with
    | Yields.StandsDown, Reason.Elsewhere, _ ->
        [ $"""{names} {verb "wants" "want"} something else here than a fight, and {verb "stays" "stay"} without a threat."""
          $"""{names} {verb "gives" "give"} up the threat and {verb "stays" "stay"}, but not for a fight.""" ]
    | Yields.StandsDown, Reason.Won, _ ->
        [ $"""That is enough for {names}, who {backs} down but {verb "stays" "stay"}."""
          $"""{names} {verb "gives" "give"} up the threat, and {verb "stays" "stay"} to hear the party out."""
          $"""It works: {names} {backs} down and {verb "stays" "stay"} where the party can speak to them.""" ]
    | Yields.StandsDown, _, Srd.Cowardly ->
        [ $"""{names} {verb "does" "do"} not like the odds, and {backs} down, but {verb "stays" "stay"}."""
          $"""{names} {verb "loses" "lose"} the nerve for a fight, and {verb "stays" "stay"} to hear the party out.""" ]
    | Yields.StandsDown, _, Srd.Disciplined ->
        [ $"""{names} {verb "sees" "see"} no more cause to strike, and {verb "stays" "stay"} to hear the party out."""
          $"""{names} {verb "judges" "judge"} that this needs no fight, and {verb "stays" "stay"} where the party can speak to them.""" ]
    | Yields.StandsDown, _, _ ->
        [ $"""{names} {verb "has" "have"} no heart for a fight after all, and {verb "stays" "stay"} to hear the party out."""
          $"""Nothing comes of the threat: {names} {verb "gives" "give"} it up, and {verb "stays" "stay"}.""" ]
    | Yields.Goes _, _, Srd.Mindless ->
        [ $"""{names} {verb "turns" "turn"} away, heedless of the party, and {isAre} gone."""
          $"""{names} {verb "loses" "lose"} all interest in the party and {verb "wanders" "wander"} off."""
          $"""{names} {verb "moves" "move"} off without a look back, and {isAre} gone.""" ]
    | Yields.Goes _, Reason.Won, _ ->
        [ $"""That is enough for {names}, who {verb "makes" "make"} off."""
          $"""{names} {verb "has" "have"} had enough of the party, and {verb "gets" "get"} away from there."""
          $"""{names} {verb "gives" "give"} ground, {verb "turns" "turn"} away and {isAre} gone.""" ]
    | Yields.Goes _, Reason.Elsewhere, _ ->
        [ $"""{names} {verb "has" "have"} more pressing matters than a fight, and {goes} off."""
          $"""{names} {verb "wants" "want"} something else than a fight, {verb "lets" "let"} the party be and {goes} off.""" ]
    | Yields.Goes _, _, Srd.Cowardly ->
        [ $"""{names} {verb "does" "do"} not like the odds, and {verb "slips" "slip"} away."""
          $"""{names} {verb "thinks" "think"} better of it: the party is not worth the risk. {names} {verb "makes" "make"} off."""
          $"""{names} {verb "loses" "lose"} the nerve for a fight, and {verb "clears" "clear"} out.""" ]
    | Yields.Goes _, _, Srd.Disciplined ->
        [ $"""{names} {verb "sees" "see"} no more cause to strike, and {goes} off."""
          $"""{names} {verb "judges" "judge"} that this needs no fight, {verb "turns" "turn"} away and {goes} off.""" ]
    | Yields.Goes _, _, _ ->
        [ $"""{names} {verb "turns" "turn"} away from the party and {isAre} gone."""
          $"""{names} {verb "gives" "give"} the party up and {verb "slips" "slip"} away."""
          $"""{names} {verb "finds" "find"} the party too much trouble, and {verb "makes" "make"} off.""" ]
    | Yields.LosesThem _, _, _ ->
        [ $"""{names} {verb "looks" "look"} for the party, {verb "finds" "find"} nobody and {goes} off."""
          $"""{names} {verb "loses" "lose"} track of the party and {goes} off.""" ]
    | Yields.HangsBack, _, _ ->
        [ $"""{names} {verb "hangs" "hang"} back and {verb "comes" "come"} no closer."""
          $"""{names} {verb "stops" "stop"} short, and will not attack the party.""" ]
    | Yields.HoldsBack, _, _ ->
        [ $"""{names} {verb "wants" "want"} something else here than a fight, and {verb "does" "do"} not attack."""
          $"""{names} {verb "keeps" "keep"} a distance from the party, and {verb "does" "do"} not attack."""
          $"""{names} {verb "has" "have"} other plans than a fight just now, and {verb "holds" "hold"} back.""" ]

/// Code's sentences for the foes who give way on page `number`, whose form changes from page to page. `world`: any state
/// that has them.
let told (world: World) (number: int) (reason: Reason) (foes: (CharacterId * Yields) list) =
    let temperOf foe = Srd.temperament (world.Characters.TryFind foe |> Option.bind _.StatBlock)

    let kindOf =
        function
        | Yields.StandsDown -> 0
        | Yields.Goes _ -> 1
        | Yields.LosesThem _ -> 2
        | Yields.HangsBack -> 3
        | Yields.HoldsBack -> 4

    foes
    |> List.groupBy (snd >> kindOf)
    |> List.map (fun (_, group) ->
        let distinct = group |> List.map (fst >> Slice.name world) |> List.distinct
        // Two foes may have one name.
        let names =
            if distinct.Length = 1 && group.Length > 1 then $"every {distinct.Head}" else Names.joinAnd distinct

        let verb one many = if distinct.Length = 1 then one else many
        let foe, how = group.Head
        let forms = forms reason (temperOf foe) how names verb
        let sentence = forms[number % forms.Length]
        $"{System.Char.ToUpperInvariant sentence[0]}{sentence[1..]}")
    |> String.concat " "

/// The Resolver's note on the page after `pages` whose danger ends so, instead of the danger's own line (NotebookPrompts).
let note (pages: Page list) (world: World) (actions: PlannedAction list) (reason: Reason) =
    match told world pages.Length reason (yielding pages world actions reason) with
    | "" -> ""
    | sentence ->
        $"\n\nTHE DANGER ENDS ON THIS PAGE. First let the party's action happen. No blow lands, and nobody attacks the party. Then code ends your beat with this: \"{sentence}\" Lead up to it, and do not say it yourself."
