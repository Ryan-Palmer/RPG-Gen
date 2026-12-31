/// What came of the party's acts, told to both writers (#382, docs/design/refused-acts.md): a look that finds nothing, whose
/// page tells what is in plain sight and gives no clue, and an act refused for magic the hero has not got (#590). Empty on
/// a page with neither, whose requests are then as they were. Never on a round page or an aftermath, which have their own
/// notes.
module RPGGen.Engine.OutcomePrompts

open System.Text.RegularExpressions
open RPGGen.Core

/// What the players can see where they stand: the people, the things and the ways on. Nothing hidden, and nothing the arc
/// made that no page has named; nor a thing that a clue on offer names (`clues`: their words), which would give it away.
let private plainSight (seen: PlayersView.Seen) (clues: Set<string> list) =
    let world = seen.World
    let here = world.PartyLocation

    let people =
        PlayersView.present world
        |> List.filter (fun character ->
            not (List.contains character.Id world.Party) && PlayersView.showsCharacter seen character.Id)
        |> List.map (fun character -> if character.Life = Dead then $"{character.Name} (dead)" else character.Name)

    let things =
        World.itemsAt here world
        |> List.filter (fun item ->
            not (item.Tags.Contains "destroyed")
            && PlayersView.showsItem seen item.Id
            && not (clues |> List.exists (Set.isSubset (Objects.words item.Name))))
        |> List.map _.Name

    let ways =
        world.Locations.TryFind here
        |> Option.map _.Exits
        |> Option.defaultValue []
        |> List.filter (PlayersView.showsExit seen here)
        |> List.map _.Label.TrimEnd('.')

    let place = world.Locations.TryFind here |> Option.map _.Name |> Option.toList
    place @ people @ things @ ways |> List.distinct |> String.concat "; "

/// Told of by name: some intents leave the actor out ("looks under the boat").
let private meant (actor: Character) (action: PlannedAction) =
    let said = action.Intent.Trim().TrimEnd '.'
    if (Spellcasting.namedAt actor said).IsSome then said else $"{actor.Name}: {said}"

/// Words that ask for magic. They only ever keep the note away: an act or a line without one is not told of (#590).
let private asksForMagic =
    Regex(
        @"\b(cast(s|ing)?|spells?|cantrips?|magic\w*|conjur\w*|summon\w*|channel\w*|chant\w*|charm\w*|wards?|rituals?|incantations?|enchant\w*|divine|arcane|holy)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// A refusal that says the hero has no such magic: code's own, or the Interpreter's, which sees the sheet. Not one about
/// the target, nor a thing or a fact the hero does not know.
let private wantsMagic =
    Regex(
        @"^only magic could do that|\bcasts no spells\b|\byet \(a level|\bdoes not (know|have)\b(?! (what|where|who|how|why|which|if|whether|that)\b)[^;(]*\b(spells?|cantrips?|magic|magical|spellcasting)\b",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Why `actor`'s act was refused, when it was the magic that they have not got (#590). Any other refusal stays untold: most
/// say that a thing or a person is not there, which the pages before often deny. So does an act that asks for no magic (all
/// acts of a hero are refused with their cast), and one that names a spell they do know: there the refusal is in doubt.
let private noMagic (actor: Character) (action: PlannedAction) (reason: string) =
    let known = actor.Spells |> Option.defaultValue Set.empty

    // What they lack stands before any list of what they do know ("Pip does not know a light spell; he knows ...").
    let lacks = reason.Split([| ';'; '(' |])[0]

    let unknown = Set.difference (Spellcasting.namedSpells lacks) known |> Seq.tryPick Spells.tryFind

    let isLacking =
        wantsMagic.IsMatch reason
        || unknown |> Option.exists (fun spell -> lacks.Contains $"does not know {spell.Name}")

    let namesKnown = not (Set.intersect known (Spellcasting.namedSpells action.Intent)).IsEmpty

    if not isLacking || namesKnown || not (asksForMagic.IsMatch action.Intent) then
        None
    else
        match unknown, known |> Seq.choose Spells.tryFind |> Seq.map _.Name |> List.ofSeq with
        | Some spell, [] -> Some $"{actor.Name} does not know the spell {spell.Name}."
        | Some spell, spells ->
            Some
                $"""{actor.Name} does not know the spell {spell.Name}. {actor.Name} knows only these spells: {String.concat ", " spells}."""
        | None, _ -> Some $"it would take magic, and {actor.Name} has no spell for it."

/// Those whom the words name and who have left (#622), or whom a spell was meant for and refused as they are elsewhere (#624). `mayMeet`: the
/// Resolver may still bring them together, with an op for it.
let notHere (mayMeet: bool) (now: World) (mechanics: Mechanics.Outcome) (pages: Page list) (said: string) =
    let named = NotHere.named (PlayersView.world pages now) said
    let gone = NotHere.gone pages named
    let sought = CastChoice.soughtByMagic now said mechanics.Played named

    match named |> List.filter (fun person -> List.contains person gone || List.contains person sought) with
    | [] -> ""
    | people ->
        let names = people |> List.map _.Name |> Names.joinAnd
        let is = if people.Length = 1 then "is" else "are"
        let where = if sought.IsEmpty then "gone and at another place" else "at another place"

        let told, meeting =
            if mayMeet then
                "the Beat",
                " Only if the player's words go after them, go to them or call them back may they meet: then the answer first moves one to the other (MoveCharacter or MoveParty)."
            else
                "the page", ""

        let tried =
            if sought.IsEmpty then
                ""
            else
                $" What is tried for or on {Names.joinAnd (sought |> List.map _.Name)} finds nobody there and does nothing, and {told} says so."

        $"\n\nNOT HERE: {names} {is} {where}, whatever the player's words say. Where the words speak to {names}, {told} says that nobody is there to hear them.{tried} {names} {is} neither seen nor heard, does nothing, and gives or takes nothing.{meeting}"

/// The party's acts refused for want of magic (#590), on a page whose line asks for magic: the Interpreter gives a plain
/// look a magical purpose, and the page is not told of a refusal that the player's words did not earn.
let private notDone (before: World) (mechanics: Mechanics.Outcome) (said: string) =
    if not (asksForMagic.IsMatch said) then
        []
    else
        mechanics.Played
        |> List.choose (fun (action, rolls) ->
            match before.Characters.TryFind action.Actor with
            | Some actor when Sheet.canAct actor && List.contains actor.Id before.Party ->
                rolls
                |> List.tryPick (function
                    | Refused(who, reason) when who = actor.Id -> noMagic actor action reason
                    | _ -> None)
                |> Option.map (fun why -> $"NOT DONE: {meant actor action}. Why: {why}")
            | _ -> None)

/// The party's failed looks, as they were meant.
let private failedLooks (before: World) (mechanics: Mechanics.Outcome) =
    mechanics.Played
    |> List.choose (fun (action, rolls) ->
        match before.Characters.TryFind action.Actor, action.Kind with
        | Some actor, Check _ when Sheet.canAct actor && Denials.failedLook before.Party actor.Id rolls ->
            Some(meant actor action)
        | _ -> None)

let private lookLines (before: World) (now: World) (mechanics: Mechanics.Outcome) (pages: Page list) =
    match failedLooks before mechanics with
    | [] -> []
    | looks ->
        let clues =
            Notebook.cluesOnOffer before pages.Length |> List.map (fun (_, clue) -> Objects.words clue.Text)

        let sight = plainSight (PlayersView.seen pages "" now) clues

        // With something won on the page, a clue may still come of that.
        let noClue =
            if Denials.foundNothing before mechanics.Rolls && (WayClue.told mechanics.Events).IsNone then
                "Give no new clue, and no hint that there is something to find."
            else
                "This look itself gives no clue, and no hint that there is something to find."

        [ yield! looks |> List.map (fun look -> $"FOUND NOTHING: {look}.")
          $"In plain sight here: {sight}."
          $"Tell something of what is in plain sight. {noClue}"
          // What a job's place shows (#334) is no find: the players have been told of it.
          for shown in JobVisit.inSight before pages do
              $"FOUND NOTHING means nothing more than this, which the party has seen already and still sees: {shown} Never write that it is gone, blank or empty of meaning; only that they cannot tell yet what it means." ]

/// For the Resolver alone: the players have never heard of a thing that lies here (evening 5, Core/ThereToFind.fs).
let unshownNote (before: World) (mechanics: Mechanics.Outcome) (pages: Page list) =
    match ThereToFind.here pages before mechanics.Rolls with
    | None -> ""
    | Some item ->
        let name = WayClue.inSentence item.Name

        $"\n\nNOT SHOWN YET: no page has told of {name}, which lies here. An act that is won and that searches this place or digs here finds it: then the Beat and the Summary tell of it by its name. After any other act, and after a search that is lost, the answer neither names it nor hints at it."

/// The note, at the end of the Resolver's request and of the storyteller's: what came of the acts, and the way that code
/// found on this page (#469). `now`: the world its reader is shown (after the dice, and for the storyteller after the page's
/// ops too), which says what is in plain sight. `said`: the player's line.
let note (before: World) (now: World) (mechanics: Mechanics.Outcome) (pages: Page list) (said: string) =
    let refused = notDone before mechanics said

    let outcome =
        [ yield! refused
          if not refused.IsEmpty then
              "Let the page say once, in the story's own words, why it cannot be done, so that the reader knows the true cause. It is neither done nor a hard try that fades. No talk of levels, classes or rules."
          yield! lookLines before now mechanics pages ]
        |> function
            | [] -> ""
            | lines ->
                let lines = String.concat "\n" lines
                $"\n\nWHAT CAME OF IT (true, whatever the player's words say):\n{lines}"

    let found =
        match WayClue.told mechanics.Events with
        | Some words ->
            $"\n\nTHE PARTY FINDS THIS ON THIS PAGE. Tell it as it stands, with the place's name. If it is what a person says, that is their answer: Says holds it, and the Beat does not quote it: {words}"
        | None -> ""

    // The road to the next act's land (#365): the event that ended the last act gives the reason.
    let reason =
        before.Arc
        |> Option.filter (fun _ -> found <> "" && World.isAbroad before)
        |> Option.bind (fun arc ->
            StoryArc.current arc |> Option.bind (fun act -> StoryArc.turnOf (act.Number - 1) arc))
        |> Option.map (fun turn ->
            $"\nWhy it matters to them, which the page says beside it in a few words, with the name of the land: {turn.What}")
        |> Option.defaultValue ""

    outcome + found + reason
