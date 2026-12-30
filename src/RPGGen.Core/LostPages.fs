/// A story with a page that is lost (#599, Store.placed): what the later pages speak of and only that page made. Without a place
/// for the party to stand in, or a foe of the fight that is on, no page could be written after it.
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
    | CharacterMoved(_, place) -> [ place ]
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

/// The pages with stand-ins on the first lost one, as its events: each place that a page speaks of and none made, with a way to
/// where the party stood before it, and each trader and fighter likewise.
let fill (isLost: Page -> bool) (pages: Page list) =
    match pages |> List.tryFindIndex isLost with
    | None -> pages
    | Some first ->
        let before = pages |> List.truncate first |> Evolve.ofPages
        let events = pages |> List.collect Evolve.pageEvents
        let missing (known: Set<'id>) (told: 'id list) = List.distinct told |> List.filter (known.Contains >> not)

        let places =
            events
            |> List.collect placesOf
            |> missing (
                events
                |> List.choose (function
                    | LocationCreated place -> Some place.Id
                    | _ -> None)
                |> set
            )

        let people =
            pages
            |> List.collect peopleOf
            |> missing (
                events
                |> List.choose (function
                    | CharacterCreated who
                    | CompanionJoined who -> Some who.Id
                    | _ -> None)
                |> set
            )

        let foes =
            events
            |> List.collect (function
                | FightBegan combat -> combat.Order |> List.filter _.Side.IsFoeSide |> List.map _.Id
                | _ -> [])
            |> set

        let way (toward: Location) : Exit =
            { To = toward.Id
              Label = $"the way to {toward.Name}"
              Tags = Set.empty }

        let home = before.Locations.TryFind before.PartyLocation

        let standIns =
            [ for id in places do
                  let place =
                      { Id = id
                        Name = named (Id.location id)
                        Description = ""
                        Visual = ""
                        Exits = home |> Option.map way |> Option.toList
                        Tags = Set.empty }

                  yield LocationCreated place

                  if home.IsSome then
                      yield ExitAdded(before.PartyLocation, way place)
              for id in people do
                  yield! somebody before foes id ]

        pages
        |> List.mapi (fun index page ->
            if index = first then
                { page with
                    Events = standIns @ page.Events }
            else
                page)
