/// Travel between places (#348, docs/design/travel.md): what the party may set out for, how long the road takes, what
/// stops them on the way, and the rides on offer. A journey is the events of one page: code picks the way, passes the
/// time and rolls; the model only tells it. Pure.
module RPGGen.Core.Road

open RPGGen.Core.Clock

// ---------- What the party knows ----------

/// What the log says of the party's travels.
type Known =
    {
        Been: Set<LocationId>
        /// The ways they have gone, both directions: a hidden way they used stays open to them.
        Used: Set<LocationId * LocationId>
    }

let known (pages: Page list) =
    let events = pages |> List.collect Evolve.pageEvents

    { Been = Evolve.visited events
      Used = PlayersView.usedWays events }

/// The tag of a place made by a stop: a spot beside a road, not a place on the map.
let private roadside = "roadside"

let isRoadside (world: World) (place: LocationId) =
    world.Locations.TryFind place |> Option.exists _.Tags.Contains(roadside)

// ---------- Ways and how long they take ----------

let private measure (world: World) (one: LocationId) (other: LocationId) =
    world.Ways |> List.tryFind (fun way -> way.Joins one other)

/// The march over one way at the SRD's normal pace. One nobody has measured is a short walk.
let private minutesOf (world: World) (one: LocationId, other: LocationId) =
    match measure world one other with
    | Some way -> way.Miles * Srd.minutesPerMile Pace.Normal way.Terrain
    | None -> 10

/// The ways of a path that starts at `from`.
let private steps (from: LocationId) (path: LocationId list) = List.pairwise (from :: path)

/// The march over a path from where the party is, without the nights.
let private march (world: World) (path: LocationId list) =
    steps world.PartyLocation path |> List.sumBy (minutesOf world)

/// The length a page gives to the way it was the first to walk: its time is a journey (`TimePassed.Travel`, the
/// Resolver's own pick), and the party made one move, along one way. `world`: before the page; `events`: the page's.
let measured (world: World) (time: TimePassed) (events: Event list) : Event list =
    let moves =
        events
        |> List.choose (function
            | PartyMoved(toward, _) -> Some toward
            | _ -> None)

    let joined (toward: LocationId) =
        (Evolve.fold world events).Locations.TryFind world.PartyLocation
        |> Option.exists (_.Exits >> List.exists (fun exit -> exit.To = toward))

    match time, moves with
    | Travel(miles, _, terrain), [ toward ] when
        miles > 0 && joined toward && (measure world world.PartyLocation toward).IsNone
        ->
        [ WayMeasured
              { One = world.PartyLocation
                Other = toward
                Miles = min 1000 miles
                Terrain = terrain } ]
    | _ -> []

// ---------- What they may set out for ----------

/// A journey: the way there, place by place. `Goal` is what they set out for; the path ends short of it at the first
/// place they have not been to.
type Journey =
    { Goal: LocationId
      Path: LocationId list }

/// The shortest way by time from the party's place, over ways that are open to them and, in between, places that
/// `through` allows. `reached`: how to get to each place at the edge, the way there last step first.
[<TailCall>]
let rec private search
    (world: World)
    (known: Known)
    (through: LocationId -> bool)
    (goal: LocationId)
    (settled: Set<LocationId>)
    (reached: Map<LocationId, int * LocationId list>)
    =
    if reached.IsEmpty then
        None
    else
        let here, (minutes, back) =
            reached |> Map.toSeq |> Seq.minBy (fun (_, (minutes, back)) -> minutes, back.Length)

        if here = goal then
            Some(List.rev back)
        else
            let settled = settled.Add here

            let onward =
                if here <> world.PartyLocation && (isRoadside world here || not (through here)) then
                    []
                else
                    world.Locations.TryFind here
                    |> Option.map _.Exits
                    |> Option.defaultValue []
                    |> List.filter (fun exit ->
                        not (settled.Contains exit.To)
                        && not (exit.Tags.Contains "locked")
                        && (not (exit.Tags.Contains "hidden") || known.Used.Contains(here, exit.To)))
                    |> List.map (fun exit -> exit.To, (minutes + minutesOf world (here, exit.To), exit.To :: back))

            let reached =
                onward
                |> List.fold
                    (fun (reached: Map<_, _>) (place, found) ->
                        match reached.TryFind place with
                        | Some earlier when fst earlier <= fst found -> reached
                        | _ -> reached.Add(place, found))
                    (reached.Remove here)

            search world known through goal settled reached

let private route (world: World) (known: Known) through goal =
    search world known through goal Set.empty (Map [ world.PartyLocation, (0, []) ])

/// The journey to a place: over places they have been to if there is such a way, else over the whole map. To a place
/// they have been to they go all the way (a ride may have taken them past places they never saw). To any other, as far
/// as the first place on the way they have not been to. None: a fight is on, they are there, or no way that they could
/// find leads there.
let journey (known: Known) (world: World) (goal: LocationId) : Journey option =
    if world.Combat.IsSome || goal = world.PartyLocation then
        None
    else
        route world known known.Been.Contains goal
        |> Option.orElseWith (fun () -> route world known (fun _ -> true) goal)
        |> Option.map (fun path ->
            let path =
                if known.Been.Contains goal then
                    path
                else
                    match path |> List.tryFindIndex (known.Been.Contains >> not) with
                    | Some first -> List.truncate (first + 1) path
                    | None -> path

            { Goal = goal; Path = path })

/// Where a party that was stopped on the way was going: what "we go on" means. None anywhere else.
let goal (world: World) =
    world.Stops
    |> List.tryLast
    |> Option.filter (fun stop -> stop.Place = world.PartyLocation)
    |> Option.map _.Goal

// ---------- Time on the road ----------

/// A day's march, in minutes.
let private day = Srd.marchingHoursPerDay * 60

/// The nights within a march of so many minutes: one after each full day that it goes on past.
let private nights (marching: int) = if marching = 0 then 0 else (marching - 1) / day

/// The events of the time a march takes. After each eight hours the party camps: an evening, a long rest (or only the
/// night, if the last long rest was too lately) and a morning, so a journey takes as long as `Srd.travelMinutes` says.
let private pass (rng: Rng) (world: World) (marching: int) : Event list =
    let add (world: World, events) (make: World -> Event list) =
        let made = make world
        Evolve.fold world made, events @ made

    let minutes count world = advanceTime world count

    let night world =
        match Rest.restRefusal world LongRest with
        | None -> Rest.rest rng world LongRest
        | Some _ -> advanceTime world (8 * 60)

    let camps =
        [ for _ in 1 .. nights marching do
              minutes day
              minutes (4 * 60)
              night
              minutes (4 * 60) ]

    camps @ [ minutes (marching - nights marching * day) ] |> List.fold add (world, []) |> snd

// ---------- What stops them ----------

/// A march shorter than this is a stroll: nothing stops it.
let private stroll = 30

let private halfDay = day / 2

/// How long the road stays quiet after a stop: going on, turning back and coming home are not stopped.
let private quietMinutes = 24 * 60

/// The foes a road may have, with a look for each: they fit any world that has roads.
let private foes =
    [ "wolf", Pronouns.It, "a lean grey wolf", [ "Grey Wolf"; "Scarred Wolf"; "Young Wolf" ]
      "bandit",
      Pronouns.They,
      "a road robber in patched leather, a cloth over the lower face",
      [ "Tall Bandit"; "Scarred Bandit"; "Young Bandit" ] ]

/// The foes that a threat puts at a roadside, by #286's limits for a party that is warned; none when none is fair.
let private threat (rng: Rng) (difficulty: StoryDifficulty option) (world: World) =
    let limit = Dangers.limit world

    let most =
        match difficulty with
        | Some StoryDifficulty.Gentle -> 1
        | Some StoryDifficulty.Normal -> 2
        | Some StoryDifficulty.Hard
        | None -> 3

    let fair =
        foes
        |> List.choose (fun (key, pronouns, look, names) ->
            Srd.tryStatBlock key
            |> Option.map (fun block -> min most (limit / block.Xp))
            |> Option.filter (fun count -> count > 0)
            |> Option.map (fun count ->
                [ for name in List.truncate count names ->
                      { Name = name
                        Pronouns = Some pronouns
                        Concept = look
                        Visual = look
                        Description = look
                        StatBlock = Some key
                        Attitude = Hostile
                        Place = Place "here"
                        Carrying = [] } ]))

    if fair.IsEmpty then [] else fair[rng.Next fair.Length - 1]

let private hostileAt (world: World) (place: LocationId) = not (Encounter.foesAt world place).IsEmpty

/// The roadside that a road already has.
let private spotOn (world: World) (from: LocationId, next: LocationId) =
    world.Stops
    |> List.tryFind (fun stop -> (stop.From, stop.Next) = (from, next) || (stop.From, stop.Next) = (next, from))
    |> Option.map _.Place

/// Every kind of stop with its weight on this road, the impossible ones at 0. `mayThreaten`: #286 would let a danger begin.
let private weights
    (difficulty: StoryDifficulty option)
    (world: World)
    (mayThreaten: bool)
    (from: LocationId, next: LocationId)
    (rough: bool)
    =
    let safe place = world.Judged.TryFind place = Some true

    // The other kinds count double, so that Gentle can halve the threat's share and Hard add half.
    let danger =
        let byDifficulty =
            match difficulty with
            | Some StoryDifficulty.Gentle -> 1
            | Some StoryDifficulty.Normal -> 2
            | Some StoryDifficulty.Hard
            | None -> 3

        if not mayThreaten || (safe from && safe next) then 0
        elif hostileAt world from || hostileAt world next then 2 * byDifficulty
        else byDifficulty

    let isNew = (spotOn world (from, next)).IsNone
    let on open' rough' = if rough then rough' else open'

    [ RoadKind.Traveller, 2 * on 6 3
      RoadKind.News None, 2 * on 4 2
      RoadKind.Need, 2 * 3
      RoadKind.Sight, (if isNew then 2 * on 3 5 else 0)
      RoadKind.Find, (if isNew then 2 * on 2 3 else 0)
      RoadKind.Weather, 2 * on 2 3
      RoadKind.Threat, danger * on 2 3 ]
    |> List.filter (fun (kind, _) ->
        match List.tryLast world.Stops |> Option.map _.Kind, kind with
        | Some(RoadKind.News _), RoadKind.News _ -> false
        | last, kind -> last <> Some kind)

/// One of a weighted list.
let private pick (rng: Rng) (weighted: ('a * int) list) =
    let rolled = rng.Next(weighted |> List.sumBy snd)

    weighted
    |> List.scan (fun (_, total) (one, weight) -> Some one, total + weight) (None, 0)
    |> List.find (fun (one, total) -> one.IsSome && total >= rolled)
    |> fst
    |> Option.get

let private skies = [ "heavy rain"; "thick fog"; "a hard wind"; "a clear sky" ]

/// Where a march is stopped: the road, the minutes marched when they come to the spot, and the miles to it from the
/// road's `One`.
type private Hit =
    { Road: LocationId * LocationId
      Way: Way
      Marched: int
      Mile: int }

/// The minute of the march at which each way of the path begins.
let private starts (world: World) (path: LocationId list) =
    let ways = steps world.PartyLocation path
    List.zip ways (ways |> List.scan (fun total way -> total + minutesOf world way) 0 |> List.truncate ways.Length)

/// The road at this minute of the march and the spot on it: the one it has, else near that minute. None on a way too
/// short to have one between its ends, or one that is itself part of a road (from a roadside to an end).
let private hitAt (world: World) (path: LocationId list) (minute: int) =
    let (from, next), start = starts world path |> List.findBack (fun (_, start) -> start < minute)

    match measure world from next with
    | Some way when way.Miles >= 2 && not (isRoadside world from || isRoadside world next) ->
        let pace = Srd.minutesPerMile Pace.Normal way.Terrain

        let gone =
            match spotOn world (from, next) |> Option.bind (measure world from) with
            | Some known -> known.Miles
            | None -> (minute - start) / pace |> max 1 |> min (way.Miles - 1)

        Some
            { Road = from, next
              Way = way
              Marched = start + gone * pace
              Mile = if way.One = from then gone else way.Miles - gone }
    | _ -> None

/// The first check that comes up, over the half days of the march: a d20 of 18 or more, 17 on rough land, one lower again
/// where an enemy stands at an end of the road. Quiet for a day after the last stop, on a short trip over the road that
/// had it, and with a hero down.
let private stopped (rng: Rng) (world: World) (path: LocationId list) =
    let marching = march world path
    let last = List.tryLast world.Stops

    let sameShortTrip =
        marching <= halfDay
        && last
           |> Option.exists (fun stop ->
               steps world.PartyLocation path
               |> List.exists (fun way -> way = (stop.From, stop.Next) || way = (stop.Next, stop.From)))

    let heroDown =
        world.Party
        |> List.exists (fun id -> world.Characters.TryFind id |> Option.exists (fun hero -> hero.Life = Down))

    let quiet (hit: Hit) =
        let at = World.minutes world.Clock + hit.Marched + nights hit.Marched * (24 * 60 - day)
        last |> Option.exists (fun stop -> at - World.minutes stop.At < quietMinutes)

    if marching < stroll || sameShortTrip || heroDown then
        None
    else
        // Every check draws its two dice, so that one check never moves another's.
        [ for half in 0 .. (marching - 1) / halfDay ->
              rng.Next 20, half * halfDay + rng.Next(min halfDay (marching - half * halfDay)) ]
        |> List.tryPick (fun (rolled, minute) ->
            hitAt world path minute
            |> Option.filter (fun hit ->
                let from, next = hit.Road

                let needed =
                    18
                    - (if hit.Way.Terrain = Terrain.Rough then 1 else 0)
                    - (if hostileAt world from || hostileAt world next then 1 else 0)

                rolled >= needed && not (quiet hit)))

/// The roadside of a road: the one it has, or a new one with a way to each end.
let private spot (world: World) (hit: Hit) : LocationId * Event list =
    match spotOn world hit.Road with
    | Some place -> place, []
    | None ->
        let way = hit.Way
        let nameOf id = world.Locations[id].Name
        let name = $"Roadside between {nameOf way.One} and {nameOf way.Other}"
        let place = LocationId(Slug.unique (World.idTaken world) (Slug.ofName name))

        let land =
            match way.Terrain with
            | Terrain.Open -> "a road through open country"
            | Terrain.Rough -> "a narrow road through rough country"

        let exit toward label =
            { To = toward
              Label = label
              Tags = Set.empty }

        let leg toward miles =
            [ ExitAdded(place, exit toward $"the road to {nameOf toward}")
              ExitAdded(
                  toward,
                  exit place $"the spot on the road to {nameOf (if toward = way.One then way.Other else way.One)}"
              )
              WayMeasured
                  { One = place
                    Other = toward
                    Miles = miles
                    Terrain = way.Terrain } ]

        place,
        [ LocationCreated
              { Id = place
                Name = name
                Description = land
                Visual = land
                Exits = []
                Tags = Set.singleton roadside }
          yield! leg way.One hit.Mile
          yield! leg way.Other (way.Miles - hit.Mile)
          PlaceJudged(place, false)
          HubJudged(place, false) ]

/// Places that somebody on the road may speak of or drive to: not visited, at the end of a road (one with miles: not a
/// room or a yard), and a way they could find leads there. Not where the act's turning point happens: the party finds that by itself.
let private unseen (known: Known) (world: World) =
    let turning =
        world.Arc
        |> Option.bind (fun arc ->
            StoryArc.current arc
            |> Option.bind (fun act -> StoryArc.turnOf act.Number arc)
            |> Option.map (fun beat ->
                beat.Needs @ (beat.Routes |> List.choose _.Via) |> List.choose (fun key -> StoryArc.tryCast key arc)))
        |> Option.defaultValue []
        |> List.choose StoryArc.entityOf

    world.Locations.Keys
    |> Seq.filter (fun place ->
        not (known.Been.Contains place)
        && not (isRoadside world place)
        && world.Ways |> List.exists (fun way -> way.One = place || way.Other = place)
        && not (List.contains (Location place) turning)
        && (route world known (fun _ -> true) place).IsSome)
    |> Seq.toList

/// A page's journey: its time, and the party where it ends, or stopped on the way at a roadside with what stopped them.
let travel
    (rng: Rng)
    (difficulty: StoryDifficulty option)
    (pages: Page list)
    (world: World)
    (journey: Journey)
    : Event list =
    let known = known pages

    let stop (hit: Hit) =
        let place, made = spot world hit
        let marched = pass rng world hit.Marched
        let there = Evolve.fold world (marched @ made @ [ PartyMoved(place, world.Party) ])
        let waiting = Encounter.foesAt there place
        let brought = if waiting.IsEmpty then threat rng difficulty there else []
        let mayThreaten = Dangers.mayBegin pages there && not (waiting.IsEmpty && brought.IsEmpty)

        let kinds =
            weights difficulty world mayThreaten hit.Road (hit.Way.Terrain = Terrain.Rough)
            |> List.filter (fun (kind, weight) -> weight > 0 && (waiting.IsEmpty || kind = RoadKind.Threat))

        if kinds.IsEmpty then
            None
        else
            let kind, extras =
                match pick rng kinds with
                | RoadKind.News _ ->
                    match unseen known world with
                    | [] -> RoadKind.News None, []
                    | places -> RoadKind.News(Some places[rng.Next places.Length - 1]), []
                | RoadKind.Weather ->
                    let others = skies |> List.filter ((<>) world.Weather)
                    RoadKind.Weather, [ WeatherSet others[rng.Next others.Length - 1] ]
                | RoadKind.Threat ->
                    RoadKind.Threat,
                    brought
                    |> List.fold
                        (fun (there, events) foe ->
                            let id = CharacterId(Slug.unique (World.idTaken there) (Slug.ofName foe.Name))
                            let made = Decide.newNpc there foe place id
                            Evolve.fold there made, events @ made)
                        (there, [])
                    |> snd
                | kind -> kind, []

            let from, next = hit.Road

            Some(
                marched
                @ made
                @ [ PartyMoved(place, world.Party)
                    RoadStopped
                        { Place = place
                          From = from
                          Next = next
                          Kind = kind
                          Goal = journey.Goal
                          At = there.Clock } ]
                @ extras
            )

    stopped rng world journey.Path
    |> Option.bind stop
    |> Option.defaultWith (fun () ->
        pass rng world (march world journey.Path) @ [ PartyMoved(List.last journey.Path, world.Party) ])

// ---------- Rides ----------

/// A ride for the page after the last of `pages`, when that one brought the party to a place with work on offer (one time
/// in four) or a traveller stopped them there (one in two): to a place they have not been to, at least a short march
/// off. Half the time to one of `waiting`, the places where something waits that the party may miss, if it can be.
let ride (rng: Rng) (pages: Page list) (waiting: Set<LocationId>) (world: World) : Event list =
    let known = known pages
    let came = List.tryLast pages |> Option.exists (_.Events >> List.exists _.IsPartyMoved)

    let metTraveller =
        world.Stops
        |> List.tryLast
        |> Option.exists (fun stop -> stop.Place = world.PartyLocation && stop.Kind = RoadKind.Traveller)

    let oneIn =
        if metTraveller then Some 2
        elif world.Hubs.TryFind world.PartyLocation = Some true then Some 4
        else None

    match oneIn with
    | Some sides when came && world.Combat.IsNone && rng.Next sides = 1 ->
        let offers =
            unseen known world
            |> List.choose (fun place ->
                route world known (fun _ -> true) place |> Option.map (fun path -> place, path))
            |> List.filter (fun (_, path) -> march world path >= stroll)

        let special = offers |> List.filter (fun (place, _) -> waiting.Contains place)
        let from = if not special.IsEmpty && rng.Next 2 = 1 then special else offers

        match from with
        | [] -> []
        | from ->
            let place, path = from[rng.Next from.Length - 1]

            let miles =
                steps world.PartyLocation path
                |> List.sumBy (fun (one, other) ->
                    measure world one other |> Option.map _.Miles |> Option.defaultValue 0)

            // SRD 5.2.1: a coach between towns costs 3 copper a mile. In whole gold, for the whole party.
            [ RideOffered
                  { Toward = place
                    Gold = max 1 ((miles * 3 + 99) / 100) } ]
    | _ -> []

/// The party takes the ride on offer: the whole way in one page, with nothing to stop it. `payer`: who pays, or None when
/// they lend a hand with the load. Error: there is no ride, or the payer cannot pay.
let board (rng: Rng) (pages: Page list) (world: World) (payer: CharacterId option) : Result<Event list, string> =
    match world.Ride with
    | None -> Error "nobody here offers a ride"
    | Some _ when world.Combat.IsSome -> Error "a fight is on"
    | Some ride ->
        let price = ride.Gold * 100

        let canPay =
            payer
            |> Option.forall (fun id ->
                List.contains id world.Party
                && world.Characters.TryFind id |> Option.exists (fun one -> one.Gold >= price))

        match route world (known pages) (fun _ -> true) ride.Toward with
        | _ when not canPay -> Error $"the ride costs {ride.Gold} gold"
        | None -> Error "no road leads there now"
        | Some path ->
            Ok(
                (payer |> Option.map (fun id -> GoldChanged(id, -price)) |> Option.toList)
                @ pass rng world (march world path)
                @ [ PartyMoved(ride.Toward, world.Party) ]
            )
