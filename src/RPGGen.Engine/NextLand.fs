/// A map for each act (#365, docs/design/map-acts-build.md section 3): a story that begins in one of our lands gets the land
/// beside it when its next act begins. Code picks and makes it; the players learn of it when somebody or something tells
/// the way (WayClue).
module RPGGen.Engine.NextLand

open System
open RPGGen.Core
open RPGGen.Core.Tables.Neighbours

let private nameOf (id: string) = maps |> List.find (fst >> (=) id) |> snd

/// Our own lands.
let ours: StoryLand list =
    [ for id, name in maps ->
          { Name = name
            World = None
            Year = None
            Spec = Lands.openings[id]
            Beside =
              neighbours
              |> List.choose (fun row ->
                  if row.One = id then Some(nameOf row.Other, row.Days)
                  elif row.Other = id then Some(nameOf row.One, row.Days)
                  else None)
            PeopleIn = fun _ -> []
            Joined = fun _ _ rows -> rows, [] } ]

/// The land of this name, ours or one of the player's files (`known`: `Engine.KnownLands`, as in all of this module).
let private tryLand (known: StoryLand list) (name: string) = ours @ known |> List.tryFind (fun land -> land.Name = name)

/// How many years a later land may be from the year of the story's first one, by their files.
let private maxYears = 5

/// Days on foot: the draw takes a longer road only where it has none so short. A journey tells its nights in one line, however
/// many (`Journeys.quiet`), and something stops it once at most on each road, on a page of its own (`Road.stopped`).
let private shortRoads = [ 16; Int32.MaxValue ]

/// Where the land's road comes in, and where the road out of it begins: its first place. The file may give that another name
/// since the story made it: then where the party stands, or any place there. With no road there is no way on.
let private gateOf (world: World) (land: StoryLand) (region: Region) =
    let places = region.Places |> Seq.choose (fun place -> World.tryLocation place world)

    places
    |> Seq.tryFind (fun location -> location.Name = land.Spec.StartName)
    |> Option.orElse (
        places
        |> Seq.filter (_.Id >> World.isRoadside world >> not)
        |> Seq.sortBy (fun location -> location.Id <> world.PartyLocation)
        |> Seq.tryHead
    )
    |> Option.map _.Id

/// The first map of a new story (`setup`: page 0's own events), if it begins in one of our lands.
let first (spec: Setup.OpeningSpec) (setup: Event list) : Event list =
    Lands.openings
    |> Map.tryPick (fun id land ->
        if land.Bible.Title = spec.Bible.Title && land.StartName = spec.StartName then Some id else None)
    |> Option.map (fun id ->
        RegionOpened
            { Name = nameOf id
              Places = (Evolve.fold Evolve.empty setup).Locations |> Map.keys |> Set.ofSeq
              World = None
              Weather = Some spec.Weather })
    |> Option.toList

/// Page 0's own events of a new story, before its plan: the world, its heroes and its first map.
let begun (spec: Setup.OpeningSpec) : Result<Event list, string list> =
    Setup.opening spec |> Result.map (fun setup -> setup @ first spec setup)

/// The maps of the acts, first to last: the one that the story began on, then those drawn for its later acts.
let private chain (world: World) (arc: Arc) : string list =
    (world.Regions |> List.truncate 1 |> List.map _.Name) @ (arc.Acts |> List.choose _.Land)

/// The days from a land to the one beside it.
let private daysTo (known: StoryLand list) (one: string, other: string) =
    tryLand known one
    |> Option.bind (fun land -> land.Beside |> List.tryFind (fst >> (=) other))
    |> Option.map snd

/// How long the march is over these maps, each beside the one before it.
let private daysOver (known: StoryLand list) (names: string list) =
    names |> List.pairwise |> List.sumBy (daysTo known >> Option.defaultValue 0)

/// The arc with only the lands that can be had: made already, or with a file that has the road there. An act whose land is
/// gone stays on the map of the act before (#516): the files are the player's to move.
let settled (known: StoryLand list) (world: World) (arc: Arc) : Arc =
    let home = world.Regions |> List.tryHead |> Option.map _.Name

    let isThere before name =
        world.Regions |> List.exists (fun region -> region.Name = name)
        || (tryLand known name).IsSome
           && before |> Option.exists (fun before -> (daysTo known (before, name)).IsSome)

    let acts, _ =
        arc.Acts
        |> List.mapFold
            (fun kept act ->
                match act.Land with
                | Some name when not (isThere (kept |> Option.orElse home) name) -> { act with Land = kept }, kept
                | Some name -> act, Some name
                | None -> act, kept)
            None

    { arc with Acts = acts }

let private milesOf (days: int) = days * 24

/// The lands of acts 2 and 3 of a story that starts at `start`, drawn before its plan is written: each beside the one
/// before it, and none twice. None for a story that does not start in one of our lands. The same story draws the same:
/// what differs between two in one land is the trouble that code picked and the heroes.
/// A land of a known world leads to others of that world and about that year only, ours to ours.
let drawn (known: StoryLand list) (world: World) (start: LocationId) : string list =
    match World.regionOf start world |> Option.bind (_.Name >> tryLand known) with
    | None -> []
    | Some home ->
        let told =
            (world.Trouble |> Option.defaultValue "")
            + String.concat "" (world.Party |> List.map (fun id -> world.Characters[id].Name))

        let rng = Rng.seeded (uint64 (told |> Seq.sumBy int))

        let fits (land: StoryLand) =
            land.World = home.World
            && (match home.Year, land.Year with
                | Some first, Some year -> abs (year - first) <= maxYears
                | first, year -> first = year)

        // By roads of so many days at most.
        let onward longest (land: StoryLand) =
            land.Beside
            |> List.filter (fun (name, days) -> name <> home.Name && days <= longest)
            |> List.choose (fst >> tryLand known)
            |> List.filter fits

        let pick (lands: StoryLand list) = lands[rng.Next lands.Length - 1]

        shortRoads
        |> List.tryPick (fun longest ->
            match onward longest home |> List.filter (onward longest >> List.isEmpty >> not) with
            | [] -> None
            | lands -> Some(longest, lands))
        |> Option.map (fun (longest, lands) ->
            let second = pick lands
            [ second.Name; (pick (onward longest second)).Name ])
        |> Option.defaultValue []

let private placesOf (land: StoryLand) =
    (land.Spec.StartName, land.Spec.StartDescription)
    :: (land.Spec.Nearby |> List.map (fun place -> place.Name, place.Description))

let private regionOf (world: World) (act: Act) =
    act.Land
    |> Option.bind (fun name -> world.Regions |> List.tryFind (fun region -> region.Name = name))

/// The long road into a land that is made.
let private roadTo (world: World) (region: Region) =
    region.Places |> Seq.tryHead |> Option.bind (CastMade.longRoad world)

/// The land of an act, made as the act begins: its first place, those beside it, and the length of the road there from
/// the last of the story's lands that the party has been to. The road itself is laid when it is told of
/// (`CastMade.wayTo`). Nothing for an act with no land, or with one that is made already.
let opened (known: StoryLand list) (pages: Page list) (world: World) (act: Act) : Event list =
    let arc = world.Arc |> Option.map (settled known world)

    let isThere = arc |> Option.bind (StoryArc.tryAct act.Number)

    match arc, act.Land |> Option.bind (fun _ -> isThere) |> Option.bind _.Land |> Option.bind (tryLand known) with
    | Some arc, Some land when world.Regions |> List.forall (fun region -> region.Name <> land.Name) ->
        let name = land.Name
        let visited = pages |> Seq.collect Evolve.pageEvents |> Evolve.visited
        let before = chain world arc |> List.takeWhile ((<>) name)

        let isKnown name =
            world.Regions
            |> List.exists (fun region -> region.Name = name && not (Set.intersect region.Places visited).IsEmpty)

        let from = before |> List.tryFindIndexBack isKnown |> Option.defaultValue 0

        let home =
            world.Regions
            |> List.tryFind (fun region -> region.Name = before[from])
            |> Option.bind (fun region ->
                tryLand known region.Name |> Option.bind (fun land -> gateOf world land region))

        let toward, made = Setup.places (World.idTaken world) land.Spec

        // The story's now is the first land's year.
        let now =
            world.Regions
            |> List.tryHead
            |> Option.bind (_.Name >> tryLand known)
            |> Option.bind _.Year
            |> Option.orElse land.Year

        [ yield! made
          match land.Spec.Land with
          | Some said ->
              // The heroes and the brief's people: nobody of the library has their names.
              let taken =
                  (world.Party |> List.choose (fun id -> World.tryCharacter id world) |> List.map _.Name)
                  @ (world.Brief |> Option.map _.People |> Option.defaultValue [] |> List.map _.Name)

              let residents, cards =
                  now |> Option.map land.PeopleIn |> Option.defaultValue [] |> land.Joined now taken

              yield!
                  { said with
                      Residents = residents
                      Cards = cards }
                  |> Setup.ofLand
                      (made
                       |> List.choose (function
                           | LocationCreated place -> Some(place.Id, place.Name)
                           | _ -> None))
                      land.Spec.Weather
          | None ->
              RegionOpened
                  { Name = name
                    Places =
                      made
                      |> List.choose (function
                          | LocationCreated place -> Some place.Id
                          | _ -> None)
                      |> Set.ofList
                    World = None
                    Weather = Some land.Spec.Weather }
          for home in Option.toList home do
              WayMeasured
                  { One = home
                    Other = toward
                    Miles = milesOf (daysOver known (List.skip from before @ [ name ]))
                    Terrain = Terrain.Open } ]
    | _ -> []

/// The names of the places in the land of each act: those the world has there, else those it will be made with.
let private lands (known: StoryLand list) (world: World) (arc: Arc) : (int * string list) list =
    let namesIn (region: Region) =
        region.Places
        |> Seq.choose (fun place -> World.tryLocation place world)
        |> Seq.map _.Name
        |> Seq.toList

    [ for act in arc.Acts do
          match regionOf world act, act.Land, world.Regions with
          | Some region, _, _ -> act.Number, namesIn region
          | None, Some name, _ ->
              act.Number, tryLand known name |> Option.map (placesOf >> List.map fst) |> Option.defaultValue []
          | None, None, home :: _ when act.Number = 1 -> act.Number, namesIn home
          | _ -> () ]

/// The same with the name of each land before its places: an event "in Redwater" is there too.
let private landsAndNames (known: StoryLand list) (world: World) (arc: Arc) =
    lands known world arc
    |> List.map (fun (number, places) ->
        let ofAct = arc.Acts |> List.tryFind (fun act -> act.Number = number) |> Option.bind _.Land

        let home = world.Regions |> List.tryHead |> Option.map _.Name
        number, Option.toList (ofAct |> Option.orElse home) @ places)

/// Whether a place, by its name, lies in the land of another act and not in this one's.
let private isElsewhere (lands: (int * string list) list) (number: int) (name: string) =
    let holds (_, places) = places |> List.exists (Slug.samePlace name)
    let own, others = lands |> List.partition (fst >> (=) number)
    List.exists holds others && not (List.exists holds own)

/// Words without the name of the land where the act after this one happens.
let withoutOnward (arc: Arc) (number: int) (words: string) =
    let landOf number = StoryArc.tryAct number arc |> Option.bind _.Land

    landOf (number + 1)
    // Two acts are on one map where a land is gone (`settled`).
    |> Option.filter (fun land -> landOf number <> Some land)
    |> Option.map (fun land ->
        words.Replace(StoryArc.bareName land, "another land", StringComparison.OrdinalIgnoreCase))
    |> Option.defaultValue words

/// The place in another act's land where this event happens, by its needs or by its words (#365: an act happens in its
/// own land). Words that only mention a place there ("the man from the bridge") put nothing there.
let strayPlace (known: StoryLand list) (world: World) (arc: Arc) (cast: CastEntry list) (beat: Beat) : string option =
    if arc.Acts |> List.forall _.Land.IsNone then
        None
    else
        let lands = landsAndNames known world arc

        let needed =
            StoryArc.placeNeed cast beat
            |> Option.map (fun entry ->
                match StoryArc.entityOf entry with
                | Some(Location place) when world.Locations.ContainsKey place -> world.Locations[place].Name
                | _ -> entry.Name)

        // The turning point tells of the next land: no sign that it happens there.
        let what = if beat.Turn then withoutOnward arc beat.Act beat.What else beat.What

        let isNamed name = StoryArc.repeats (StoryArc.bareName name) what

        // Its words name a place of its own land as well: the other one is a mention ("who drowned at the Jam Sheds").
        let byWords =
            if lands |> List.filter (fst >> (=) beat.Act) |> List.collect snd |> List.exists isNamed then
                None
            else
                StoryArc.placeByWords (List.collect snd lands) what

        Option.toList needed @ Option.toList byWords |> List.tryFind (isElsewhere lands beat.Act)

/// The events of acts 2 and 3 that wait in another act's land. None does in an act that is written, and none waits
/// anywhere before that (`StoryArc.unmadePlaces` and the rest read the act in play).
let strays (known: StoryLand list) (world: World) (arc: Arc) : BeatKey list =
    arc.Beats
    |> List.filter (fun beat ->
        beat.Act > 1 && StoryArc.waiting beat && (strayPlace known world arc arc.Cast beat).IsSome)
    |> List.map _.Key

/// The events of an act whose land is made that have no place there: they could happen wherever the party is.
let private adrift (world: World) (arc: Arc) : BeatKey list =
    arc.Acts
    |> List.filter (fun act -> act.Detailed && (regionOf world act).IsSome)
    |> List.collect (fun act -> StoryArc.beatsOf act.Number arc)
    |> List.filter (fun beat -> StoryArc.waiting beat && (StoryArc.placeNeed arc.Cast beat).IsNone)
    |> List.map _.Key

/// The turning points of written acts that do not tell of the next act's land (#592).
let private wayless (arc: Arc) : BeatKey list =
    [ for act in arc.Acts |> List.filter _.Detailed do
          let next = StoryArc.tryAct (act.Number + 1) arc |> Option.bind _.Land

          match next, StoryArc.turnOf act.Number arc with
          | Some land, Some turn when Some land <> act.Land && withoutOnward arc act.Number turn.What = turn.What ->
              turn.Key
          | _ -> () ]

/// The reviser's edits without any that puts an event of act 2 or 3 in another act's land, or nowhere once its land is made,
/// or that takes the way to the next land out of a turning point.
let withoutStrays (known: StoryLand list) (world: World) (edits: ArcEdit list) : ArcEdit list =
    match world.Arc |> Option.map (settled known world) with
    | None -> edits
    | Some arc ->
        edits
        |> List.fold
            (fun (arc, kept) edit ->
                let after = Evolve.applyEdit edit arc
                let wrong arc = strays known world arc @ adrift world arc @ wayless arc

                if List.except (wrong arc) (wrong after) |> List.isEmpty then after, kept @ [ edit ] else arc, kept)
            (arc, [])
        |> snd

/// The map that an act happens on, once it is made: act 1's is the one that the story began on. None in a story whose acts
/// have no lands of their own.
let private mapOf (world: World) (arc: Arc) (act: Act) : Region option =
    if arc.Acts |> List.forall _.Land.IsNone then None
    elif act.Number = 1 then List.tryHead world.Regions
    else regionOf world act

/// What the writer of an act is told of where it happens (#365): its own land, and the way on. None in a story whose acts
/// have no lands.
let whereabouts (known: StoryLand list) (world: World) (arc: Arc) (act: Act) : ArcPrompts.Where option =
    mapOf world arc act
    |> Option.map (fun region ->
        let road = roadTo world region

        let placesIn (region: Region) =
            region.Places
            |> Seq.map (fun place -> world.Locations[place])
            |> Seq.map (fun place -> place.Name, place.Description)
            |> Seq.toList

        let next = arc.Acts |> List.tryFind (fun other -> other.Number = act.Number + 1)

        { Behind =
            arc.Acts
            |> List.filter (fun other -> other.Number < act.Number)
            |> List.choose (mapOf world arc)
            |> List.filter (fun land -> land.Name <> region.Name)
            |> List.distinctBy _.Name
            |> List.map (fun land -> land.Name, placesIn land)
          Name = region.Name
          Away =
            road
            |> Option.map (fun road ->
                $"{Road.onFoot (Road.lengthOf road.Way)} from {world.Locations[road.Near].Name}")
          Places = placesIn region
          Onward =
            next
            |> Option.bind (fun next -> next.Land |> Option.map (fun name -> next, name))
            |> Option.filter (fun (_, name) -> name <> region.Name)
            |> Option.map (fun (next, name) ->
                { Land = name
                  Question = next.Question
                  Wants = next.Front.Wants
                  Away =
                    Road.onFoot (
                        milesOf (daysOver known [ region.Name; name ]) * Srd.minutesPerMile Pace.Normal Terrain.Open
                    ) }) })

/// Who and what the events of an act may need: of the plan's cast, whoever is not met yet, is with the party or is in the
/// act's land; then the land's own places. Nobody who stayed in another land, so that no event waits for them.
let available (known: StoryLand list) (world: World) (arc: Arc) (act: Act) (page: int) : CastEntry list =
    match mapOf world arc act with
    | None -> arc.Cast
    | Some region ->
        let lands = landsAndNames known world arc

        let rec isHere holder =
            match holder with
            | InLocation place -> region.Places.Contains place
            | HeldBy who -> isWith who
            | InContainer box -> World.tryItem box world |> Option.exists (_.Holder >> isHere)

        and isWith who =
            List.contains who world.Party
            || World.tryCharacter who world
               |> Option.exists (fun person -> person.Life <> Dead && region.Places.Contains person.Location)

        let isFree (entry: CastEntry) =
            match StoryArc.entityOf entry |> Option.orElseWith (fun () -> StoryArc.namesake world entry) with
            | Some(Location place) -> region.Places.Contains place
            | Some(Character who) -> isWith who
            | Some(Item item) -> World.tryItem item world |> Option.exists (_.Holder >> isHere)
            | _ -> entry.Kind <> CastPlace || not (isElsewhere lands act.Number entry.Name)

        let free = arc.Cast |> List.filter isFree

        let own =
            region.Places
            |> Seq.map (fun place -> world.Locations[place])
            |> Seq.filter (fun place ->
                free
                |> List.forall (fun entry -> entry.Kind <> CastPlace || not (Slug.samePlace entry.Name place.Name)))
            |> Seq.toList

        free
        @ (List.zip (StoryArc.castKeys "k" arc.Cast |> Seq.take own.Length |> Seq.toList) own
           |> List.map (fun (key, place) ->
               { Key = key
                 Kind = CastPlace
                 Name = place.Name
                 Role = place.Description
                 Wants = None
                 Bound = Some(Location place.Id, page)
                 Safe = false
                 Hub = None
                 Pronouns = None }))

/// Whether words name another act's land or a place there.
let namesElsewhere (known: StoryLand list) (world: World) (arc: Arc) (act: Act) (words: string) =
    let own, others = landsAndNames known world arc |> List.partition (fst >> (=) act.Number)
    let own = List.collect snd own

    others
    |> List.collect snd
    |> List.exists (fun name ->
        StoryArc.repeats (StoryArc.bareName name) words && not (own |> List.exists (Slug.samePlace name)))

/// The world with the places of the act's own map only.
let onItsMap (world: World) (arc: Arc) (act: Act) : World =
    mapOf world arc act
    |> Option.map (fun region ->
        { world with
            Locations = world.Locations |> Map.filter (fun place _ -> region.Places.Contains place) })
    |> Option.defaultValue world

/// The road to the act that has just begun, laid when the page that ended the act before names where it goes (#365).
let wayTold (world: World) (act: Act) (narration: string) : Event list =
    match regionOf world act |> Option.bind (roadTo world) with
    | Some road when
        [ act.Land.Value; world.Locations[road.Gate].Name ]
        |> List.exists (fun name -> StoryArc.repeats (StoryArc.bareName name) narration)
        ->
        CastMade.laid world road
    | _ -> []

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
        |> Option.bind (fun region -> roadTo world region |> Option.map (fun road -> road.Gate, region.Name))
    with
    | Some arc, Some(toward, region) ->
        StoryArc.beatsOf act.Number arc |> List.filter StoryArc.waiting |> List.fold (step toward region) []
    | _ -> []
