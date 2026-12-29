/// The ways of a campaign file that are shut until something has happened (#567, docs/design/shut-until.md): when they open,
/// and what is told where they are. `World.shutBetween` says whom they keep apart.
module RPGGen.Core.ShutWays

/// Whether what opens this way is so. Never shut for good: a thing destroyed or an event that can happen no more opens it too.
let private isMet (world: World) (way: ShutWay) =
    match way.Until with
    | Opener.Held id ->
        world.Items.TryFind id |> Option.forall _.Tags.Contains("destroyed")
        || Denials.holderOf world Set.empty (Id.item id)
           |> Option.exists (fun who -> List.contains who world.Party)
    | Opener.Happened key ->
        match world.Arc with
        | None -> true
        | Some arc ->
            match StoryArc.tryBeat key arc with
            | None -> true
            | Some beat -> not (StoryArc.waiting beat) || StoryArc.tryAct beat.Act arc |> Option.exists _.Ended.IsSome

/// The ways that open now: the heroes stand at one end, and what opens them is so. Not in a fight. Far off nothing changes,
/// so that the map never tells of something that happened elsewhere.
let opened (world: World) : Event list =
    if world.Combat.IsSome then
        []
    else
        world.Shut
        |> List.filter (fun way -> way.Has world.PartyLocation && isMet world way)
        |> List.map (fun way -> WayOpened(way.One, way.Other, way.Open))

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

/// What the page says when a refused op was to take the party past a way that is still shut. No name of a place: the players
/// may not know it. From afar, not that it is shut either: they have not seen it.
let notThrough (after: World) (rejected: Rejection list) : string list =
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
    |> List.map (fun way ->
        if way.Has after.PartyLocation then
            "They do not get through: the way is shut."
        else
            "They do not get there on this page.")
    |> List.distinct

/// Those of these sentences that the storyteller left out.
let leftOut (narration: string) (sentences: string list) : string list =
    let onPage = Objects.words narration

    sentences
    |> List.filter (fun sentence ->
        let words = Objects.words sentence
        float (Set.intersect words onPage).Count < 0.5 * float words.Count)
