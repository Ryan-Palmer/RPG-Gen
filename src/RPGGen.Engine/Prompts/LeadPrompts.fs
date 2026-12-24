/// How the party learns where an act leads (#486, docs/design/clues-heal.md): the arc writer's requests for who can tell of
/// it, and the lines that ask a page to tell it. No example phrasings (docs/holly-lessons.md).
module RPGGen.Engine.LeadPrompts

open RPGGen.Core

/// What both requests show: the world (before a sequel's opening `about`, the arc writer's own words for it, #223), the story's shape, and the act with its place.
let private known (about: string option) (world: World) (pages: Page list) (destination: Leads.Destination) =
    [ yield ArcPrompts.known about world pages
      match world.Arc with
      | Some arc ->
          yield ""
          yield "THE STORY'S SHAPE:"
          yield ArcPrompts.arcText arc
          yield ""

          yield
              $"""Act {destination.Act} asks: {StoryArc.tryAct destination.Act arc |> Option.map _.Question |> Option.defaultValue ""} It leads to {destination.Entry.Name}, {destination.Entry.Role}. The party does not know of that place yet."""

          yield ""
      | None -> () ]

/// What somebody who tells of the act's place says, for both requests.
let private saysLine (place: string) =
    $"- Says: one or two sentences, what they tell or show the party: that {place}, by this name, is where to go, and why. Do not tell what waits there, what is about to happen there, or who is behind it. No order and no time limit."

/// Somebody new near by, who can tell the party of the act's place.
let leadUser (about: string option) (world: World) (pages: Page list) (destination: Leads.Destination) =
    let place = destination.Entry.Name

    let where =
        if Leads.indoors world then
            "in another part of the same building or vessel"
        else
            "in the same town or by the same road"

    String.concat
        "\n"
        [ yield! known about world pages destination
          yield
              $"WRITE NOW: why the party would want to look into this, and one new person, a short walk from {World.placeName world world.PartyLocation}, who can tell them where it leads."
          yield
              $"- Reason: what the party would want to find out or put right, a few words that follow \"We think we must\", beginning with a verb. Clear to a reader who knows nothing yet. It does not name {place}."
          yield
              $"- Place: the name of a new place a short walk away, where that person is to be found: {where}. Not {place}, and no name that is in use already."
          yield "- Who: the person's own name, new in this story."
          yield "- Role: who they are, in a few words, and how they come to know."
          yield "- Pronouns: the person's."
          yield saysLine place ]

/// One more who can tell of it, out of these.
let pointerUser
    (world: World)
    (pages: Page list)
    (destination: Leads.Destination)
    (carriers: (EntityRef * string) list)
    =
    let lead = world.Leads.TryFind destination.Act

    String.concat
        "\n"
        [ yield! known None world pages destination
          yield
              "WRITE NOW: one more way for the party to learn where the act leads, told or shown by one of these people or places:"
          yield! carriers |> List.map (fun (entity, name) -> $"- {Leads.carrierId entity}: {name}")
          match lead |> Option.map _.Pointers with
          | Some(_ :: _ as pointers) ->
              yield "Known already, so write something else:"
              yield! pointers |> List.map (fun pointer -> $"- {pointer.Says}")
          | _ -> ()
          yield
              "- Holder: the id of the one who could most naturally know it, or where it could most naturally be found."
          yield saysLine destination.Entry.Name ]

/// Do the words send somebody to the act's place? A name in them is not enough: three of six drafts that named the right
/// place pointed elsewhere (docs/design/clues-heal.md section 5).
let sendsQuestion (says: string) (place: string) =
    ArcPrompts.yesNo
        $"What the party hears or finds: {says}"
        $"Would somebody who knows nothing else go to {place} next?"
        $"the words send them to {place}"
        "the words send them somewhere else, or nowhere clear"

/// The reason, and who to ask where, as a page is asked to tell them.
let private sending (reason: string) (who: string) (at: string) (near: bool) =
    let find =
        if who = at then $"that there is more to learn at {at}" else $"that {who}, at {at}, may know more"

    let far = if near then ", a short walk away" else ""

    $"why the party might want to {reason}, and {find}{far}. Use every name exactly. It is news or an invitation, never an order, and nothing presses them to hurry"

/// Added to the opening page's request, after the arc's brief.
let openingLine (due: Leads.Due option) =
    match due with
    | Some(Leads.Due.Send(reason, who, at, near)) ->
        $"\nBefore the page ends, the party hears or sees two things, in plain words: {sending reason who at near}."
    | _ -> ""

/// The Resolver's note on a turn page; "" when nothing is due.
let note (due: Leads.Due option) =
    match due with
    | None -> ""
    | Some(Leads.Due.Send(reason, who, at, near)) ->
        $"\n\nTHE WAY ON (your own plan; the party has missed it so far): if the action allows, somebody or something here lets them know, plainly in the beat, {sending reason who at near}."
    | Some(Leads.Due.Tell(who, isPerson, says, place, distance)) ->
        let learn =
            if isPerson then
                $"once the party is with {who} and gives them any chance, they learn this from {who}"
            else
                $"once the party is at {who} and looks around at all, they find this there"

        $"\n\nTHE WAY ON (your own plan, hidden from the players until this page tells it): {learn}, plainly in the beat: {says} Name {place} exactly, and say that it is {distance}. Say nothing of what waits there. It is the party's to follow or leave."
