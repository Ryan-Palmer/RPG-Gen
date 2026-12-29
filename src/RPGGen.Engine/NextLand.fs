/// A map for each act (#365, docs/design/map-acts-build.md section 3): a story that begins in one of our lands gets the land
/// beside it when its next act begins. Code picks and makes it; the players learn of it when somebody or something tells
/// the way (WayClue).
module RPGGen.Engine.NextLand

open RPGGen.Core
open RPGGen.Core.Tables.Neighbours

let private idOf (region: Region) =
    maps |> List.tryPick (fun (id, name) -> if name = region.Name then Some id else None)

let private nameOf (id: string) = maps |> List.find (fst >> (=) id) |> snd

/// The lands beside this one, each with the days on foot.
let private beside (id: string) =
    neighbours
    |> List.choose (fun row ->
        if row.One = id then Some(row.Other, row.Days)
        elif row.Other = id then Some(row.One, row.Days)
        else None)

/// Where the land's road comes in, and where the road out of it begins: its first place.
let private gateOf (world: World) (id: string) (region: Region) =
    region.Places
    |> Seq.tryFind (fun place ->
        World.tryLocation place world
        |> Option.exists (fun location -> location.Name = Lands.openings[id].StartName))

/// The first map of a new story (`setup`: page 0's own events), if it begins in one of our lands.
let first (spec: Setup.OpeningSpec) (setup: Event list) : Event list =
    Lands.openings
    |> Map.tryPick (fun id land ->
        if land.Bible.Title = spec.Bible.Title && land.StartName = spec.StartName then Some id else None)
    |> Option.map (fun id ->
        RegionOpened
            { Name = nameOf id
              Places = (Evolve.fold Evolve.empty setup).Locations |> Map.keys |> Set.ofSeq })
    |> Option.toList

/// A sequel's pages are its own: which lands the party saw in the earlier book they do not say, so it gets no new one.
let private isSequel (pages: Page list) = pages |> List.exists (_.Events >> List.exists _.IsSecretsCarried)

/// A land that is open and that the party has not been to.
let waiting (pages: Page list) (world: World) : Region option =
    let visited = pages |> Seq.collect _.Events |> Evolve.visited

    if isSequel pages then
        None
    else
        world.Regions
        |> List.tryFindBack (fun region -> (idOf region).IsSome && (Set.intersect region.Places visited).IsEmpty)

/// The land for act `number`, made as it begins: its first place, those beside it, and the length of the road there. The
/// road itself is laid when it is told of (`CastMade.wayTo`). Nothing while a land waits, nor in a world of its own.
let opened (pages: Page list) (world: World) (page: int) (number: int) : Event list =
    let here =
        World.regionOf world.PartyLocation world
        |> Option.bind (fun region ->
            idOf region |> Option.bind (fun id -> gateOf world id region |> Option.map (fun gate -> id, gate)))

    match here with
    | Some(id, home) when not (isSequel pages) && (waiting pages world).IsNone ->
        let isOpen other = world.Regions |> List.exists (fun region -> region.Name = nameOf other)
        let fresh from = beside from |> List.filter (fst >> isOpen >> not)
        let last = world.Arc |> Option.forall (fun arc -> number >= arc.Acts.Length)

        // An act to come needs a land beyond this one.
        match fresh id |> List.filter (fun (other, _) -> last || not (fresh other).IsEmpty) with
        | [] -> []
        | lands ->
            let next, days = lands[(Rng.seeded (uint64 (13 + page))).Next lands.Length - 1]
            let gate, made = Setup.places (World.idTaken world) Lands.openings[next]
            let placesOf (world: World) = world.Locations |> Map.keys |> Set.ofSeq

            made
            @ [ RegionOpened
                    { Name = nameOf next
                      Places = placesOf (Evolve.fold world made) - placesOf world }
                WayMeasured
                    { One = home
                      Other = gate
                      Miles = days * 24
                      Terrain = Terrain.Open } ]
    | _ -> []

/// What the writer of an act is told of the land that waits.
let shown (pages: Page list) (world: World) : ArcPrompts.Land option =
    waiting pages world
    |> Option.bind (fun region ->
        idOf region
        |> Option.bind (fun id -> gateOf world id region)
        |> Option.bind (fun gate -> CastMade.longRoad world gate)
        |> Option.map (fun road ->
            { Name = region.Name
              Away = Road.onFoot (Road.lengthOf road.Way)
              Home = world.Locations[road.Near].Name
              Places = region.Places |> Seq.map (fun place -> world.Locations[place].Name) |> Seq.toList }))

/// What the act's writer added for the land that waits, made there: its new places by the first place, then whoever and
/// whatever an event there needs, at that event's place. Made where the party stands, they would be a march of days off.
let peopled (pages: Page list) (world: World) (page: int) (number: int) (added: CastEntry list) : Event list =
    match waiting pages world with
    | None -> []
    | Some region ->
        let makeAt (world: World) (place: LocationId) (entries: CastEntry list) =
            let events = CastMade.made (uint64 (17 + page)) { world with PartyLocation = place } entries

            events @ StoryArc.bind (Evolve.fold world events) page events

        let unmade (world: World) (entry: CastEntry) = entry.Bound.IsNone && (StoryArc.namesake world entry).IsNone

        let places =
            match idOf region |> Option.bind (fun id -> gateOf world id region) with
            | Some gate ->
                added
                |> List.filter (fun entry -> entry.Kind = CastPlace && unmade world entry)
                |> makeAt world gate
            | None -> []

        let events =
            world.Arc
            |> Option.map (StoryArc.beatsOf number)
            |> Option.defaultValue []
            |> List.filter (_.Turn >> not)

        events
        |> List.fold
            (fun (made: Event list) beat ->
                let world = Evolve.fold world made

                match world.Arc |> Option.bind (fun arc -> StoryArc.placeOf arc beat) with
                | Some place when World.regionOf place world |> Option.exists (fun there -> there.Name = region.Name) ->
                    let asked = added |> List.map _.Key |> Set.ofList

                    made
                    @ (world.Arc.Value.Cast
                       |> List.filter (fun entry ->
                           asked.Contains entry.Key
                           && List.contains entry.Key beat.Needs
                           && entry.Kind <> CastPlace
                           && unmade world entry)
                       |> makeAt world place)
                | _ -> made)
            places
