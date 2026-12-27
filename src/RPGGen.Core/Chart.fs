/// The book's map as the players may see it (#340, docs/design/map.md): what is uncovered, where it stands on which sheet and
/// what its slip tells. Whatever is still under the shroud is in none of it, nor counted.
module RPGGen.Core.Chart

open RPGGen.Core.PlayersView

type State =
    | Visited
    /// A way the players know leads there from a place they have been to, or a journey went past it (#348).
    | InSight
    /// A page named it, and no known way leads there.
    | HeardOf

/// What the players know they leave open when they first go to another region (#365). Nothing hidden is in it.
type Leaf =
    {
        Leaving: string
        Toward: string
        /// The days on the road there, when it has been measured.
        Days: int option
        /// Purposes that began in this region, then what people of it still owe.
        Open: string list
        /// Names of the places in sight here.
        Unseen: string list
    }

type Place =
    {
        Id: LocationId
        Name: string
        State: State
        Here: bool
        /// What the map draws: known once the party has been there or a page has named it.
        Kind: PlaceKind option
        /// The number of its sheet, and where it stands there.
        Spot: (int * Layout.Spot) option
        /// "" unless the party has been there.
        Description: string
        /// Every way out the players know; none unless the party has been there.
        Ways: Exit list
        /// The pages the party was there on.
        Pages: int list
        MaySetOut: bool
        /// How far it is from the party, when that is a journey and a page has named the place (#469).
        FarOff: string option
        /// What the party leaves behind, when setting out for here takes it off its region's map for the first time (#365).
        Leaf: Leaf option
    }

type Chart =
    {
        Places: Place list
        Roads: (Layout.Way * float) list
        /// The sheet the party's figures stand on, and where.
        Party: (int * Layout.Spot) option
        /// The name of each sheet's region (#365); none in a book with one map.
        Regions: Map<int, string>
        /// The places a road leaves from for another region, and that region's name.
        Leaving: (LocationId * string) list
    }

/// What the players know of the places after `pages`.
type private Known =
    { Seen: Seen
      Visited: Set<LocationId>
      States: Map<LocationId, State> }

let private knownAfter (pages: Page list) (world: World) =
    let seen = seenOnMap pages world
    let visited = pages |> Seq.collect _.Events |> Evolve.visited

    let inSight = visited |> Seq.collect (waysFrom seen visited) |> Seq.map _.To |> Set.ofSeq

    let state (location: Location) =
        // A stop on the road is a mark on it, not a place of the map (#348).
        if World.isRoadside world location.Id then None
        elif visited.Contains location.Id then Some Visited
        elif seen.Unknown.Contains location.Id then None
        elif inSight.Contains location.Id || world.Passed.Contains location.Id then Some InSight
        elif told pages location.Name then Some HeardOf
        else None

    { Seen = seen
      Visited = visited
      States =
        world.Locations
        |> Map.toSeq
        |> Seq.choose (fun (id, location) -> state location |> Option.map (fun state -> id, state))
        |> Map.ofSeq }

/// Every place that stands on a sheet, with the sheet's number.
let private spots (sheets: Layout.Sheets) =
    Map.ofSeq
        [ for KeyValue(number, sheet) in sheets do
              for KeyValue(id, spot) in sheet.Spots -> id, (number, spot) ]

let private bends (sheets: Layout.Sheets) = sheets.Values |> Seq.collect (_.Bends >> Map.toSeq) |> Map.ofSeq

/// How long the name of each place known, or on a sheet already, is.
let private letters (known: Known) (sheets: Layout.Sheets) =
    let standing = spots sheets

    // A place on a sheet may be gone from the world: a line of the story's files that cannot be read is left out.
    let length id = known.Seen.World.Locations.TryFind id |> Option.map _.Name.Length |> Option.defaultValue 0

    Seq.append known.States.Keys standing.Keys |> Seq.map (fun id -> id, length id) |> Map.ofSeq

/// The sheets as the log has them.
let private stored (pages: Page list) : Layout.Sheets =
    let standing, leaning =
        pages
        |> List.collect Evolve.pageEvents
        |> List.choose (fun event ->
            match event with
            | MapDrawn(spots, roads) -> Some(spots, roads)
            | _ -> None)
        |> List.unzip

    let roads = List.concat leaning

    List.concat standing
    |> List.groupBy (fun (_, number, _) -> number)
    |> List.map (fun (number, places) ->
        let spots = places |> List.map (fun (id, _, spot) -> id, spot) |> Map.ofList

        let sheet: Layout.Sheet =
            { Spots = spots
              Bends =
                roads
                |> List.filter (fun (one, other, _) -> spots.ContainsKey one && spots.ContainsKey other)
                |> List.map (fun (one, other, bend) -> (one, other), bend)
                |> Map.ofList }

        number, sheet)
    |> Map.ofList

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

/// `sheets` with room found for everything uncovered after `pages`.
let private filled (pages: Page list) (known: Known) (sheets: Layout.Sheets) =
    let onMap (one, other) = known.States.ContainsKey one && known.States.ContainsKey other

    // A place the party only went past stands by the road that went there: no way out of it is known.
    let past =
        known.Seen.Used
        |> Set.filter (fun (one, other) ->
            onMap (one, other) && [ one; other ] |> List.exists (fun id -> known.States[id].IsInSight))
        |> Set.map (fun (one, other) -> Layout.way one other)

    let ways =
        known.Visited
        |> Seq.collect (fun from ->
            waysFrom known.Seen known.Visited from |> List.map (fun way -> Layout.way from way.To))
        |> Seq.filter onMap
        |> Set.ofSeq
        |> Set.union past

    let region id = known.Seen.World.Regions |> List.tryFindIndex _.Places.Contains(id)

    Layout.add region (seed pages) (letters known sheets) ways sheets

/// The sheets after `pages`. What the log does not hold yet is laid out page by page, as if it had been kept: so a story
/// from before the map has the same sheets whichever later pages are torn out or left behind in a fork.
let private laid (pages: Page list) (known: Known) : Layout.Sheets =
    let sheets = stored pages
    let standing = spots sheets

    if known.States.Keys |> Seq.forall standing.ContainsKey then
        filled pages known sheets
    else
        let kept =
            pages
            |> List.tryFindIndexBack (Evolve.pageEvents >> List.exists _.IsMapDrawn)
            |> Option.defaultValue 0

        let worlds =
            pages
            |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
            |> List.tail

        List.indexed worlds
        |> List.skip kept
        |> List.fold
            (fun sheets (index, world) ->
                let pages = List.truncate (index + 1) pages
                filled pages (knownAfter pages world) sheets)
            sheets

/// The event to keep with the newest of `pages`: all that the map has and the log has not.
let drawn (pages: Page list) : Event option =
    let had = stored pages
    let sheets = laid pages (knownAfter pages (Evolve.ofPages pages))

    let gained (all: Map<_, _>) (had: Map<_, _>) = all |> Map.toList |> List.filter (fst >> had.ContainsKey >> not)

    match gained (spots sheets) (spots had), gained (bends sheets) (bends had) with
    | [], [] -> None
    | spots, roads ->
        Some(
            MapDrawn(
                spots |> List.map (fun (id, (number, spot)) -> id, number, spot),
                roads |> List.map (fun ((one, other), bend) -> one, other, bend)
            )
        )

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

/// Where the party was when each event that `pick` wants happened.
let private whereMade (pick: Event -> 'id option) (pages: Page list) : Map<'id, LocationId> =
    pages
    |> List.collect Evolve.pageEvents
    |> List.mapFold
        (fun (here: LocationId option) event ->
            match event with
            | StoryBegan(_, place)
            | PartyMoved(place, _) -> None, Some place
            | event -> Option.map2 (fun id place -> id, place) (pick event) here, here)
        None
    |> fst
    |> List.choose id
    |> Map.ofList

/// What is still open in `region`, as far as the players know.
let private leaf (pages: Page list) (known: Known) (world: World) (region: Region) (toward: LocationId, there: Region) =
    let begun =
        pages
        |> whereMade (function
            | QuestStarted quest -> Some quest.Id
            | _ -> None)

    let promised =
        pages
        |> whereMade (function
            | PromiseMade promise -> Some promise.Id
            | _ -> None)

    let here (place: LocationId option) = place |> Option.exists region.Places.Contains

    let purposes =
        world.Quests.Values
        |> Seq.filter (fun quest -> quest.Status.IsActive && here (begun.TryFind quest.Id))
        |> Seq.map _.Title

    let owed =
        // By where it was promised: that the giver has gone elsewhere is not for the leaf to tell.
        Promises.opened world
        |> List.filter (fun promise ->
            here (promised.TryFind promise.Id) && not (List.contains promise.From world.Party))
        |> List.choose (fun promise ->
            world.Characters.TryFind promise.From
            |> Option.map (fun giver ->
                let what =
                    promise.Item
                    |> Option.bind world.Items.TryFind
                    |> Option.map _.Name
                    |> Option.defaultValue (Gold.words promise.Amount)

                $"{giver.Name} owes you {what}"))
        |> List.filter (namesHidden known.Seen >> not)

    { Leaving = region.Name
      Toward = there.Name
      Days = Road.days world world.PartyLocation toward
      Open = Seq.toList purposes @ owed
      Unseen =
        [ for KeyValue(id, state) in known.States do
              if state.IsInSight && region.Places.Contains id then
                  world.Locations[id].Name ] }

/// The map after `pages`; `world` is the world after them.
let ofPages (pages: Page list) (world: World) : Chart =
    let known = knownAfter pages world
    let sheets = laid pages known
    let standing = spots sheets
    let stays = stays pages
    let region id = World.regionOf id world

    // Only the sheets that hold something they know, numbered from 1: a map may be laid out before anybody has seen it.
    let shown =
        known.States.Keys
        |> Seq.choose (standing.TryFind >> Option.map fst)
        |> Seq.distinct
        |> Seq.sort
        |> Seq.mapi (fun index number -> number, index + 1)
        |> Map.ofSeq

    let away from toward =
        match region from, region toward with
        | Some here, Some there when here <> there -> Some(here, there)
        | _ -> None

    let roads: Road.Known =
        { Been = known.Visited
          Unknown = known.Seen.Unknown
          Used = known.Seen.Used }

    let leafFor id =
        away world.PartyLocation id
        // A stop on the way there is not there yet, and whoever stands at one has read the leaf.
        |> Option.filter (fun (_, there) ->
            not (World.isRoadside world world.PartyLocation)
            && known.Visited
               |> Set.exists (fun place -> there.Places.Contains place && not (World.isRoadside world place))
               |> not)
        |> Option.map (fun (here, there) -> leaf pages known world here (id, there))

    { Places =
        [ for KeyValue(id, state) in known.States do
              let location = world.Locations[id]

              let maySetOut = (Travel.maySetOut known.Seen known.Visited id).IsOk

              { Id = id
                Name = location.Name
                State = state
                Here = id = world.PartyLocation
                Kind = if state.IsVisited || told pages location.Name then world.Kinds.TryFind id else None
                Spot = standing.TryFind id |> Option.map (fun (number, spot) -> shown[number], spot)
                Description = if state.IsVisited then location.Description else ""
                Ways =
                  waysFrom known.Seen known.Visited id |> List.filter (fun way -> not (World.isRoadside world way.To))
                Pages = stays.TryFind id |> Option.defaultValue []
                MaySetOut = maySetOut
                FarOff = if told pages location.Name then Road.farOff roads world id else None
                Leaf = if maySetOut then leafFor id else None } ]
      Roads =
        Map.toList (bends sheets)
        |> List.filter (fun ((one, other), _) -> known.States.ContainsKey one && known.States.ContainsKey other)
      Party =
        let beside place =
            standing.TryFind place
            |> Option.bind (fun (number, _) ->
                Layout.standing (letters known sheets) sheets[number] place |> Option.map (fun spot -> number, spot))

        let at =
            beside world.PartyLocation
            |> Option.orElseWith (fun () ->
                // Stopped by the road (#348): half way along it, or where it began if no sheet draws it.
                world.Stops
                |> List.tryFindBack (fun stop -> stop.Place = world.PartyLocation)
                |> Option.bind (fun stop ->
                    sheets
                    |> Map.toList
                    |> List.tryPick (fun (number, sheet) ->
                        Layout.halfway sheet stop.From stop.Next |> Option.map (fun spot -> number, spot))
                    |> Option.orElseWith (fun () -> beside stop.From)))

        at
        |> Option.bind (fun (number, spot) -> shown.TryFind number |> Option.map (fun number -> number, spot))
      Regions =
        sheets
        |> Map.toSeq
        |> Seq.choose (fun (number, sheet) ->
            // Its name is known with the road there, and not by a place only heard of.
            sheet.Spots.Keys
            |> Seq.filter (fun id ->
                match known.States.TryFind id with
                | Some Visited
                | Some InSight -> true
                | _ -> false)
            |> Seq.tryPick region
            |> Option.map (fun region -> shown[number], region.Name))
        |> Map.ofSeq
      Leaving =
        [ for from in known.Visited do
              for way in waysFrom known.Seen known.Visited from do
                  match away from way.To with
                  | Some(_, there) -> from, there.Name
                  | None -> () ]
        |> List.distinct }
