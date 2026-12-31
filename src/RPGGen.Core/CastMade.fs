/// How someone or something of the arc's cast is made in the world.
module RPGGen.Core.CastMade

/// The op that makes a cast entry (#238). The arc writer wrote its role in secret, so the role stays on the DM's side:
/// in the cast entry and a person's Concept, which only the DM's prompts read. What the players see, its description
/// and its look, is built from what is safe to show: its name, and for a person a plain look (PlayersView.publicLook),
/// until the plot step writes its look (#243, LookStep). A creature's look is its name and is not asked for (#258): the
/// writer, never told the role, gave a fog and a haunted armour the looks of party members.
/// A band of fighters gets a stat block (docs/design/gangs.md): a gang was a commoner with 4 hit points.
let creation (entry: CastEntry) : Op =
    let character look =
        CreateCharacter
            { Name = entry.Name
              Pronouns = entry.Pronouns
              Concept = entry.Role
              Visual = look
              Description = look
              StatBlock = BandWords.block entry.Name entry.Role
              Attitude = Indifferent
              Place = Place "here"
              Carrying = [] }

    match entry.Kind with
    | CastPerson -> character PlayersView.publicLook
    | CastCreature -> character entry.Name
    | CastPlace ->
        CreateLocation
            { Name = entry.Name
              Description = entry.Name
              Visual = entry.Name
              ConnectTo = Some(Place "here")
              WayThere = $"the way to {entry.Name}"
              WayBack = "the way back"
              PartyEntersNow = false }
    | CastThing ->
        CreateItem
            { Name = entry.Name
              Description = entry.Name
              Category = ItemCategory.Gear
              SrdKey = None
              Worth = None
              Destination = Destination "here"
              Quantity = 1 }

/// Somebody made before the plan's danger had its block, or before the party gained a level (`Menaces.unfitted`): the sheet
/// and the arms of this block, a creature's grown to the party's strength (`Menaces.grown`). Who they are, how they look and where they stand stays.
let fitted (world: World) (person: Character) (key: string) : Event list =
    let gearOf (statBlock: string option) =
        statBlock |> Option.bind Srd.tryStatBlock |> Option.map _.Gear |> Option.defaultValue []

    let theirs = gearOf person.StatBlock

    let old =
        person.Equipped
        |> Set.filter (fun id ->
            match World.tryItem id world |> Option.map _.Kind with
            | Some(Weapon gear | Armor gear) -> List.contains gear theirs
            | _ -> false)

    let spec =
        { Name = person.Name
          Pronouns = person.Pronouns
          Concept = person.Concept
          Visual = person.Visual
          Description = person.Description
          StatBlock = Some key
          Attitude = person.Attitude
          Place = Place(Id.location person.Location)
          Carrying = [] }

    match Decide.newNpc world spec person.Location person.Id with
    | CharacterCreated sheet :: arms ->
        [ for id in old -> TagSet(Item id, "destroyed") ]
        @ MenaceFitted
            { Menaces.grown world sheet with
                Visual = person.Visual
                Description = person.Description
                Purse = person.Purse
                Conditions = person.Conditions
                Exhaustion = person.Exhaustion
                Tags = person.Tags
                Equipped = person.Equipped - old }
          :: arms
    | _ -> []

/// These entries made where the party is, decided like the setup's ops.
let made (seed: uint64) (world: World) (entries: CastEntry list) : Event list =
    if entries.IsEmpty then
        []
    else
        let _, events, _ =
            Decide.applyOps (Decide.unchecked (Rng.seeded seed)) world (entries |> List.map creation)

        events

/// The long road into a region (#365): `Way` joins `Near`, on another map, to `Gate`, where it comes in.
type LongRoad =
    { Way: Way
      Near: LocationId
      Gate: LocationId }

/// The long road to the region of `place`, laid or not yet. None where there are no regions, or none is measured.
let longRoad (world: World) (place: LocationId) : LongRoad option =
    World.regionOf place world
    |> Option.bind (fun region ->
        world.Ways
        |> List.tryPick (fun way ->
            match region.Places.Contains way.One, region.Places.Contains way.Other with
            | true, false when (World.regionOf way.Other world).IsSome ->
                Some
                    { Way = way
                      Near = way.Other
                      Gate = way.One }
            | false, true when (World.regionOf way.One world).IsSome ->
                Some
                    { Way = way
                      Near = way.One
                      Gate = way.Other }
            | _ -> None))

/// The same, when `place` lies on another map than `from`: the road that joins the two, if there is one.
let roadBetween (world: World) (from: LocationId) (place: LocationId) : LongRoad option =
    let region place = World.regionOf place world |> Option.map _.Name

    if region from = region place then
        None
    else
        let joins (way: Way) =
            Set.ofList [ region way.One; region way.Other ] = Set.ofList [ region from; region place ]

        longRoad
            { world with
                Ways = List.sortBy (joins >> not) world.Ways }
            place

let private leadsTo (world: World) (one: LocationId) (other: LocationId) =
    world.Locations.TryFind one
    |> Option.exists (fun place -> place.Exits |> List.exists (fun exit -> exit.To = other))

/// Whether the long road is laid.
let isLaid (world: World) (road: LongRoad) = leadsTo world road.Near road.Gate

let private way (world: World) label (one: LocationId) (other: LocationId) =
    if leadsTo world one other then
        []
    else
        [ ExitAdded(
              one,
              { To = other
                Label = $"{label} to {world.Locations[other].Name}"
                Tags = Set.empty }
          ) ]

/// The long road, laid there and back.
let laid (world: World) (road: LongRoad) : Event list =
    way world "the long road" road.Near road.Gate @ way world "the long road back" road.Gate road.Near

/// The way to a beat's place from where a clue to it was found (#469), so that the map has a button: the place made with
/// an exit from there if it is not made yet, else a way there and back if there is none. A place the party has been to needs
/// no new way: the map already offers it. To a place on another map (#365) the long road is laid, and no other way: what a cave
/// tells of a tor three days off is no path from the cave.
let wayTo (world: World) (visited: bool) (from: LocationId) (page: int) (beat: Beat) : Event list =
    let own = world.Arc |> Option.bind (fun arc -> StoryArc.placeNeed arc.Cast beat)

    let ways place =
        match roadBetween world from place with
        | Some road -> laid world road
        | None when visited || place = from -> []
        | None -> way world "the way" from place @ way world "the way" place from

    match own with
    | None -> []
    | Some entry ->
        match StoryArc.entityOf entry |> Option.orElseWith (fun () -> StoryArc.namesake world entry) with
        | Some(Location place) when world.Locations.ContainsKey place ->
            // A namesake that the cast does not hold yet: bound, so that the event waits there.
            let bound =
                if entry.Bound.IsSome then
                    []
                else
                    CastBound(entry.Key, Location place, page) :: StoryArc.choices world entry place

            bound @ ways place
        | Some _ -> []
        | None ->
            let events = made (uint64 (13 + page)) { world with PartyLocation = from } [ entry ]
            events @ StoryArc.bind (Evolve.fold world events) page events
