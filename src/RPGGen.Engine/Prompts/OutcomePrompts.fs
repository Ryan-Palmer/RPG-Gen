/// What came of the party's acts, told to both writers in plain words (#382, #392, docs/design/refused-acts.md): an act
/// refused and why, a thing the line claims that its hero does not have, a look that finds nothing, and what stopped any
/// other failed try. Code writes it from the dice, the sheets and what the players can see. Empty on a page with none of
/// these, whose requests are then as they were. Never on a round page, which has its own note.
module RPGGen.Engine.OutcomePrompts

open System
open RPGGen.Core

/// The claim copier (#392): every thing the line puts in a hero's hands. Like the object copier it sees the words and who
/// acts, never the state.
let claimCopier =
    """You copy words. For each actor listed, copy, word for word from the player's text, the name of every object that
the text says or takes for granted the actor has with them: a thing in their hands, a thing they use, a thing called
theirs. One entry for each object, the name of the object alone. Copy the player's words even if nobody carries such a
thing. Leave out an object that they only look for, look at, ask for or find. Write no entries when there is no such object."""

let claimRule =
    "You help run a D&D storybook game. The player writes what the heroes do. You say whether the player's line gives a hero a thing that the hero does not have. A thing is theirs when their list has it, under any name, or when the story so far shows them get it or carry it."

let claimOrders = [ Claims.answers; List.rev Claims.answers ]

/// `carried`: what the hero's sheet lists. `told`: the story's own sentences that name the thing.
let claimQuestion (name: string) (carried: string list) (told: string list) (input: string) (thing: string) order =
    let options =
        Map
            [ "FALSE", $"the line takes it that {name} has the {thing}, but no list or story gives it to {name}"
              "HAS", $"{name} has it, by the list or by the story"
              "OTHER",
              $"the line does not say that {name} has it: {name} looks for it, takes it, asks for it or meets it there; or it is somebody else's, or is not a thing that one carries" ]

    let list (things: string list) = if things.IsEmpty then "nothing" else String.concat ", " things

    let story =
        if told.IsEmpty then
            [ $"The story so far never names a {thing}." ]
        else
            "The story so far says:" :: (told |> List.map (fun sentence -> $"- {sentence}"))

    String.concat
        "\n"
        [ yield $"The player's line: {input}"
          yield $"{name} carries: {list carried}."
          yield! story
          yield $"Thing: {thing}"
          yield $"Which is true of {name} and the {thing}?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]

/// What the hero does have, for an act refused: gear and spells by name.
let private instead (world: World) (actor: Character) =
    let gear =
        World.itemsHeldBy actor.Id world
        |> List.filter (fun item -> not (item.Tags.Contains "destroyed"))
        |> List.map _.Name
        |> List.distinct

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
/// made that no page has named.
let private plainSight (seen: PlayersView.Seen) =
    let world = seen.World
    let here = world.PartyLocation

    let people =
        PlayersView.present world
        |> List.filter (fun character ->
            not (List.contains character.Id world.Party) && PlayersView.showsCharacter seen character.Id)
        |> List.map (fun character -> if character.Life = Dead then $"{character.Name} (dead)" else character.Name)

    let things =
        World.itemsAt here world
        |> List.filter (fun item -> not (item.Tags.Contains "destroyed") && PlayersView.showsItem seen item.Id)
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
                    | Check(reason, _, _, _, _) when not (isLook check) ->
                        Some(FailedTry(intent, reason.Trim().TrimEnd '.'))
                    | Check _ -> Some(FailedLook intent)
                    | _ -> None
                | _ -> None)
        | _ -> None)

/// A look failed on this page and the party won nothing: the clues on offer stay out of the DM's notes, so none is given.
/// They stay on offer for the next page.
let foundNothing (before: World) (mechanics: Mechanics.Outcome) =
    not (Denials.partyWon before mechanics.Rolls)
    && outcomes before mechanics |> List.exists _.IsFailedLook

/// The note, the same words at the end of the Resolver's request and of the storyteller's. `claims`: the false ones.
let note (before: World) (mechanics: Mechanics.Outcome) (pages: Page list) (claims: Claims.Claim list) =
    let outcomes = outcomes before mechanics
    let seen = lazy (PlayersView.seen pages "" mechanics.World)

    let refused =
        outcomes
        |> List.collect (function
            | Refused(actor, intent, reason) ->
                match Refusals.why actor reason with
                | Refusals.NobodyNear ->
                    [ $"NOBODY NEAR: {intent}. Nobody it is meant for is close enough, so nobody is struck. {actor.Name} may stand ready." ]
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
          for claim in claims do
              yield $"NOT SO: {Claims.fact seen.Value claim}."
          if not claims.IsEmpty then
              yield
                  "The player's line is wrong about this. The page never puts it in their hands: they go on with what they do have, or it must change hands first. Show it lightly, in a few words."
          yield! looks
          if not looks.IsEmpty then
              yield
                  $"In plain sight here: {plainSight seen.Value}.\nTell something of what is in plain sight. Give no clue, and no hint that there is something to find."
          yield! failed
          if not failed.IsEmpty then
              yield "Let the page show what stopped them." ]

    match lines with
    | [] -> ""
    | lines -> "\n\nWHAT CAME OF IT (true, whatever the player's words say):\n" + String.concat "\n" lines
