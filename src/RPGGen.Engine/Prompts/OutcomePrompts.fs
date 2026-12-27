/// A look that finds nothing, told to both writers (#382, docs/design/refused-acts.md): the page tells what is in plain
/// sight and gives no clue. Empty on a page with no failed look, whose requests are then as they were. Never on a round
/// page or an aftermath, which have their own notes.
module RPGGen.Engine.OutcomePrompts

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

/// The party's failed looks: the hero, and the act as it was meant.
let private failedLooks (before: World) (mechanics: Mechanics.Outcome) =
    mechanics.Played
    |> List.choose (fun (action, rolls) ->
        match before.Characters.TryFind action.Actor, action.Kind with
        | Some actor, Check _ when Sheet.canAct actor && Denials.failedLook before.Party actor.Id rolls ->
            // Told of by name: some intents leave the actor out ("looks under the boat").
            let said = action.Intent.Trim().TrimEnd '.'
            Some(actor, (if (Spellcasting.namedAt actor said).IsSome then said else $"{actor.Name}: {said}"))
        | _ -> None)

/// The things here or carried that a look's own words name and that a page has told of (#499): the writers may not spoil
/// them to explain why the look failed ("the ink has run").
let private knownThings (seen: PlayersView.Seen) (pages: Page list) (look: string) =
    let world = seen.World
    let looked = Objects.words look
    let told = lazy (pages |> List.map (fun page -> Objects.words page.Narration) |> Set.unionMany)

    World.itemsAt world.PartyLocation world
    @ (world.Party |> List.collect (fun member' -> World.itemsHeldBy member' world))
    |> List.filter (fun item ->
        let head = Objects.headWords item.Name

        not (item.Tags.Contains "destroyed")
        && PlayersView.showsItem seen item.Id
        && not (Set.intersect head looked).IsEmpty
        && not (Set.intersect head told.Value).IsEmpty)
    |> List.map _.Name
    |> List.distinct

/// True whatever the look was at: it only says that the thing did not change.
let private asItWas (hero: Character) (thing: string) =
    let thing = if thing.StartsWith "The " || thing.Contains "'s " then thing else $"The {thing}"

    $"{thing} itself is as it was, and what the party has seen or read of it still stands. {hero.Name} only learns nothing more from it now. Never give damage, blur, loss or emptiness as the reason."

/// The note, at the end of the Resolver's request and of the storyteller's. `now`: the world its reader is shown (after
/// the dice, and for the storyteller after the page's ops too), which says what is in plain sight.
let private lookNote (before: World) (now: World) (mechanics: Mechanics.Outcome) (pages: Page list) =
    match failedLooks before mechanics with
    | [] -> ""
    | looks ->
        let clues =
            Notebook.cluesOnOffer before pages.Length |> List.map (fun (_, clue) -> Objects.words clue.Text)

        let seen = PlayersView.seen pages "" now
        let sight = plainSight seen clues

        // With something won on the page, a clue may still come of that.
        let noClue =
            if Denials.foundNothing before mechanics.Rolls then
                "Give no new clue, and no hint that there is something to find."
            else
                "This look itself gives no clue, and no hint that there is something to find."

        [ for hero, look in looks do
              $"FOUND NOTHING: {look}."
              yield! knownThings seen pages look |> List.map (asItWas hero)
          $"In plain sight here: {sight}."
          $"Tell something of what is in plain sight. {noClue}"
          // What a job's place shows (#334) is no find: the players have been told of it.
          for shown in JobVisit.inSight before pages do
              $"FOUND NOTHING means nothing more than this, which the party has seen already and still sees: {shown} Never write that it is gone, blank or empty of meaning; only that they cannot tell yet what it means." ]
        |> String.concat "\n"
        |> sprintf "\n\nWHAT CAME OF IT (true, whatever the player's words say):\n%s"

/// The note of `lookNote`, and the way that code found on this page (#469), which both writers tell.
let note (before: World) (now: World) (mechanics: Mechanics.Outcome) (pages: Page list) =
    let found =
        match WayClue.told mechanics.Events with
        | Some words ->
            $"\n\nTHE PARTY FINDS THIS ON THIS PAGE. Tell it as it stands, with the place's name. If it is what a person says, that is their answer: Says holds it, and the Beat does not quote it: {words}"
        | None -> ""

    lookNote before now mechanics pages + found
