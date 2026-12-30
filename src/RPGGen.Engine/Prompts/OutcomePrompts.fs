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

/// Why `actor`'s act was refused, only where the sheet bears it out: a spell they do not know, or what only magic could do.
/// Any other refusal stays untold: most say that a thing or a person is not there, which the pages before often deny. So does
/// one of an act that names a spell they do know: the refusal is the doubtful part.
let private noMagic (actor: Character) (action: PlannedAction) (reason: string) =
    let known = actor.Spells |> Option.defaultValue Set.empty

    // What they lack stands before any list of what they do know ("Pip does not know a light spell; he knows ...").
    let lacks = reason.Split([| ';'; '(' |])[0]
    let named = if lacks.Contains " does not know " then Spellcasting.namedSpells lacks else Set.empty
    let unknown = Set.difference named known |> Seq.tryPick Spells.tryFind

    let isWanting =
        reason = Mundane.refusal actor.Name
        || lacks.Contains " does not know " && named.IsEmpty && Regex.IsMatch(lacks, @"\b(spell|cantrip)\b")

    let knows =
        match known |> Seq.choose Spells.tryFind |> Seq.map _.Name |> List.ofSeq with
        | [] -> ""
        | spells -> $""" {actor.Name} knows only these spells: {String.concat ", " spells}."""

    match unknown with
    | _ when not (Set.intersect known (Spellcasting.namedSpells action.Intent)).IsEmpty -> None
    | Some spell -> Some $"{actor.Name} does not know the spell {spell.Name}.{knows}"
    | None when isWanting -> Some $"it would take magic, and {actor.Name} has none that does this.{knows}"
    | None -> None

/// The party's acts refused for want of magic (#590).
let private notDone (before: World) (mechanics: Mechanics.Outcome) =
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

/// The note, at the end of the Resolver's request and of the storyteller's: what came of the acts, and the way that code
/// found on this page (#469). `now`: the world its reader is shown (after the dice, and for the storyteller after the page's
/// ops too), which says what is in plain sight.
let note (before: World) (now: World) (mechanics: Mechanics.Outcome) (pages: Page list) =
    let refused = notDone before mechanics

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
