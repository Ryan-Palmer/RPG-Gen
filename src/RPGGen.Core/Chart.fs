/// The book's map as the players may see it (#340, docs/design/map.md): what is uncovered, where it stands on the sheet and
/// what its slip tells. Whatever is still under the shroud is in none of it, nor counted.
module RPGGen.Core.Chart

open RPGGen.Core.PlayersView

type State =
    | Visited
    /// A way the players know leads there from a place they have been to.
    | InSight
    /// A page named it, and no known way leads there.
    | HeardOf

type Place =
    {
        Id: LocationId
        Name: string
        State: State
        Here: bool
        Spot: Layout.Spot option
        /// The place on whose slip this one is told, when the sheet had no room for it.
        Inside: LocationId option
        /// "" unless the party has been there.
        Description: string
        /// Every way out the players know; none unless the party has been there.
        Ways: Exit list
        /// The pages the party was there on.
        Pages: int list
        MaySetOut: bool
    }

type Chart =
    {
        Places: Place list
        Roads: (Layout.Way * float) list
        /// Where the party's figures stand.
        Party: Layout.Spot option
    }

/// What the players know of the places after `pages`.
type private Known =
    { Seen: Seen
      Visited: Set<LocationId>
      States: Map<LocationId, State> }

let private known (pages: Page list) (world: World) =
    let seen = seen pages "" world
    let visited = pages |> Seq.collect _.Events |> Evolve.visited

    let inSight = visited |> Seq.collect (waysFrom seen visited) |> Seq.map _.To |> Set.ofSeq

    let state (location: Location) =
        if visited.Contains location.Id then Some Visited
        elif seen.Unknown.Contains location.Id then None
        elif inSight.Contains location.Id then Some InSight
        elif told pages location.Name then Some HeardOf
        else None

    { Seen = seen
      Visited = visited
      States =
        world.Locations
        |> Map.toSeq
        |> Seq.choose (fun (id, location) -> state location |> Option.map (fun state -> id, state))
        |> Map.ofSeq }

/// How long the name of each place known, or on the sheet already, is.
let private letters (known: Known) (sheet: Layout.Sheet) =
    known.Seen.World.Locations
    |> Map.filter (fun id _ -> known.States.ContainsKey id || sheet.Spots.ContainsKey id)
    |> Map.map (fun _ location -> location.Name.Length)

/// The sheet as the log has it.
let private stored (pages: Page list) =
    pages
    |> Seq.collect Evolve.pageEvents
    |> Seq.fold
        (fun (sheet: Layout.Sheet) event ->
            match event with
            | MapDrawn(spots, inside, roads) ->
                { Spots = spots |> List.fold (fun all (id, spot) -> all.Add(id, spot)) sheet.Spots
                  Inside = inside |> List.fold (fun all (id, host) -> all.Add(id, host)) sheet.Inside
                  Bends = roads |> List.fold (fun all (one, other, bend) -> all.Add((one, other), bend)) sheet.Bends }
            | _ -> sheet)
        Layout.empty

/// Each story's own number: its title and where it began.
let private seed (pages: Page list) =
    pages
    |> Seq.collect _.Events
    |> Seq.tryPick (fun event ->
        match event with
        | StoryBegan(bible, start) -> Some(bible.Title + Id.location start)
        | _ -> None)
    |> Option.defaultValue ""
    |> Seq.fold (fun sum letter -> (sum * 31 + int letter) % 99991) 7

/// `sheet` with room found for everything uncovered after `pages`.
let private filled (pages: Page list) (known: Known) (sheet: Layout.Sheet) =
    let ways =
        known.Visited
        |> Seq.collect (fun from ->
            waysFrom known.Seen known.Visited from |> List.map (fun way -> Layout.way from way.To))
        |> Set.ofSeq

    Layout.add (seed pages) (letters known sheet) ways sheet

/// The event to keep with the newest of `after`: what the map gains on it. `before`: the story without what is new. A
/// story from before the map was laid out when it was opened, so that sheet comes first and nothing on it moves.
let drawn (before: Page list) (after: Page list) : Event option =
    let laid = stored before

    let opened = if before.IsEmpty then laid else filled before (known before (Evolve.ofPages before)) laid

    let sheet = filled after (known after (Evolve.ofPages after)) opened

    let gained (all: Map<_, _>) (had: Map<_, _>) = all |> Map.toList |> List.filter (fst >> had.ContainsKey >> not)

    match gained sheet.Spots laid.Spots, gained sheet.Inside laid.Inside, gained sheet.Bends laid.Bends with
    | [], [], [] -> None
    | spots, inside, roads ->
        Some(MapDrawn(spots, inside, roads |> List.map (fun ((one, other), bend) -> one, other, bend)))

/// The pages the party was at each place on, oldest first.
let private stays (pages: Page list) : Map<LocationId, int list> =
    pages
    |> List.mapFold
        (fun (here: LocationId list) page ->
            let been = here @ (Evolve.visited page.Events |> Set.toList) |> List.distinct

            let last =
                page.Events
                |> List.fold
                    (fun here event ->
                        match event with
                        | StoryBegan(_, place)
                        | PartyMoved(place, _) -> [ place ]
                        | _ -> here)
                    here

            been |> List.map (fun place -> place, page.Number), last)
        []
    |> fst
    |> List.concat
    |> List.groupBy fst
    |> List.map (fun (place, stays) -> place, List.map snd stays)
    |> Map.ofList

/// The map after `pages`; `world` is the world after them.
let ofPages (pages: Page list) (world: World) : Chart =
    let known = known pages world
    let sheet = stored pages |> filled pages known
    let stays = stays pages

    { Places =
        [ for KeyValue(id, state) in known.States do
              let location = world.Locations[id]

              { Id = id
                Name = location.Name
                State = state
                Here = id = world.PartyLocation
                Spot = sheet.Spots.TryFind id
                Inside = sheet.Inside.TryFind id
                Description = if state.IsVisited then location.Description else ""
                Ways = waysFrom known.Seen known.Visited id
                Pages = stays.TryFind id |> Option.defaultValue []
                MaySetOut = (Travel.maySetOut known.Seen known.Visited id).IsOk } ]
      Roads =
        Map.toList sheet.Bends
        |> List.filter (fun ((one, other), _) -> known.States.ContainsKey one && known.States.ContainsKey other)
      Party =
        sheet.Inside.TryFind world.PartyLocation
        |> Option.defaultValue world.PartyLocation
        |> Layout.standing (letters known sheet) sheet }
