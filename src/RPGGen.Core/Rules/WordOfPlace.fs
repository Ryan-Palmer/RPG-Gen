/// Word of another place (#469, docs/design/way-on.md): on a won look or question, a friendly person on the spot brings
/// news of a place where an event of the act waits and that no page has named.
module RPGGen.Core.WordOfPlace

open System

/// Pages with a won look or question after a word, before the next one, where the party has not been to its place.
let successes = 3

type Word =
    { Beat: Beat
      Speaker: Character
      Place: Location }

let private finds =
    set
        [ Perception
          Investigation
          Insight
          Persuasion
          Intimidation
          Deception
          History
          Survival
          Nature
          Arcana
          Religion ]

/// A party member found something out: a won look or question.
let won (world: World) (rolls: RollResult list) : bool =
    rolls
    |> List.exists (fun roll ->
        match roll with
        | Checked(actor, SkillCheck skill, _, _, true) -> List.contains actor world.Party && finds.Contains skill
        | _ -> false)

let private young (person: Character) =
    $"{person.Name} {person.Concept}".ToLowerInvariant().Split([| ' '; ','; '-' |])
    |> Array.exists (fun word -> List.contains word [ "baby"; "infant"; "newborn"; "toddler" ])

/// Who on the spot can have heard something: a friendly person who can talk and act, not held, hidden or asleep, not too
/// young to speak, and not somebody who has only just come from elsewhere. `earlier`: the world one page before `before`.
let speakers (before: World) (earlier: World option) : Character list =
    let settled (person: Character) =
        earlier
        |> Option.bind _.Characters.TryFind(person.Id)
        |> Option.forall (fun then' -> then'.Location = before.PartyLocation)

    Asked.company before
    |> List.filter (fun person ->
        person.Attitude = Friendly
        && not (Dangers.isHelpless person)
        && not (young person)
        && settled person)

/// A place's name as it stands inside a sentence, and as pages are searched for it: without a leading "The".
let private bare (name: string) =
    if name.StartsWith("The ", StringComparison.OrdinalIgnoreCase) then name.Substring 4 else name

let names (place: Location) (text: string) = text.Contains(bare place.Name, StringComparison.OrdinalIgnoreCase)

let private given (pages: Page list) =
    pages
    |> List.collect (fun page ->
        page.Events
        |> List.choose (fun event ->
            match event with
            | WordGiven(key, number, place, _) -> Some(key, number, place)
            | _ -> None))

/// The last word still stands: its beat waits, the party has not been to its place since, and it has not since won as
/// many looks or questions as `successes`.
let private standing (pages: Page list) (before: World) (arc: Arc) =
    match List.tryLast (given pages) with
    | Some(key, number, place) ->
        let after = pages |> List.filter (fun page -> page.Number > number)

        let been =
            after
            |> List.exists (fun page ->
                page.Events
                |> List.exists (fun event ->
                    match event with
                    | PartyMoved(toward, _) -> toward = place
                    | _ -> false))

        StoryArc.tryBeat key arc |> Option.exists StoryArc.waiting
        && not been
        && (after |> List.filter (fun page -> won before page.Rolls) |> List.length) < successes
    | None -> false

/// The act's beats that wait at a place the party is not at and no page of the act has named, the story's aim first.
let private unheard (pages: Page list) (before: World) (arc: Arc) : (Beat * Location) list =
    match StoryArc.current arc with
    | None -> []
    | Some act ->
        let pagesOfAct =
            pages |> List.filter (fun page -> act.Began |> Option.forall (fun began -> page.Number >= began))

        let told = given pages |> List.map (fun (key, _, _) -> key)
        let aim = StoryArc.aim before |> Option.map _.Key

        StoryArc.beatsOf act.Number arc
        |> List.filter (fun beat ->
            StoryArc.waiting beat
            && not (List.contains beat.Key told)
            && (not beat.Turn || StoryArc.turnInReach before act.Number arc))
        |> List.sortBy (fun beat -> Some beat.Key <> aim)
        |> List.choose (fun beat ->
            StoryArc.placeOf arc beat
            |> Option.filter ((<>) before.PartyLocation)
            |> Option.bind before.Locations.TryFind
            |> Option.filter (fun place -> not (pagesOfAct |> List.exists (fun page -> names place page.Narration)))
            |> Option.map (fun place -> beat, place))

/// Nothing bigger is going on where the party stands: no fight or foe, no danger in play, no complication to come, and
/// no clue on offer for this page (two new things for one page are told badly).
let quiet (pages: Page list) (before: World) : bool =
    before.Combat.IsNone
    && (Encounter.foesAt before before.PartyLocation).IsEmpty
    && (Dangers.live pages before).IsNone
    && not (before.Notebook.Pending |> List.exists _.IsComplication)
    && (Notebook.cluesOnOffer before pages.Length).IsEmpty

/// The word for the next page, if one comes. `pages`: those before it; `before`: the world after them; `rolls`: this
/// page's. The caller leaves out pages that already bring something (an event, an asked truth, an ask to join).
let next (pages: Page list) (before: World) (earlier: World option) (rolls: RollResult list) : Word option =
    match before.Arc with
    | Some arc when
        arc.Closed.IsNone
        && before.Serving.IsNone
        && not (StoryArc.closing before)
        && won before rolls
        && quiet pages before
        && not (standing pages before arc)
        ->
        match speakers before earlier, unheard pages before arc with
        | speaker :: _, (beat, place) :: _ ->
            Some
                { Beat = beat
                  Speaker = speaker
                  Place = place }
        | _ -> None
    | _ -> None

let private capital (text: string) =
    if text = "" then text else string (Char.ToUpperInvariant text[0]) + text.Substring 1

/// The place inside a sentence: "the Stair Down", "Pine Woods".
let spoken (place: Location) =
    if place.Name.StartsWith("The ", StringComparison.Ordinal) then
        "the " + place.Name.Substring 4
    else
        place.Name

/// Code's own sentence, for a page that did not name the place.
let sentence (word: Word) : string =
    $"\"There is something at {spoken word.Place},\" says {capital word.Speaker.Name}. \"{word.Beat.Lead}\""
