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

let private decided (seed: uint64) (world: World) (ops: Op list) : Event list =
    if ops.IsEmpty then
        []
    else
        let context: Decide.Context =
            { Rng = Rng.seeded seed
              AttackedThisPage = Set.empty
              Denials = None
              MayStopFighting = Set.empty
              RoundPage = false
              Budget = Decide.Budget.Unchecked }

        let _, events, _ = Decide.applyOps context world ops
        events

/// These entries made where the party is, decided like the setup's ops.
let made (seed: uint64) (world: World) (entries: CastEntry list) : Event list =
    decided seed world (entries |> List.map creation)

/// People and creatures made at this place of the world (#486).
let madeAt (place: LocationId) (seed: uint64) (world: World) (entries: CastEntry list) : Event list =
    entries
    |> List.map creation
    |> List.map (fun op ->
        match op with
        | CreateCharacter spec ->
            CreateCharacter
                { spec with
                    Place = Place(Id.location place) }
        | other -> other)
    |> decided seed world
