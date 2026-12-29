/// The ways of a campaign file that are shut until something has happened (#567, docs/design/shut-until.md): when they open,
/// and what is told where they are. `World.shutBetween` says whom they keep apart.
module RPGGen.Core.ShutWays

/// What is seen when a way opens because what it waited for can never be: nothing that says it happened.
let openAnyway = "The way is open now."

/// What is seen at this way once it is open, if it opens. Never shut for good: a thing destroyed or an event that can happen no
/// more opens it too, and then the file's own words, written for the other case, are not told.
let private openAs (world: World) (way: ShutWay) : string option =
    match way.Until with
    | Opener.Held id ->
        if world.Items.TryFind id |> Option.forall _.Tags.Contains("destroyed") then
            Some openAnyway
        else
            Denials.holderOf world Set.empty (Id.item id)
            |> Option.filter (fun who -> List.contains who world.Party)
            |> Option.map (fun _ -> way.Open)
    | Opener.Happened key ->
        match world.Arc |> Option.bind (fun arc -> StoryArc.tryBeat key arc |> Option.map (fun beat -> arc, beat)) with
        | None -> Some openAnyway
        | Some(_, beat) when beat.Reached.IsSome -> Some way.Open
        | Some(arc, beat) when beat.Lost.IsSome || StoryArc.tryAct beat.Act arc |> Option.exists _.Ended.IsSome ->
            Some openAnyway
        | Some _ -> None

/// The ways that open now: the heroes stand at one end, and what opens them is so. Not in a fight. Far off nothing changes,
/// so that the map never tells of something that happened elsewhere.
let opened (world: World) : Event list =
    if world.Combat.IsSome then
        []
    else
        world.Shut
        |> List.filter _.Has(world.PartyLocation)
        |> List.choose (fun way -> openAs world way |> Option.map (fun seen -> WayOpened(way.One, way.Other, seen)))

/// The shut ways where the party stands, but for one that opens on this page.
let keepingOut (world: World) : ShutWay list =
    let opening = opened world

    world.Shut
    |> List.filter (fun way ->
        way.Has world.PartyLocation
        && not (
            opening
            |> List.exists (function
                | WayOpened(one, other, _) -> one = way.One && other = way.Other
                | _ -> false)
        ))

/// What is to be told on this page of the shut ways where it ends: what is seen as the party comes there, and what is seen
/// once one opens. Also what the page before left out: a round or a ride tells nothing of it, and a way may open behind a
/// page. `events`: the page's own; `after`: the world at its end.
let told (pages: Page list) (events: Event list) (after: World) : string list =
    let here = after.PartyLocation

    let opened events =
        events
        |> List.choose (function
            | WayOpened(one, other, seen) when one = here || other = here -> Some seen
            | _ -> None)

    let came (events: Event list) =
        events
        |> List.exists (function
            | PartyMoved(toward, _) -> toward = here
            | _ -> false)

    let shut = after.Shut |> List.filter _.Has(here) |> List.map _.Seen

    let before =
        match List.tryLast pages with
        | Some last ->
            (if came last.Events then shut else []) @ opened (Evolve.pageEvents last)
            |> List.filter (last.Summary.Contains >> not)
        | None -> []

    (if came events then shut else []) @ opened events @ before |> List.distinct

/// The shut ways that refused ops were to take the party past.
let private refused (after: World) (rejected: Rejection list) : ShutWay list =
    rejected
    |> List.choose (fun rejection ->
        match rejection.Op with
        | MoveParty toward -> Some toward
        | CreateLocation place when place.PartyEntersNow ->
            after.Locations.Values
            |> Seq.tryFind (fun known -> Slug.samePlace place.Name known.Name)
            |> Option.map _.Id
        | _ -> None)
    |> List.choose (World.shutBetween after after.PartyLocation)

/// What the page says when a refused op was to take the party past a way that is still shut. No name of a place: the players
/// may not know it. From afar, not that it is shut either: they have not seen it.
let notThrough (after: World) (rejected: Rejection list) : string list =
    refused after rejected
    |> List.map (fun way ->
        if way.Has after.PartyLocation then
            "They do not get through: the way is shut."
        else
            "They do not get there on this page.")
    |> List.distinct

/// The last answer still takes the party past the shut way in front of them, so its story is of the other side: a sentence
/// after it does not bring them back (one page of the second live check). Code tells the page in its place.
let turnedBack (after: World) (rejected: Rejection list) (answer: Resolution) : Resolution =
    match refused after rejected |> List.tryFind _.Has(after.PartyLocation) with
    | None -> answer
    | Some way ->
        let place = World.placeName after after.PartyLocation

        let told =
            $"The party tries to get on from {place}, and cannot. {way.Seen} All of them are still at {place} when the page ends."

        { answer with
            Beat = told
            Summary = told
            Illustration.Shot = $"The party at {place}. {way.Seen}" }

/// Those of these sentences that the storyteller left out.
let leftOut (narration: string) (sentences: string list) : string list =
    let onPage = Objects.words narration

    sentences
    |> List.filter (fun sentence ->
        let words = Objects.words sentence
        float (Set.intersect words onPage).Count < 0.5 * float words.Count)
