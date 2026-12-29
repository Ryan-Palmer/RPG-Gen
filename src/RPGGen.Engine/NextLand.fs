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

/// The maps of the acts, first to last: the one that the story began on, then those drawn for its later acts.
let private chain (world: World) (arc: Arc) : string list =
    (world.Regions |> List.truncate 1 |> List.map _.Name) @ (arc.Acts |> List.choose _.Land)

/// How long the march is over these maps, each beside the one before it.
let private daysOver (names: string list) =
    names
    |> List.map (fun name -> maps |> List.find (snd >> (=) name) |> fst)
    |> List.pairwise
    |> List.sumBy (fun (one, other) -> beside one |> List.find (fst >> (=) other) |> snd)

let private milesOf (days: int) = days * 24

/// The lands of acts 2 and 3 of a story that starts at `start`, drawn before its plan is written: each beside the one
/// before it, and none twice. None for a story that does not start in one of our lands. The same story draws the same:
/// what differs between two in one land is the trouble that code picked and the heroes.
let drawn (world: World) (start: LocationId) : string list =
    match World.regionOf start world |> Option.bind idOf with
    | None -> []
    | Some home ->
        let told =
            (world.Trouble |> Option.defaultValue "")
            + String.concat "" (world.Party |> List.map (fun id -> world.Characters[id].Name))

        let rng = Rng.seeded (uint64 (told |> Seq.sumBy int))
        let onward taken from = beside from |> List.map fst |> List.except taken

        let pick (lands: string list) = lands[rng.Next lands.Length - 1]
        let second = onward [ home ] home |> List.filter (onward [ home ] >> List.isEmpty >> not) |> pick
        let third = onward [ home ] second |> pick
        [ nameOf second; nameOf third ]

let private placesOf (name: string) =
    let spec = Lands.openings[maps |> List.find (snd >> (=) name) |> fst]

    (spec.StartName, spec.StartDescription)
    :: (spec.Nearby |> List.map (fun place -> place.Name, place.Description))

/// What the writer of the plan is told of the lands drawn for it.
let planned (world: World) (start: LocationId) (names: string list) : ArcPrompts.Land list =
    match World.regionOf start world with
    | None -> []
    | Some region ->
        region.Name :: names
        |> List.pairwise
        |> List.map (fun (before, name) ->
            { Name = name
              Away = Road.onFoot (milesOf (daysOver [ before; name ]) * Srd.minutesPerMile Pace.Normal Terrain.Open)
              Home = before
              Places = placesOf name })

/// Whether nothing of act `number` can happen at a place of the plan: it lies in the land of a later act, or it is a whole
/// land by its name ("Bothbanks"), which would be made as one more place there.
let isNoPlace (world: World) (arc: Arc) (number: int) (entry: CastEntry) =
    entry.Kind = CastPlace
    && (chain world arc |> List.exists (StoryArc.sameName entry.Name)
        || arc.Acts
           |> List.exists (fun act ->
               act.Number > number
               && act.Land
                  |> Option.exists (placesOf >> List.exists (fun (name, _) -> Slug.samePlace name entry.Name))))

let private regionOf (world: World) (act: Act) =
    act.Land
    |> Option.bind (fun name -> world.Regions |> List.tryFind (fun region -> region.Name = name))

let private gate (world: World) (region: Region) = idOf region |> Option.bind (fun id -> gateOf world id region)

/// The land of an act, made as the act begins: its first place, those beside it, and the length of the road there from
/// the last of the story's lands that the party has been to. The road itself is laid when it is told of
/// (`CastMade.wayTo`). Nothing for an act with no land, or with one that is made already.
let opened (pages: Page list) (world: World) (act: Act) : Event list =
    match world.Arc, act.Land with
    | Some arc, Some name when (regionOf world act).IsNone ->
        let visited = pages |> Seq.collect _.Events |> Evolve.visited
        let before = chain world arc |> List.takeWhile ((<>) name)

        let isKnown name =
            world.Regions
            |> List.exists (fun region -> region.Name = name && not (Set.intersect region.Places visited).IsEmpty)

        let from = before |> List.tryFindIndexBack isKnown |> Option.defaultValue 0

        let home =
            world.Regions |> List.tryFind (fun region -> region.Name = before[from]) |> Option.bind (gate world)

        let toward, made =
            Setup.places (World.idTaken world) Lands.openings[maps |> List.find (snd >> (=) name) |> fst]

        let placesOf (world: World) = world.Locations |> Map.keys |> Set.ofSeq

        [ yield! made
          RegionOpened
              { Name = name
                Places = placesOf (Evolve.fold world made) - placesOf world }
          for home in Option.toList home do
              WayMeasured
                  { One = home
                    Other = toward
                    Miles = milesOf (daysOver (List.skip from before @ [ name ]))
                    Terrain = Terrain.Open } ]
    | _ -> []

/// An event with no place, in an act with a land of its own: at the first place of the land that its words name anywhere,
/// else at the land's first one. One whose words name a place of another land stays as it is.
let placed (world: World) (page: int) (act: Act) (cast: CastEntry list) (beat: Beat) : Beat * CastEntry list =
    match
        regionOf world act
        |> Option.bind (fun region -> gate world region |> Option.map (fun gate -> region, gate))
    with
    | Some(region, gate) when (StoryArc.placeNeed cast beat).IsNone ->
        let named =
            world.Locations.Values
            |> Seq.filter (fun place -> StoryArc.repeats (StoryArc.bareName place.Name) beat.What)
            |> Seq.sortBy (fun place ->
                beat.What.IndexOf(StoryArc.bareName place.Name, System.StringComparison.OrdinalIgnoreCase))
            |> Seq.toList

        let there = named |> List.tryFind (fun place -> region.Places.Contains place.Id)

        match there, named with
        | None, _ :: _ -> beat, []
        | _ ->
            let name = there |> Option.map _.Name |> Option.defaultValue world.Locations[gate].Name

            let put, added =
                StoryArc.placedByWords
                    world
                    page
                    cast
                    { beat with
                        What = $"At the {StoryArc.bareName name}." }

            { put with What = beat.What }, added
    | _ -> beat, []

/// What the writer of an act is told of its land.
let shown (world: World) (act: Act) : ArcPrompts.Land option =
    regionOf world act
    |> Option.bind (gate world)
    |> Option.bind (CastMade.longRoad world)
    |> Option.map (fun road ->
        { Name = act.Land.Value
          Away = Road.onFoot (Road.lengthOf road.Way)
          Home = world.Locations[road.Near].Name
          Places = placesOf act.Land.Value })

/// What an act's events need in its land and the world does not hold yet, made there: a new place by the land's first
/// one, then whoever and whatever an event there needs, at that event's place. Made where the party stands, they would be a
/// march of days off.
let peopled (world: World) (page: int) (act: Act) : Event list =
    let needed (world: World) (beat: Beat) =
        world.Arc.Value.Cast
        |> List.filter (fun entry -> entry.Bound.IsNone && List.contains entry.Key beat.Needs)

    let made (place: LocationId) (world: World) (entries: CastEntry list) =
        let events =
            CastMade.made
                (uint64 (17 + page))
                { world with PartyLocation = place }
                (entries |> List.filter (StoryArc.namesake world >> Option.isNone))

        events @ StoryArc.bind (Evolve.fold world events) page events

    let step (toward: LocationId) (region: string) (events: Event list) (beat: Beat) =
        let world = Evolve.fold world events
        let places = needed world beat |> List.filter (fun entry -> entry.Kind = CastPlace)

        // The land has it under this name.
        let held =
            places
            |> List.collect (fun entry ->
                match StoryArc.namesake world entry with
                | Some(Location place) ->
                    CastBound(entry.Key, Location place, page) :: StoryArc.choices world entry place
                | _ -> [])

        let placed = held @ made toward world places
        let world = Evolve.fold world placed

        let people =
            match StoryArc.placeOf world.Arc.Value beat with
            | Some place when World.regionOf place world |> Option.exists (fun there -> there.Name = region) ->
                needed world beat |> List.filter (fun entry -> entry.Kind <> CastPlace) |> made place world
            | _ -> []

        events @ placed @ people

    match
        world.Arc,
        regionOf world act
        |> Option.bind (fun region -> gate world region |> Option.map (fun gate -> gate, region.Name))
    with
    | Some arc, Some(toward, region) -> StoryArc.beatsOf act.Number arc |> List.fold (step toward region) []
    | _ -> []
