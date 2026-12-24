/// What came of the party's acts, told to both writers in plain words (#382, #392, docs/design/refused-acts.md): an act
/// refused and why, a look that finds nothing, and what stopped any other failed try. Code writes it from the dice, the
/// sheets and what the players can see. Empty on a page with none of these, whose requests are then as they were. Never on
/// a round page or an aftermath, which have their own notes.
module RPGGen.Engine.OutcomePrompts

open System
open RPGGen.Core

/// What the hero does have, for an act refused: gear and spells by name.
let private instead (world: World) (actor: Character) =
    // Also what lies inside something they hold.
    let gear =
        world.Items.Values
        |> Seq.filter (fun item -> not (item.Tags.Contains "destroyed") && World.keeperOf world item = Some actor.Id)
        |> Seq.map _.Name
        |> Seq.distinct
        |> List.ofSeq

    let spells =
        actor.Spells
        |> Option.defaultValue Set.empty
        |> Set.toList
        |> List.choose Spells.tryFind
        |> List.map _.Name

    [ if not gear.IsEmpty then
          $"""{actor.Name} carries: {String.concat ", " gear}."""
      if not spells.IsEmpty then
          $"""{actor.Name} knows the spells: {String.concat ", " spells}.""" ]
    |> String.concat " "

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
        |> List.map _.Label

    let place = world.Locations.TryFind here |> Option.map _.Name |> Option.toList
    place @ people @ things @ ways |> List.distinct |> String.concat "; "

/// How one act of the party's came out, when it came to nothing.
type private Outcome =
    | Refused of Character * intent: string * reason: string
    | FailedLook of intent: string
    | FailedTry of intent: string * hard: string

let private isLook =
    function
    | SkillCheck Perception
    | SkillCheck Investigation -> true
    | _ -> false

/// What made a try hard, in the Interpreter's words. Code's own reasons (a slash command, a blow at a thing) say nothing.
let private hardness (reason: string) =
    if reason = AttackChoice.ThingReason || reason.StartsWith "the player asked for " then
        ""
    else
        reason.Trim().TrimEnd '.'

let private outcomes (before: World) (mechanics: Mechanics.Outcome) =
    mechanics.Played
    |> List.choose (fun (action, rolls) ->
        match before.Characters.TryFind action.Actor with
        | Some actor when Sheet.canAct actor ->
            let inParty = List.contains actor.Id before.Party

            // Told of by name: some intents leave the actor out ("tucks his map away").
            let intent =
                let said = action.Intent.Trim().TrimEnd '.'
                if (Spellcasting.namedAt actor said).IsSome then said else $"{actor.Name}: {said}"

            rolls
            |> List.tryPick (function
                | RollResult.Refused(who, reason) when who = actor.Id -> Some(Refused(actor, intent, reason))
                | Checked(who, check, _, _, false) when who = actor.Id && inParty ->
                    match action.Kind with
                    | Check(reason, _, _, _, _) when not (isLook check) -> Some(FailedTry(intent, hardness reason))
                    | Check _ -> Some(FailedLook intent)
                    | _ -> None
                | _ -> None)
        | _ -> None)

/// The note, at the end of the Resolver's request and of the storyteller's. `now`: the world its reader is shown (after
/// the dice, and for the storyteller after the page's ops too), which says what is in plain sight. `answer`:
/// what the person asked said, which stands in place of a refusal of their act.
let note (before: World) (now: World) (mechanics: Mechanics.Outcome) (pages: Page list) (answer: Asked.Answer option) =
    let hasAnswered (actor: Character) =
        answer |> Option.exists (fun answer -> answer.Ask.Named && answer.Ask.Person = actor.Id)

    let outcomes =
        outcomes before mechanics
        |> List.filter (function
            | Refused(actor, _, _) -> not (hasAnswered actor)
            | _ -> true)

    let seen = lazy (PlayersView.seen pages "" now)

    // The rules may name someone the players have not met ("Captain Orrin Vesk is not here", of the player's "Orrin").
    let why actor reason =
        match Refusals.why actor reason with
        | Refusals.AboutSomeone why
        | Refusals.Because why when PlayersView.namesHidden seen.Value why ->
            Refusals.AboutSomeone "nobody and nothing of that name is here"
        | why -> why

    let refused =
        outcomes
        |> List.collect (function
            | Refused(actor, intent, reason) ->
                match why actor reason with
                | Refusals.NobodyNear ->
                    [ $"NOBODY NEAR: {intent}. Nobody it is meant for is near, so nothing comes of it yet and no blow is struck. It is no failure: {actor.Name} may go on, or stand ready." ]
                | Refusals.Because why when List.contains actor.Id before.Party ->
                    [ $"NOT DONE: {intent}. Why: {why}. {instead before actor}".TrimEnd() ]
                | Refusals.AboutSomeone why
                | Refusals.Because why -> [ $"NOT DONE: {intent}. Why: {why}." ]
            | _ -> [])

    let notDone = refused |> List.exists _.StartsWith("NOT DONE")

    let looks =
        outcomes
        |> List.collect (function
            | FailedLook intent -> [ $"FOUND NOTHING: {intent}." ]
            | _ -> [])

    let clues =
        Notebook.cluesOnOffer before pages.Length |> List.map (fun (_, clue) -> Objects.words clue.Text)

    // With something won on the page, a clue may still come of that.
    let noClue =
        if Denials.foundNothing before mechanics.Rolls then
            "Give no new clue, and no hint that there is something to find."
        else
            "This look itself gives no clue, and no hint that there is something to find."

    let failed =
        outcomes
        |> List.collect (function
            | FailedTry(intent, hard) when hard <> "" -> [ $"FAILED: {intent}. What made it hard: {hard}." ]
            | FailedTry(intent, _) -> [ $"FAILED: {intent}." ]
            | _ -> [])

    let lines =
        [ yield! refused
          if notDone then
              yield
                  "Let the page say once, in the story's own words, why it cannot be done, so that the reader knows the true cause. It is neither done nor a hard try that fades. No talk of levels, classes or rules."
          yield! looks
          if not looks.IsEmpty then
              yield
                  $"In plain sight here: {plainSight seen.Value clues}.\nTell something of what is in plain sight. {noClue}"
          yield! failed
          if not failed.IsEmpty then
              yield "Let the page show what stopped them." ]

    match lines with
    | [] -> ""
    | lines -> "\n\nWHAT CAME OF IT (true, whatever the player's words say):\n" + String.concat "\n" lines
