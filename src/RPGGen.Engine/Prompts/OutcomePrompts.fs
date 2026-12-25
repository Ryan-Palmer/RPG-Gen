/// A look that failed, told to both writers (#382, #500, docs/design/exploring.md): it loses the find, not the view. The
/// page answers it with what anyone there would see, gives no clue, and undoes nothing already found (#499). Empty on a page with no failed look, whose requests are then as they were. Never on a round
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

    let place =
        world.Locations.TryFind here
        |> Option.map (fun place -> $"{place.Name}: {place.Description.Trim().TrimEnd '.'}")
        |> Option.toList

    place @ people @ things @ ways |> List.distinct |> String.concat "; "

/// The party's failed looks: who looked, and as it was meant.
let private failedLooks (before: World) (mechanics: Mechanics.Outcome) =
    mechanics.Played
    |> List.choose (fun (action, rolls) ->
        match before.Characters.TryFind action.Actor, action.Kind with
        | Some actor, Check _ when Sheet.canAct actor && Denials.failedLook before.Party actor.Id rolls ->
            // Told of by name: some intents leave the actor out ("looks under the boat").
            let said = action.Intent.Trim().TrimEnd '.'
            Some(actor.Name, (if (Spellcasting.namedAt actor said).IsSome then said else $"{actor.Name}: {said}"))
        | _ -> None)

/// The note, at the end of the Resolver's request and of the storyteller's. `now`: the world its reader is shown (after
/// the dice, and for the storyteller after the page's ops too), which says what is in plain sight.
let note (before: World) (now: World) (mechanics: Mechanics.Outcome) (pages: Page list) =
    match failedLooks before mechanics with
    | [] -> ""
    | looks ->
        let clues =
            Notebook.cluesOnOffer before pages.Length |> List.map (fun (_, clue) -> Objects.words clue.Text)

        let sight = plainSight (PlayersView.seen pages "" now) clues

        // With something won on the page, a clue may still come of that, and the failure is not the winner's.
        let noClue =
            if Denials.foundNothing before mechanics.Rolls then
                "Give no new clue, and no hint that there is something to find."
            else
                let who = looks |> List.map fst |> List.distinct |> String.concat " and "

                $"This look itself gives no clue, and no hint that there is something to find. Only {who} failed: tell in full what the others won."

        [ yield! looks |> List.map (fun (_, look) -> $"THE LOOK FAILED: {look}.")
          $"In plain sight here: {sight}."
          "The failure is only that nothing hidden comes to light. The look itself goes well: no dark, fog, rain or clumsy hand spoils it, and nothing is unclear."
          "So give the plain answer to what the player wanted to know, as far as anyone standing there could see it, with one or two definite things about what was looked at: what it is, what it is made of, its shape or size, what it was used for. They must fit the state and the pages before. \"A store room once: iron hooks in the beam, a drain in the floor\" is an answer. \"The room keeps its secrets\" is not."
          $"What was found on earlier pages is still there, as it was: nothing washes it away, blurs it or turns it into something common. {noClue}" ]
        |> String.concat "\n"
        |> sprintf "\n\nWHAT CAME OF IT (true, whatever the player's words say):\n%s"
