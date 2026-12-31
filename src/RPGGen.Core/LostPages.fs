/// A story with a page or another line that is lost (#599, Store.loadTold): what the later pages speak of and only that line made.
/// Without a place for the party to stand in, or a foe of the fight that is on, no page could be written after it.
module RPGGen.Core.LostPages

/// "old-mill" is Old Mill: all that is still known of it.
let private named (id: string) =
    id.Split '-'
    |> Array.filter ((<>) "")
    |> Array.map (fun word -> string (System.Char.ToUpperInvariant word[0]) + word.Substring 1)
    |> String.concat " "

let private placesOf (event: Event) =
    match event with
    | StoryBegan(_, place)
    | PartyMoved(place, _)
    | CharacterMoved(_, place)
    | WaitSet(_, Some place) -> [ place ]
    | ExitAdded(from, exit) -> [ from; exit.To ]
    | LocationCreated place -> place.Id :: (place.Exits |> List.map _.To)
    | CharacterCreated who
    | CompanionJoined who -> [ who.Location ]
    | ItemCreated { Holder = InLocation place }
    | ItemTransferred(_, InLocation place) -> [ place ]
    | _ -> []

let private peopleOf (page: Page) =
    (page.Counter |> Option.defaultValue [] |> List.map _.Trader)
    @ (Evolve.pageEvents page
       |> List.collect (fun event ->
           match event with
           | FightBegan combat -> combat.Order |> List.map _.Id
           | CombatantJoined combatant -> [ combatant.Id ]
           // Whom the party tied up or told to wait is spoken of from then on.
           | BoundSet(who, true)
           | WaitSet(who, Some _) -> [ who ]
           | _ -> []))

/// Somebody of whom no more than the id is known, with the stat block that their name may tell.
let private somebody (world: World) (foes: Set<CharacterId>) (id: CharacterId) =
    let words = Id.character id

    let spec: NewCharacter =
        { Name = named words
          Pronouns = None
          Concept = "someone the party has met"
          Visual = ""
          Description = ""
          StatBlock =
            [ words; words.Substring(words.LastIndexOf '-' + 1) ]
            |> List.tryFind (Srd.tryStatBlock >> Option.isSome)
          Attitude = if foes.Contains id then Hostile else Indifferent
          Place = Place "here"
          Carrying = [] }

    Decide.newNpc world spec world.PartyLocation id

/// A page that begins in a fight is a round of it. So where the page after a lost one is none, the fight ended on the lost page,
/// and how is not known: the foes are gone, but they live.
let private endFights (isLost: Page -> bool) (pages: Page list) =
    let isOver (index: int) (page: Page) =
        isLost page
        && (pages
            |> List.tryItem (index + 1)
            |> Option.exists (fun next -> not (isLost next) && next.Round.IsNone))
        && (pages |> List.truncate index |> Evolve.ofPages |> _.Combat.IsSome)

    pages
    |> List.mapi (fun index page ->
        if isOver index page then
            { page with
                Events = [ FightEnded FightEnd.Routed ] }
        else
            page)

/// The pages with a stand-in for each place, trader, fighter and prisoner that nothing made, on the page that first speaks of it. A place has
/// a way to where the party stood before that page. No whole story has any (0 of 5,694 saved ones), so this asks for
/// no sign of damage: what was made may have been in a lost page, or in a line of the notebook, the counter or the table talk,
/// and a line can be gone without a trace.
let private standIn (pages: Page list) =
    let made = Evolve.ofPages pages

    let foes =
        pages
        |> List.collect Evolve.pageEvents
        |> List.collect (function
            | FightBegan combat -> combat.Order |> List.filter _.Side.IsFoeSide |> List.map _.Id
            | _ -> [])
        |> set

    let way (tags: Set<string>) (toward: Location) : Exit =
        { To = toward.Id
          Label = $"the way to {toward.Name}"
          Tags = tags }

    let isUnmade (world: World) (id: LocationId) = not (made.Locations.ContainsKey id || world.Locations.ContainsKey id)

    let isUnknown (world: World) (id: CharacterId) =
        not (made.Characters.ContainsKey id || world.Characters.ContainsKey id)

    let standInsFor (tags: Set<string>) (world: World) (page: Page) =
        let home = world.Locations.TryFind world.PartyLocation

        [ for id in Evolve.pageEvents page |> List.collect placesOf |> List.distinct |> List.filter (isUnmade world) do
              let place =
                  { Id = id
                    Name = named (Id.location id)
                    Description = ""
                    Visual = ""
                    Exits = home |> Option.map (way tags) |> Option.toList
                    Tags = Set.empty }

              yield LocationCreated place

              if home.IsSome then
                  yield ExitAdded(world.PartyLocation, way tags place)
          for id in peopleOf page |> List.distinct |> List.filter (isUnknown world) do
              yield! somebody world foes id ]

    pages
    |> List.mapFold
        (fun world page ->
            let told = { page with Arced = None }

            let told =
                { told with
                    Events = standInsFor Set.empty world told @ told.Events }

            // What only the arc speaks of is its secret still (PlayersView.arcMadeOn). The way there is made up, so it is hidden:
            // the map shows the arc's place at the end of an open one (PlayersView.seenOnMap).
            let secret =
                standInsFor
                    (Set.singleton "hidden")
                    (Evolve.fold world told.Events)
                    { page with
                        Events = page.Arced |> Option.defaultValue []
                        Arced = None
                        Counter = None
                        Asides = None }

            let whole =
                { told with
                    Arced = page.Arced |> Option.map (fun arced -> secret @ arced) }

            whole, Evolve.pageEvents whole |> List.fold Evolve.evolve world)
        Evolve.empty
    |> fst

/// The pages, so mended that a turn can be written after them.
let fill (isLost: Page -> bool) (pages: Page list) = pages |> endFights isLost |> standIn
