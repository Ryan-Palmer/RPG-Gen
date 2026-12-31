/// An event told at its place by the page's own writers (#469, docs/design/event-given-once.md): the question over a
/// finished page, the one over the player's words, and the Resolver's note.
module RPGGen.Engine.ArrivalPrompts

open System
open FsToolkit.ErrorHandling
open RPGGen.Core

let rule =
    "You read one page of a D&D storybook and what its players wrote. You know only what they say."

let private asked (lines: string list) (yes: string) (no: string) (order: string list) =
    let options = Map [ "YES", yes; "NO", no ]
    let answers = order |> List.map (fun word -> $"{word}: {options[word]}")
    let words = String.Join(", ", order)
    String.concat "\n" (lines @ answers @ [ $"Answer with one word: {words}." ])

/// Are the heroes at `place` as the page ends? Asked so that doubt is a no: a wrong no costs one page.
let thereQuestion (place: string) (input: string) (told: string) =
    asked
        [ $"The players wrote: {input}"
          $"The page:\n{told}"
          ""
          $"When this page ends, are the heroes at {place}?" ]
        "they are in it or right at it now"
        "they are on the way, have not set out, have left, or are somewhere else"

/// The rule for `shownQuestion`.
let shownRule =
    "You read one page of a D&D storybook and what its players wrote. You know only what they say. A planned event has happened on a page when the page shows it take place, begin, or be so, in the page's own words and details. A person or thing in it may go by another description. Only a sign that it may come is not it."

let withinRule =
    "You help keep the map of a D&D storybook. You say whether one place is a part of another."

/// Is the place that a page made a part of the one where an event waits (#560, docs/design/place-in-place.md section 16)? `beat`: of the
/// page that made it. The whole place's own text stays out: it tells of its neighbours, and with it they got a yes too (20 of 52, not 2).
let withinQuestion (whole: string) (place: Location) (beat: string) =
    asked
        [ $"{place.Name}: {place.Description}"
          $"How the heroes came there: {beat}"
          ""
          $"The heroes were at {whole}. Now they stand at {place.Name}. Are they still at {whole}?" ]
        $"they are still at {whole}: in a room, a corner, a stretch or a landing of it, at its edge, or beside a thing that stands there"
        $"they have gone on to another place, though it is close by or the text of {whole} tells of it: a building or a cave beside it, an alley, a wood, a path that leads away, a boat, the water"

/// Does the page show the event already? Judged on pages it was not chosen on: 55 of 55 that told their event, 1 of 23
/// that did not (docs/design/event-one-thing.md).
let shownQuestion (what: string) (input: string) (told: string) =
    asked
        [ $"The players wrote: {input}"
          $"The page:\n{told}"
          ""
          $"The planned event: {what}"
          "Does this page show the planned event happen, or its start?"
          "" ]
        "the page shows it, or its start"
        "the page does not show it: it is missing, or there is only a hint"

/// Do the player's words leave the event no room? Asked of the words alone, before the page is written.
let awayQuestion (place: string) (input: string) =
    asked
        [ $"The heroes are at {place}. The players now write: {input}"
          ""
          $"Do these words take the heroes away from {place}, or set them to fight, to flee or to sleep?" ]
        "they leave, set out for somewhere else, fight, flee or sleep"
        "the heroes stay where they are and do something there"

/// The Resolver's note on a page that tells the event.
let resolverNote (place: string) (what: string) =
    String.concat
        "\n"
        [ "\n\nWHAT HAPPENS HERE NOW (your own plan, hidden from the players until this page tells it):"
          what
          $"In the beat, first what the party did; then this, plainly, in front of them at {place}. Do not bring in anew a person or thing that is here already, and move nobody who is held or elsewhere. Stop there. The party answers on the next page: do not say what they think, say, do or decide about it." ]

/// After either note, when somebody the event needs is one door away (#560): each with the place they come from.
let comesInNote (people: (string * string) list) =
    let near = people |> List.map (fun (name, place) -> $"{name}, now at {place}") |> Names.joinAnd

    $"\nA few steps away: {near}. The Beat shows them come in for this, or the party come upon them, whichever fits it. MoveCharacter to \"here\" comes before any other op of theirs. They are in the story already, so make nobody new for them."

/// The Resolver's note on a page on which a press brings the party to the event (#288), after the note that says they go.
/// `others`: who is there already, outside the party.
let comingNote (place: string) (what: string) (others: string list) =
    let present =
        match others with
        | [] -> ""
        | names ->
            let listed = String.concat ", " names
            $" At {place} already: {listed}."

    String.concat
        "\n"
        [ "\n\nWHAT HAPPENS THERE AS THEY COME (your own plan, hidden from the players until this page tells it):"
          what
          $"In the beat, first their way to {place}; then this, plainly, in front of them as they come to it.{present} Do not bring in anew a person or thing that is there already, and move nobody who is held or elsewhere. Stop there. The party answers on the next page: do not say what they think, say, do or decide about it." ]

/// The land where the next act happens (#365), when this event ends the act and its words name it.
let private onward (world: World) (beat: Beat) =
    world.Arc
    |> Option.filter (fun _ -> beat.Turn)
    |> Option.bind (StoryArc.tryAct (beat.Act + 1))
    |> Option.bind _.Land
    |> Option.filter (fun land -> StoryArc.repeats (StoryArc.bareName land) beat.What)

/// After the Resolver's note of an event that ends an act: its name for the next land was the first thing that a beat left out.
let landNote (world: World) (beat: Beat) =
    onward world beat
    |> Option.map (fun land -> $"\nThe Beat has the name {land}, with what the event says of it.")
    |> Option.defaultValue ""

/// The same for the Narrator, who left it out of a beat that had it.
let landTold (before: World) (told: string) (events: Event list) =
    events
    |> List.tryPick (function
        | BeatGiven(key, _) -> before.Arc |> Option.bind (StoryArc.tryBeat key) |> Option.bind (onward before)
        | _ -> None)
    |> Option.filter (fun land -> StoryArc.repeats (StoryArc.bareName land) told)
    |> Option.map (fun land -> $"\n\nThe page has the name {land}, with what the beat says of it.")
    |> Option.defaultValue ""

/// The Resolver's note on the first page played in another act's land (#365): what brought the party here. No recap: Ryan, 27
/// December, "No summary".
let newLandNote (before: World) (pages: Page list) =
    let isOrdinary (page: Page) = page.Number > 0 && page.Round.IsNone && not (page.Events |> List.exists _.IsRoadTaken)

    option {
        let! arc = before.Arc
        let! act = StoryArc.current arc |> Option.filter (fun act -> act.Number > 1)
        let! land = act.Land

        let! region =
            World.regionOf before.PartyLocation before |> Option.filter (fun region -> region.Name = land)

        let! turn = StoryArc.turnOf (act.Number - 1) arc |> Option.filter _.Reached.IsSome
        // Where the party stood as each page before began.
        let stood = List.zip (Evolve.empty :: Pacing.worldsOf pages |> List.truncate pages.Length) pages

        let isFirst =
            stood
            |> List.forall (fun (world, page) -> not (isOrdinary page && region.Places.Contains world.PartyLocation))

        do! if isFirst then Some() else None

        // Read off a page that told it in its own way (`BeatReached` with no `BeatGiven`): only what that page said, for the plan's
        // words may hold more.
        let happened =
            if before.Tellings |> List.exists (fst >> (=) turn.Key) then
                None
            else
                pages |> List.tryFind (fun page -> Some page.Number = turn.Reached) |> Option.map _.Summary
            |> Option.filter (System.String.IsNullOrWhiteSpace >> not)
            |> Option.defaultValue turn.What

        let done' =
            Deeds.told before (act.Number - 1)
            |> Option.map (fun line -> $" What the party did about it: {line}")
            |> Option.defaultValue ""

        return
            $"\n\nTHE PARTY'S FIRST PAGE IN {land}. This is what brought them here, and it is behind them: {happened}{done'}\nBeside what the party does, one sentence of the Beat has it come back: somebody here has heard of it, or something here puts one of them in mind of it. One sentence, and no summary of what went before."
    }
    |> Option.defaultValue ""

/// The Narrator's note when a person's words and an event share a page: the words come first, then the event.
let orderNote (line: Replies.Line option) (events: Event list) =
    match line with
    | Some line when events |> List.exists _.IsBeatGiven ->
        $"\n\nWhat {line.Speaker.Name} says comes before the new thing that happens: first the answer, then the event, at the end."
    | _ -> ""
