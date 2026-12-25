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

/// What is in plain sight in `now`, without what a clue on offer names.
let private sightIn (before: World) (now: World) (pages: Page list) =
    Notebook.cluesOnOffer before pages.Length
    |> List.map (fun (_, clue) -> Objects.words clue.Text)
    |> plainSight (PlayersView.seen pages "" now)

/// The look writer's request after a failed look (#500): what anyone standing there would see, as the plain answer to what
/// the player wanted to know. It is told neither the roll, which makes a writer tell of fog and riddles, nor the DM's
/// notes; and what the party found (#499), which stays. None on a page with no failed look.
let plainAsk (before: World) (mechanics: Mechanics.Outcome) (pages: Page list) (said: string) =
    match failedLooks before mechanics with
    | [] -> None
    | looks ->
        let found =
            pages
            |> List.filter (fun page -> page.Summary <> "" && Denials.partyWon before page.Rolls)
            |> List.map _.Summary
            |> List.rev
            |> List.truncate 4
            |> List.rev

        [ $"THE WORLD: {before.Bible.Genre}. {before.Bible.Tone}"
          $"THE PLACE, AND WHAT IS IN PLAIN SIGHT THERE: {sightIn before mechanics.World pages}."
          match List.tryLast pages with
          | Some last -> $"THE PAGE BEFORE:\n{last.Narration.Trim()}"
          | None -> ()
          if not found.IsEmpty then
              let lines = found |> List.map (fun line -> $"- {line}") |> String.concat "\n"
              $"FOUND EARLIER (true, and all of it is still there as it was):\n{lines}"
          $"THE PLAYER WROTE: {said.Trim()}"
          let lines = looks |> List.map (fun (_, look) -> $"- {look}") |> String.concat "\n"
          $"THEY LOOK AT:\n{lines}"
          "WRITE NOW: Look: in one or two sentences, the plain answer to what the player wants to know, as far as anyone standing there could see it at a glance: what the thing looked at is, what it is made of, its shape, size or age, or what it was used for. Give one ordinary, definite detail that the page before does not tell. Name no person. Tell of no trace of anybody, nothing strange and nothing hidden, and do not say that anything is missing, unclear or a mystery." ]
        |> String.concat "\n\n"
        |> Some

/// The note, at the end of the Resolver's request and of the storyteller's. `now`: the world its reader is shown (after
/// the dice, and for the storyteller after the page's ops too), which says what is in plain sight. `plain`: what anyone
/// there sees, the answer to `plainAsk`.
let note (before: World) (now: World) (mechanics: Mechanics.Outcome) (pages: Page list) (plain: string option) =
    match failedLooks before mechanics with
    | [] -> ""
    | looks ->
        let who = looks |> List.map fst |> List.distinct |> String.concat " and "

        // With something won on the page, a clue may still come of that, and the failure is not the winner's.
        let noClue =
            if Denials.foundNothing before mechanics.Rolls then
                "Give no new clue, and no hint that there is something to find."
            else
                $"This look itself gives no clue, and no hint that there is something to find. Only {who} failed: tell in full what the others won."

        [ yield! looks |> List.map (fun (_, look) -> $"THE LOOK FAILED: {look}.")
          $"In plain sight here: {sightIn before now pages}."
          match plain with
          | Some seen -> $"What {who} sees all the same: {seen}\nTell this on the page, as plain fact."
          | None -> "Tell something of what is in plain sight."
          "The failure is only that nothing hidden comes to light: no dark, fog, rain or clumsy hand spoils the look, and nothing is unclear."
          $"What was found on earlier pages is still there, as it was: nothing washes it away, blurs it or turns it into something common. {noClue}" ]
        |> String.concat "\n"
        |> sprintf "\n\nWHAT CAME OF IT (true, whatever the player's words say):\n%s"
