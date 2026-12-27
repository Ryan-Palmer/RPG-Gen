/// How someone or something of the arc's cast is made in the world.
module RPGGen.Core.CastMade

/// The op that makes a cast entry (#238). The arc writer wrote its role in secret, so the role stays on the DM's side:
/// in the cast entry and a person's Concept, which only the DM's prompts read. What the players see, its description
/// and its look, is built from what is safe to show: its name, and for a person a plain look (PlayersView.publicLook),
/// until the plot step writes its look (#243, LookStep). A creature's look is its name and is not asked for (#258): the
/// writer, never told the role, gave a fog and a haunted armour the looks of party members.
let creation (entry: CastEntry) : Op =
    let character look =
        CreateCharacter
            { Name = entry.Name
              Pronouns = entry.Pronouns
              Concept = entry.Role
              Visual = look
              Description = look
              StatBlock = None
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

/// These entries made where the party is, decided like the setup's ops.
let made (seed: uint64) (world: World) (entries: CastEntry list) : Event list =
    if entries.IsEmpty then
        []
    else
        let context: Decide.Context =
            { Rng = Rng.seeded seed
              AttackedThisPage = Set.empty
              Denials = None
              MayStopFighting = Set.empty
              RoundPage = false
              Budget = Decide.Budget.Unchecked }

        let _, events, _ = Decide.applyOps context world (entries |> List.map creation)
        events

/// The way to a beat's place from where a clue to it was found (#469), so that the map has a button: the place made with
/// an exit from there if it is not made yet, else a way there and back if there is none. A place the party has been to needs
/// no new way: the map already offers it.
let wayTo (world: World) (visited: bool) (from: LocationId) (page: int) (beat: Beat) : Event list =
    let own = world.Arc |> Option.bind (fun arc -> StoryArc.placeNeed arc.Cast beat)

    let way (one: LocationId) (other: LocationId) =
        if
            world.Locations.TryFind one
            |> Option.exists (fun place -> place.Exits |> List.exists (fun exit -> exit.To = other))
        then
            []
        else
            [ ExitAdded(
                  one,
                  { To = other
                    Label = $"the way to {world.Locations[other].Name}"
                    Tags = Set.empty }
              ) ]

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

            bound @ (if visited || place = from then [] else way from place @ way place from)
        | Some _ -> []
        | None ->
            let events = made (uint64 (13 + page)) { world with PartyLocation = from } [ entry ]
            events @ StoryArc.bind (Evolve.fold world events) page events
