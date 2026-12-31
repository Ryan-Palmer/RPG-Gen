/// Travel between places (#348, docs/design/travel.md): what the party may set out for, how long the road takes, what
/// stops them on the way, and the rides on offer. A journey is the events of one page: code picks the way, passes the
/// time and rolls; the model only tells it. Pure.
module RPGGen.Core.Road

open System
open System.Text.RegularExpressions
open RPGGen.Core.Clock
open RPGGen.Core.Tables
open RPGGen.Core.Tables.Rows

// ---------- The odds, for play to tune ----------

/// A half day of the march is stopped by a d20 of this or more: 15% for a trip of up to half a day, 28% for a day.
let private stopsAt = 18

/// Rough land, and an enemy at an end of the road, each lower it by this.
let private worse = 1

/// A march shorter than this is a stroll: nothing stops it, and nobody camps before it.
let private stroll = 30

/// The most miles of a short walk (`Stretch.Walk`), within a town or up to a cave, and the minutes they take.
let private shortWalk = 3

let private shortWalkMinutes = shortWalk * Srd.minutesPerMile Pace.Normal Terrain.Open

/// How long the road stays quiet after a stop: going on, turning back and coming home are not stopped.
let private quietMinutes = 24 * 60

/// How long people met on the road stay there, if the party goes on: a broken cart does not wait a month. A day, and the
/// ten hours at most that a party sleeps on until morning (`Rest.sleepOf`): an early camp loses them nobody.
let private patience = (24 + 10) * 60

/// A ride is offered one time in so many: on coming to a place with work on offer, and by a traveller on the road.
let private rideAtHub = 4
let private rideFromTraveller = 2

// ---------- What the party knows ----------

/// What the log says of the party's travels.
type Known =
    {
        Been: Set<LocationId>
        /// Places the players do not know of (PlayersView): never named, offered or gone past.
        Unknown: Set<LocationId>
        /// The ways they have gone, both directions: a hidden way they used stays open to them.
        Used: Set<LocationId * LocationId>
    }

/// `world`: after `pages`.
let known (pages: Page list) (world: World) =
    let seen = PlayersView.seen pages "" world

    { Been = pages |> List.collect Evolve.pageEvents |> Evolve.visited
      Unknown = seen.Unknown
      Used = seen.Used }

/// `known` for the map's button: the map may show a goal that no page has named (PlayersView.seenOnMap).
let private knownTo (goal: LocationId) (pages: Page list) (world: World) =
    let known = known pages world

    { known with
        Unknown = known.Unknown.Remove goal }

// ---------- Ways and how long they take ----------

let private measure (world: World) (one: LocationId) (other: LocationId) =
    world.Ways |> List.tryFind (fun way -> way.Joins one other)

/// The march over a measured way, without the nights.
let lengthOf (way: Way) = way.Miles * Srd.minutesPerMile Pace.Normal way.Terrain

/// The march over one way at the SRD's normal pace. One nobody has measured is a short walk.
let private minutesOf (world: World) (one: LocationId, other: LocationId) =
    match measure world one other with
    | Some way -> lengthOf way
    | None -> 10

/// Every place that short walks alone lead to from here, and here itself: a town with its inns and yards.
let townOf (world: World) (from: LocationId) : Set<LocationId> =
    let next place =
        world.Locations.TryFind place
        |> Option.map _.Exits
        |> Option.defaultValue []
        |> List.map _.To
        |> List.filter (fun other -> minutesOf world (place, other) <= shortWalkMinutes)

    let rec reach (known: Set<LocationId>) (edge: LocationId list) =
        match edge |> List.collect next |> List.distinct |> List.filter (known.Contains >> not) with
        | [] -> known
        | found -> reach (Set.union known (Set.ofList found)) found

    reach (Set.singleton from) [ from ]

/// The ways of a path that starts at `from`.
let private steps (from: LocationId) (path: LocationId list) = List.pairwise (from :: path)

/// The march over a path from where the party is, without the nights.
let private march (world: World) (path: LocationId list) =
    steps world.PartyLocation path |> List.sumBy (minutesOf world)

/// Is the march a journey: half an hour or more, over a road and not only over short walks? A piece of a road, which a
/// stop cut in two, is still the road.
let private isJourney (world: World) (path: LocationId list) =
    march world path >= stroll
    && steps world.PartyLocation path
       |> List.exists (fun way -> World.isCutRoad world way || minutesOf world way > shortWalkMinutes)

/// The length a page gives to the way it was the first to walk: its time is a journey (`TimePassed.Travel`, the
/// Resolver's own pick), and the party made one move, along one way. Not a way that they have walked before in less than half an
/// hour: the page then tells of some other going. `pages`: before the page; `events`: the page's.
let measured (pages: Page list) (time: TimePassed) (events: Event list) : Event list =
    let world = Evolve.ofPages pages

    let moves =
        events
        |> List.choose (function
            | PartyMoved(toward, _) -> Some toward
            | _ -> None)

    let joined (toward: LocationId) =
        (Evolve.fold world events).Locations.TryFind world.PartyLocation
        |> Option.exists (_.Exits >> List.exists (fun exit -> exit.To = toward))

    let isKnownShort (toward: LocationId) =
        pages
        |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        // The story begins where it does: nobody walked there.
        |> List.skip 1
        |> List.pairwise
        |> List.exists (fun (was, after) ->
            Set.ofList [ was.PartyLocation; after.PartyLocation ] = Set.ofList [ world.PartyLocation; toward ]
            && World.minutes after.Clock - World.minutes was.Clock < stroll)

    match time, moves with
    | Travel(miles, _, terrain), [ toward ] when
        miles > 0
        && joined toward
        && (measure world world.PartyLocation toward).IsNone
        && not (isKnownShort toward)
        ->
        [ WayMeasured
              { One = world.PartyLocation
                Other = toward
                Miles = min 1000 miles
                Terrain = terrain } ]
    | _ -> []

/// The ways a page made that have no length yet, one end first, each once with its label. The road's own two parts
/// at a roadside have one.
let newWays (before: World) (after: World) : (LocationId * Exit) list =
    let joined (world: World) (one, other) =
        let leads from toward =
            world.Locations.TryFind from
            |> Option.exists (_.Exits >> List.exists (fun exit -> exit.To = toward))

        leads one other || leads other one

    [ for location in after.Locations.Values do
          for exit in location.Exits do
              if
                  exit.To <> location.Id
                  && after.Locations.ContainsKey exit.To
                  && (measure after location.Id exit.To).IsNone
                  && not (joined before (location.Id, exit.To))
              then
                  location.Id, exit ]
    |> List.distinctBy (fun (from, exit) -> Set.ofList [ from; exit.To ])

// ---------- What the questions say (section 13) ----------

/// How long a new way is, as the question answers it.
[<RequireQualifiedAccess>]
type Stretch =
    | Steps
    | Walk
    | Road
    | Days

let private stretches =
    [ "STEPS", Stretch.Steps; "WALK", Stretch.Walk; "ROAD", Stretch.Road; "DAYS", Stretch.Days ]

let stretchWords = List.map fst stretches

/// Do a job's words say that its place is far: "two days' ride from here", "ten miles off"? Not "a mile longer".
let tellsFar (words: string) =
    System.Text.RegularExpressions.Regex.IsMatch(
        words,
        @"\b(?:miles|leagues|hours|days|day|hour|mile|league|week)(?:['’]s?)? (?:of )?(?:away|off|on foot|walk|march|ride|journey|from|out|down|up)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
    )

/// The answer with the most odds over all the orders; a few steps if there are none.
let stretch (odds: Map<string, float> option list) =
    match Odds.sharesInEveryOrder stretchWords odds with
    | Some orders -> stretches |> List.maxBy (fun (word, _) -> orders |> List.sumBy (fun order -> order word)) |> snd
    | None -> Stretch.Steps

/// Rough land, by the most odds over both orders.
let land (odds: Map<string, float> option list) =
    match Odds.sharesInEveryOrder [ "YES"; "NO" ] odds with
    | Some orders when orders |> List.sumBy (fun order -> order "YES") > float orders.Length / 2.0 -> Terrain.Rough
    | _ -> Terrain.Open

/// The miles of a new way: code rolls them. None: a short walk.
let miles (rng: Rng) (stretch: Stretch) =
    match stretch with
    | Stretch.Steps -> None
    | Stretch.Walk -> Some(rng.Next 3)
    | Stretch.Road -> Some(2 + rng.Next 4 + rng.Next 4)
    | Stretch.Days -> Some(20 + rng.Next 12 + rng.Next 12)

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
                if here <> world.PartyLocation && (not (through here)) then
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

/// The lengths of the ways that a page made (`newWays`), each at least half as long as the road that already joins its
/// ends (#458), so that no page turns a march of days into one of hours. A road of `shortWalk` or less has any short cut.
/// The ways are taken one after another, so that two of them through a new place are no short cut either. `after` and
/// `lengths`: the world without the lengths, and the lengths as they were asked; a few steps have none.
let noShortCuts (before: World) (after: World) (lengths: Event list) : Event list =
    let made = newWays before after |> List.map (fun (from, exit) -> from, exit.To)
    let asked = Evolve.fold after lengths

    // What is not taken yet joins nothing.
    let without (ways: (LocationId * LocationId) list) =
        let gone (from, toward) = List.contains (from, toward) ways || List.contains (toward, from) ways

        { after with
            Locations =
                after.Locations
                |> Map.map (fun from location ->
                    { location with
                        Exits = location.Exits |> List.filter (fun exit -> not (gone (from, exit.To))) }) }

    let anywhere =
        { Been = Set.empty
          Unknown = Set.empty
          Used = Set.empty }

    made
    |> List.indexed
    |> List.fold
        (fun taken (index, (from, toward)) ->
            let world =
                { Evolve.fold (without (List.skip index made)) taken with
                    PartyLocation = from }

            let road =
                route world anywhere (fun _ -> true) toward
                |> Option.map (
                    steps from
                    >> List.sumBy (fun (one, other) ->
                        measure world one other |> Option.map _.Miles |> Option.defaultValue 0)
                )
                |> Option.defaultValue 0

            let way = measure asked from toward
            let miles = way |> Option.map _.Miles |> Option.defaultValue 0
            let least = if road <= shortWalk then 0 else (road + 1) / 2

            match way with
            | _ when miles < least ->
                taken
                @ [ WayMeasured
                        { One = from
                          Other = toward
                          Miles = least
                          Terrain = way |> Option.map _.Terrain |> Option.defaultValue Terrain.Open } ]
            | Some way -> taken @ [ WayMeasured way ]
            | None -> taken)
        []

/// Over places the players know of, and no others.
let private throughKnown (known: Known) (place: LocationId) = not (known.Unknown.Contains place)

/// The journey to a place: over places they have been to if there is such a way, else over places they know of, else over
/// any. To a place they have been to they go all the way (a ride may have taken them past places they never saw). To any
/// other, as far as the first place on the way they have not been to. A place the players do not know of ends either: they
/// come upon it. None: a fight is on, they are there, they do not know of it, or no way that they could find leads there.
let journey (known: Known) (world: World) (goal: LocationId) : Journey option =
    if world.Combat.IsSome || goal = world.PartyLocation || known.Unknown.Contains goal then
        None
    else
        let halts place =
            not (known.Been.Contains place) && (not (known.Been.Contains goal) || known.Unknown.Contains place)

        [ known.Been.Contains; throughKnown known; (fun _ -> true) ]
        |> List.tryPick (fun through -> route world known through goal)
        |> Option.map (fun path ->
            { Goal = goal
              Path =
                match path |> List.tryFindIndex halts with
                | Some first -> List.truncate (first + 1) path
                | None -> path })

/// How long the march is, in minutes, without the nights.
let marching (world: World) (journey: Journey) = march world journey.Path

// ---------- Who waits by the road ----------

let private landscape (way: Way) =
    match way.Terrain with
    | Terrain.Open -> "a road through open country"
    | Terrain.Rough -> "a narrow road through rough country"

/// Whoever the party met at a roadside goes on along the road when it is `patience` since the party was stopped there: not foes, not the
/// story's own people, nor anyone who still owes them something or was told to wait (#604). What lies there stays. The place looks as it did before.
let private movedOn (world: World) : Event list =
    let waits (character: Character) =
        character.Attitude = Hostile
        || Escorted.isWaiting world character
        || not (Sheet.canAct character)
        || Dangers.isCast world character.Id
        || Promises.opened world |> List.exists (fun promise -> promise.From = character.Id)

    let stale (stop: RoadStop) =
        stop.Place <> world.PartyLocation && World.minutes world.Clock - World.minutes stop.At > patience

    [ for _, stops in world.Stops |> List.groupBy _.Place do
          let stop = List.last stops

          if stale stop then
              for character in world.Characters.Values do
                  if character.Location = stop.Place && not (waits character) then
                      CharacterMoved(character.Id, stop.Next)

              match measure world stop.Place stop.Next with
              | Some way when world.Locations[stop.Place].Description <> landscape way ->
                  DescriptionUpdated(Location stop.Place, landscape way)
              | _ -> () ]

// ---------- Time on the road ----------

/// A day's march, in minutes.
let private day = Srd.marchingHoursPerDay * 60

/// How long a march is, as people say it. `minutes`: without the nights.
let onFoot (minutes: int) =
    match (minutes + day - 1) / day with
    | 0
    | 1 when minutes < 90 -> "about an hour on foot"
    | 1 when minutes <= day * 2 / 3 -> "a few hours on foot"
    | 1 -> "most of a day on foot"
    | 2 -> "two days on foot"
    | 3 -> "three days on foot"
    | 4 -> "four days on foot"
    | days -> $"{days} days on foot"

/// May something stop a march on this way: it has a spot between its ends, and is not itself part of a road (from a roadside
/// to an end).
let private hasSpot (world: World) (from: LocationId, next: LocationId) =
    measure world from next |> Option.exists (fun way -> way.Miles >= 2)
    && not (World.isRoadside world from || World.isRoadside world next)

/// The measured ways of the shortest walk to a place, over any way that is open. A page may take the party over several.
let measuredWays (world: World) (goal: LocationId) : Way list =
    let anywhere =
        { Been = Set.empty
          Unknown = Set.empty
          Used =
            set
                [ for location in world.Locations.Values do
                      for exit in location.Exits -> location.Id, exit.To ] }

    route world anywhere (fun _ -> true) goal
    |> Option.defaultValue []
    |> steps world.PartyLocation
    |> List.choose (fun (one, other) -> measure world one other)

/// How far a place is from the party, over places they have been to, when that is a journey, and whether something may stop
/// them on the way. That is by the ways alone, never by whether the road is quiet now, so that the players learn nothing
/// from it. None as well when the players do not know the place, or no such way leads there.
let farOff (known: Known) (world: World) (goal: LocationId) : (string * bool) option =
    if goal = world.PartyLocation || known.Unknown.Contains goal then
        None
    else
        route world known known.Been.Contains goal
        |> Option.filter (isJourney world)
        |> Option.map (fun path ->
            onFoot (march world path), steps world.PartyLocation path |> List.exists (hasSpot world))

/// When the long rest of a camp made at minute `now` is over, and when they set out again, with the last long rest over at `rested`: in the morning, so that a day on the
/// road never begins at dusk. The long rest is eight hours, after an hour at least and once the last one is far enough
/// behind; they go on when it is over, but not before seven, and after noon they wait for the next seven. The next long rest
/// counts from the end of the eight hours, as after any night (#338).
let private campEnds (rested: int option) (now: int) =
    let evening =
        rested
        |> Option.map (fun ended -> ended + Rest.longRestGap - now)
        |> Option.defaultValue 0
        |> max 60

    let slept = now + evening + 8 * 60
    let seven = slept - slept % (24 * 60) + 7 * 60

    slept,
    if slept < seven then seven
    elif slept <= seven + 5 * 60 then slept
    else seven + 24 * 60

/// The minutes of today's march so far: none once the party has lain still for eight hours. A long rest ends the day too,
/// also one that an event of the night cut short (`Evolve`).
let marchedToday (world: World) =
    match world.March with
    | Some march when World.minutes world.Clock - World.minutes march.Until < 8 * 60 -> min day march.Minutes
    | _ -> 0

/// The nights within a march of so many minutes, on a day that has `already` seen some: one after each full day that it
/// goes on past.
let private nights (already: int) (marching: int) = if marching < stroll then 0 else (already + marching - 1) / day

/// The clock after `marched` more minutes on the road, camps and all.
let private clockAt (world: World) (already: int) (marched: int) =
    let count = nights already marched
    let start = World.minutes world.Clock

    if count = 0 then
        start + marched
    else
        let first = campEnds (world.LastLongRest |> Option.map World.minutes) (start + day - already)

        let _, last =
            [ 2..count ] |> List.fold (fun (slept, woke) _ -> campEnds (Some slept) (woke + day)) first

        last + already + marched - count * day

/// The events of a march past `through`. After each eight hours the party camps until the morning (`campEnds`), and the
/// night is a long rest.
let private pass (rng: Rng) (world: World) (through: LocationId list) (marching: int) : Event list =
    let already = marchedToday world
    let count = nights already marching

    let add (world: World, events) (make: World -> Event list) =
        let made = make world
        Evolve.fold world made, events @ made

    let minutes count world = if count = 0 then [] else advanceTime world count

    let night (world: World) =
        let now = World.minutes world.Clock
        let slept, ends = campEnds (world.LastLongRest |> Option.map World.minutes) now
        let lyingDown = slept - 8 * 60
        let world, before = add (world, []) (minutes (lyingDown - now))

        // Not `Night.rest`: a night on the road is quiet, and an event of the night (#338) waits for a rest that the player
        // takes, which has a page of its own.
        match Rest.restRefusal world LongRest with
        | None ->
            before
            @ Rest.restFor (ends - lyingDown) rng world LongRest
            @ Rest.sleepBeside (Escorted.along world)
        | Some _ -> before @ advanceTime world (ends - lyingDown)

    [ for index in 1..count do
          minutes (if index = 1 then day - already else day)
          night
      minutes (if count = 0 then marching else already + marching - count * day)
      fun _ -> [ RoadTaken(through, already + marching - count * day) ]
      movedOn ]
    |> List.fold add (world, [])
    |> snd

// ---------- Who sleeps with them ----------

/// Whoever is with the party and sleeps through its long rest heals too: somebody it escorts (waiting there too), a friend, a prisoner. Not a
/// bystander, nor a foe who gave way or holds the party. Where the page ends, for "we go back to the inn and sleep" is
/// rolled where they stood. Nobody who came in the night, and nobody hurt since waking. A page that sleeps and then walks on reads the same: there it
/// heals a friend at the place they come to, and not one left at the camp. `before`: the world before the
/// page; `rest`: the events of the dice; `answer`: those of the answer; `after`: the world after them.
let sleepBeside (before: World) (rest: Event list) (answer: Event list) (after: World) : Event list =
    if not (rest |> List.exists _.IsLongRestEnded) then
        []
    else
        let along = Escorted.along after |> List.map _.Id

        let wasThere (person: Character) =
            before.Characters.TryFind person.Id
            |> Option.exists (fun was -> was.Location = person.Location || was.Location = before.PartyLocation)

        let sinceWaking = (rest |> List.skipWhile (_.IsLongRestEnded >> not)) @ answer

        let isHurt (person: Character) =
            sinceWaking
            |> List.exists (function
                | Damaged(who, _, _, _, _) -> who = person.Id
                | _ -> false)

        after.Characters.Values
        |> Seq.filter (fun person ->
            person.Location = after.PartyLocation
            // The dice healed these; whoever joins on this page they did not.
            && not (List.contains person.Id before.Party)
            && not (person.Tags.Contains "hidden")
            && (List.contains person.Id after.Party
                || person.Attitude = Friendly
                || Dangers.isHeld person
                || Escorted.isWaiting after person
                || List.contains person.Id along)
            && wasThere person
            && not (isHurt person))
        |> Seq.toList
        |> Rest.sleepBeside

// ---------- What stops them ----------

let private halfDay = day / 2

/// The foes a road may have, with a look for each: they fit any world that has roads.
let foes =
    [ "wolf", Pronouns.It, "a lean grey wolf", [ "Grey Wolf"; "Scarred Wolf"; "Young Wolf" ]
      "bandit",
      Pronouns.They,
      "a road robber in patched leather, a cloth over the lower face",
      [ "Tall Bandit"; "Scarred Bandit"; "Young Bandit" ] ]

/// Those whom the act's own danger may have on a road, with a look for each: a band's people, and what its creatures run with.
let private kin =
    foes
    @ [ "goblin-warrior",
        Pronouns.They,
        "a goblin in scraps of mail, a notched blade at the belt",
        [ "Tall Goblin"; "Scarred Goblin" ]
        "guard", Pronouns.They, "a hired guard in a dented helmet, a spear in hand", [ "Tall Guard"; "Scarred Guard" ]
        "giant-rat", Pronouns.It, "a rat as big as a dog, its fur wet and matted", [ "Lean Rat"; "Pale Rat" ]
        "zombie", Pronouns.It, "a dead man on his feet, grey and slack in the jaw", [ "Pale Corpse"; "Crooked Corpse" ]
        "skeleton",
        Pronouns.It,
        "bare bones that walk, a rusted sword in the hand",
        [ "Pale Skeleton"; "Crooked Skeleton" ] ]

/// The kind of one whom a road brought, by their look: they have names that describe them ("Grey Wolf").
let kindOf (foe: Character) =
    kin |> List.tryPick (fun (kind, _, look, _) -> if foe.Concept = look then Some kind else None)

/// The act's own danger on the road (docs/design/real-dangers.md, slice 3): two of its band by their own word ("Tall Toll-Taker"), or
/// of the beasts or the dead that it is one of. None when it is one person, or a creature that goes alone.
let private outriders (world: World) =
    Menaces.abroad world
    |> Option.bind (fun (entry, menace) ->
        let inBand = BandWords.block entry.Name entry.Role

        let key =
            match inBand, menace.Blocks with
            | Some key, _ -> Some key
            | None, ("wolf" | "dire-wolf" | "mastiff") :: _ -> Some "wolf"
            | None, ("giant-rat" | "swarm-of-rats") :: _ -> Some "giant-rat"
            | None, ("zombie" | "ghoul") :: _ -> Some "zombie"
            | None, "skeleton" :: _ -> Some "skeleton"
            | _ -> None

        kin
        |> List.tryFind (fun (kind, _, _, _) -> Some kind = key)
        |> Option.map (fun (kind, pronouns, look, names) ->
            let names =
                match inBand |> Option.bind (fun _ -> BandWords.noun entry.Name) with
                | Some noun -> [ $"Tall {noun}"; $"Scarred {noun}" ]
                | None -> List.truncate 2 names

            kind, pronouns, look, names))

/// How many foes stand at a roadside at most, and how often one is a threat, by the story's difficulty.
let private threats (difficulty: StoryDifficulty option) =
    match difficulty with
    | Some StoryDifficulty.Gentle -> 1
    | Some StoryDifficulty.Normal -> 2
    | Some StoryDifficulty.Hard
    | None -> 3

/// The foes that a threat puts at a roadside, by #286's limits for a party that is warned: the act's own danger's, if it has
/// any to send, or a road's. None when none is fair.
let threatOn (rng: Rng) (difficulty: StoryDifficulty option) (world: World) =
    let limit = Dangers.limit world

    let most = threats difficulty

    let fairOf kinds =
        kinds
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

    match outriders world |> Option.toList |> fairOf with
    | [ theirs ] -> theirs
    | _ ->
        match fairOf foes with
        | [] -> []
        | fair -> fair[rng.Next fair.Length - 1]

/// The foes at a place who could attack: a prisoner is no danger.
let enemiesAt (world: World) (place: LocationId) = Encounter.foesAt world place |> List.filter Dangers.mayThreaten

/// Who holds the party after their fall (#466): the foes whom that page (`Aftermath`) left standing by them to take them
/// prisoner, for as long as they stay with the party, wherever it goes, and are neither won over nor fought again. The
/// state has no mark for a prisoner.
let captors (pages: Page list) =
    let stays (world: World) (who: CharacterId) =
        world.Characters.TryFind who
        |> Option.exists (fun person ->
            person.Attitude = Indifferent
            && person.Location = world.PartyLocation
            && Dangers.mayThreaten { person with Attitude = Hostile })

    ((Evolve.empty, []), pages)
    ||> List.fold (fun (before, held) page ->
        let after = Evolve.fold before (Evolve.pageEvents page)

        let held =
            if Aftermath.owed before then
                page.Events
                |> List.choose (function
                    | AttitudeChanged(who, Indifferent) when Aftermath.takesPrisoners before.Characters[who] ->
                        Some who
                    | _ -> None)
            else
                held

        after, List.filter (stays after) held)
    |> snd

/// More than a day's march to `goal`, or what is left of one from a stop by the road, however far of it the party would get at
/// once: no page but a journey's own takes them there (#365). Its length in minutes.
let longMarch (pages: Page list) (world: World) (goal: LocationId) : int option =
    let known = knownTo goal pages world

    journey
        { known with
            Been = known.Been.Add goal
            Unknown = Set.empty }
        world
        goal
    |> Option.filter (fun journey ->
        marching world journey > day
        || (World.isRoadside world world.PartyLocation && isJourney world journey.Path))
    |> Option.map (marching world)

/// What keeps the party from setting out on a journey, in words: somebody dying, nobody on their feet, whoever holds them
/// prisoner, or a danger that they were warned of and must answer, unless this page answers it (`isAnswered`, #492).
let barred (isAnswered: bool) (pages: Page list) (world: World) : string option =
    let names (people: Character list) = people |> List.map _.Name |> String.concat " and "

    let dying = world.Party |> List.choose world.Characters.TryFind |> List.filter DeathSaves.rolling

    let foe =
        if isAnswered then
            None
        else
            Dangers.live pages world |> Option.bind (fun danger -> world.Characters.TryFind danger.Foe)

    match dying, captors pages, foe with
    | _ :: _, _, _ -> Some $"{names dying} cannot be moved, near death"
    | _ when not (World.heroes world |> List.exists Sheet.canAct) -> Some "nobody can walk"
    | _, (_ :: _ as holders), _ ->
        Some $"{holders |> List.choose world.Characters.TryFind |> names} will not let them go"
    | _, _, Some foe -> Some $"{foe.Name} stands before them and must be answered first"
    | _ -> None

/// A party that gets away from a fight goes there at once; from a stop on a long road it is still on the road, out of the
/// foes' reach (#365): the journey's own page takes it on, the way they ran.
let gotAway (world: World) (toward: LocationId) : Event list =
    if World.isRoadside world world.PartyLocation && isJourney world [ toward ] then
        world.Stops
        |> List.tryFindBack (fun stop -> stop.Place = world.PartyLocation && world.Going <> Some toward)
        |> Option.map (fun stop -> RoadStopped { stop with Goal = toward })
        |> Option.toList
    else
        Escorted.moves [] world toward

/// The foe who holds the party at a stop by the road, unless they have just got away from a fight there (`gotAway`).
let holdsAtStop (pages: Page list) (world: World) : Character option =
    let hasGotAway =
        pages
        |> List.collect _.Events
        |> List.tryFindBack (fun event -> event.IsFightBegan || event.IsFightEnded || event.IsPartyMoved)
        |> Option.exists (function
            | FightEnded(FightEnd.Fled | FightEnd.BoughtOff) -> true
            | _ -> false)

    if World.isRoadside world world.PartyLocation && not hasGotAway then
        enemiesAt world world.PartyLocation |> List.tryHead
    else
        None

/// The journey to `goal` when it makes a page of its own: a march over a road (`isJourney`), with nothing that bars it, and
/// no foe here who could attack; else the player's words are played like any others. A foe who only stands about in a
/// place does not bar a road of days (#365), which has no other page; one who stopped them by the road does.
let alone (pages: Page list) (world: World) (goal: LocationId) : Journey option =
    if
        (barred false pages world).IsSome
        || (holdsAtStop pages world).IsSome
        || (not (enemiesAt world world.PartyLocation).IsEmpty && (longMarch pages world goal).IsNone)
    then
        None
    else
        journey (knownTo goal pages world) world goal |> Option.filter (_.Path >> isJourney world)

/// `isNear` for one who has read the pages: `known` of them, or the map's own.
let isNearBy (known: Known) (world: World) (goal: LocationId) =
    journey
        { known with
            Unknown = known.Unknown.Remove goal }
        world
        goal
    |> Option.exists (fun found -> List.tryLast found.Path = Some goal && not (isJourney world found.Path))

/// Is `goal` only a few steps away: some way that they could find leads all the way there, and it is no journey? A road that
/// `alone` bars today stays a road.
let isNear (pages: Page list) (world: World) (goal: LocationId) = isNearBy (known pages world) world goal

/// The companions whom the player's words call to the party from where they wait, when that is a few steps away (#582).
let calledBack (pages: Page list) (world: World) (input: string) : Event list =
    Escorted.called world input
    |> List.filter (fun person -> isNear pages world person.Location)
    |> List.map (fun person -> CharacterMoved(person.Id, world.PartyLocation))
    |> Escorted.reunited world

/// The walk to a place that the player types, whether they have been there or not: over places they have been to if there is such a way,
/// else over places they know of, and to one near by over any. None: no such way, or a road of days, whose journey has its own page.
let walkTo (pages: Page list) (world: World) (goal: LocationId) : LocationId list option =
    let known = knownTo goal pages world

    if goal = world.PartyLocation || (longMarch pages world goal).IsSome then
        None
    else
        [ known.Been.Contains; throughKnown known ]
        |> List.tryPick (fun through -> route world known through goal)
        |> Option.orElseWith (fun () ->
            if isNear pages world goal then journey known world goal |> Option.map _.Path else None)

/// How long the walk over this path from here is, in minutes.
let walking (world: World) (path: LocationId list) = march world path

/// A check that getting somewhere asks for: to climb, to swim, to keep one's feet, to bear it, to find the way. One to look, to
/// know, to talk or to go unseen may be lost by somebody who gets there all the same.
let isOnTheWay (check: CheckKind) =
    match check with
    | SkillCheck skill -> List.contains skill [ Athletics; Acrobatics; Survival ]
    | AbilityCheck ability
    | SavingThrow ability -> List.contains ability [ Strength; Dexterity; Constitution ]

/// The first place on this path from which the way on has a difficulty of its own, as the stuck door that a try failed at has (#135), and
/// where that way leads. A way that they have walked since it was set has none any more: the climb was made. Nor is a look or a search made there one.
let asksForRoll (pages: Page list) (world: World) (path: LocationId list) =
    let isWonSince (way: Obstacle) =
        let _, isWon =
            pages
            |> List.collect Evolve.toldEvents
            |> List.fold
                (fun (here, isWon) event ->
                    match event with
                    | StoryBegan(_, start) -> Some start, isWon
                    | DcSet held when held.Against = way && isOnTheWay held.Check -> here, false
                    | PartyMoved(next, _) ->
                        Some next, isWon || here |> Option.exists (fun from -> Obstacles.way from next = way)
                    | _ -> here, isWon)
                (None, false)

        isWon

    steps world.PartyLocation path
    |> List.tryFind (fun (from, next) ->
        let way = Obstacles.way from next

        world.Dcs |> List.exists (fun held -> held.Against = way && isOnTheWay held.Check)
        && not (isWonSince way))

let private enemyAtAnEnd (world: World) (from: LocationId, next: LocationId) =
    not (enemiesAt world from @ enemiesAt world next).IsEmpty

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
        let byDifficulty = threats difficulty

        if not mayThreaten || (safe from && safe next) then 0
        elif enemyAtAnEnd world (from, next) then 2 * byDifficulty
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
    | Some way when hasSpot world (from, next) ->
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

/// The first check that comes up, over the half days of the march. Quiet for a day after the last stop, on a short trip
/// over the road that had it, and with a hero down.
let private stopped (rng: Rng) (world: World) (path: LocationId list) =
    let marching = march world path
    let last = List.tryLast world.Stops
    let already = marchedToday world

    let sameShortTrip =
        marching <= halfDay
        && last
           |> Option.exists (fun stop ->
               steps world.PartyLocation path
               |> List.exists (fun way -> way = (stop.From, stop.Next) || way = (stop.Next, stop.From)))

    let quiet (hit: Hit) =
        let at = clockAt world already hit.Marched
        last |> Option.exists (fun stop -> at - World.minutes stop.At < quietMinutes)

    if marching < stroll || sameShortTrip || Dangers.heroDown world then
        None
    else
        // Every check draws its two dice, so that one check never moves another's.
        [ for half in 0 .. (marching - 1) / halfDay ->
              rng.Next 20, half * halfDay + rng.Next(min halfDay (marching - half * halfDay)) ]
        |> List.tryPick (fun (rolled, minute) ->
            hitAt world path minute
            |> Option.filter (fun hit ->
                let needed =
                    stopsAt
                    - (if hit.Way.Terrain = Terrain.Rough then worse else 0)
                    - (if enemyAtAnEnd world hit.Road then worse else 0)

                rolled >= needed && not (quiet hit)))

/// Where a look stops naming somebody and begins to describe them: "a hawk catcher | with a scratched face".
let private describing =
    set [ "with"; "in"; "on"; "at"; "up"; "by"; "who"; "bent"; "crouched"; "flat"; "standing" ]

/// What to call somebody of whom the table has only a look: "Hawk Catcher".
let calledBy (look: string) =
    (look.Split ',' |> Array.head).Split ' '
    |> Array.toList
    |> List.skipWhile (set [ "a"; "an"; "the"; "his"; "her" ]).Contains
    |> List.indexed
    |> List.takeWhile (fun (index, word) -> not (describing.Contains word || index > 0 && word.EndsWith "ing"))
    |> List.map snd
    |> List.map (fun word -> word.Substring(0, 1).ToUpperInvariant() + word.Substring 1)
    |> String.concat " "

/// A row of the road table for a stop, never one this story has told, as long as one is left. Not for weather, whose sky
/// code picks, nor for a threat, whose foes code counts. We do not know that a world has magic or gods, so no row that
/// needs them; nor what kind of place the road's ends are, so none that asks.
let private rowFor (rng: Rng) (world: World) (kind: RoadKind) (terrain: Terrain) =
    let wanted =
        match kind with
        | RoadKind.Traveller -> Some MetKind.Traveller
        | RoadKind.News _ -> Some MetKind.News
        | RoadKind.Need -> Some MetKind.Need
        | RoadKind.Sight -> Some MetKind.Sight
        | RoadKind.Find -> Some MetKind.Find
        | RoadKind.Weather
        | RoadKind.Threat -> None

    let fits (row: OnRoad) =
        Some row.Kind = wanted
        && row.Land |> Option.forall ((=) terrain)
        && row.Ends.IsEmpty
        && allowed row.Needs Set.empty
        && (not kind.IsNews || row.Text.Contains "{place}" = (kind <> RoadKind.News None))

    let told = world.Stops |> List.choose _.Row |> Set.ofList
    let fitting = OnTheRoad.met |> List.filter fits

    match fitting |> List.filter (fun row -> not (told.Contains row.Id)), fitting with
    | [], [] -> None
    | [], rows
    | rows, _ -> Some rows[rng.Next rows.Length - 1]

/// The people of a row, at the roadside, with empty hands: the club that every commoner is made with turned a pedlar
/// into somebody waiting to strike (tuning run 20261224-073345).
let private peopleOf (world: World) (place: LocationId) (row: OnRoad) : Event list =
    row.People
    |> List.fold
        (fun (there: World, events) met ->
            let called = calledBy met.Look
            let taken name = there.Characters.Values |> Seq.exists (fun other -> other.Name = name)

            let name =
                [ called; $"Other {called}"; $"Third {called}" ]
                |> List.tryFind (taken >> not)
                |> Option.defaultValue called

            let made =
                Decide.newNpc
                    there
                    { Name = name
                      Pronouns = Some met.Pronouns
                      Concept = met.Look
                      Visual = met.Look
                      Description = met.Look
                      StatBlock = None
                      Attitude = Indifferent
                      Place = Place "here"
                      Carrying = [] }
                    place
                    (CharacterId(Slug.unique (World.idTaken there) (Slug.ofName name)))
                |> List.filter _.IsCharacterCreated

            Evolve.fold there made, events @ made)
        (world, [])
    |> snd

/// The roadside of a road: the one it has, or a new one with a way to each end, named by the ends the players know.
let private spot (known: Known) (world: World) (hit: Hit) : LocationId * Event list =
    match spotOn world hit.Road with
    | Some place -> place, []
    | None ->
        let way = hit.Way

        let nameOf id = if known.Unknown.Contains id then None else Some world.Locations[id].Name

        let name =
            match List.choose nameOf [ way.One; way.Other ] with
            | [ one; other ] -> $"Roadside between {one} and {other}"
            | [ one ] -> $"Roadside near {one}"
            | _ -> "Roadside"

        let place = LocationId(Slug.unique (World.idTaken world) (Slug.ofName name))

        let roadFrom one other = world.Locations[one].Exits |> List.tryFind (fun exit -> exit.To = other)

        // A way out only where the road itself has one: a road may go one way.
        let leg toward other miles =
            [ if (roadFrom other toward).IsSome then
                  ExitAdded(
                      place,
                      { To = toward
                        Label =
                          match nameOf toward with
                          | Some name -> $"the road to {name}"
                          | None -> "the road on"
                        Tags = Set.empty }
                  )
              match roadFrom toward other with
              | Some road ->
                  ExitAdded(
                      toward,
                      { road with
                          To = place
                          Label =
                              match nameOf other with
                              | Some name -> $"the spot on the road to {name}"
                              | None -> "a spot on the road" }
                  )
              | None -> ()
              WayMeasured
                  { One = place
                    Other = toward
                    Miles = miles
                    Terrain = way.Terrain } ]

        place,
        [ LocationCreated
              { Id = place
                Name = name
                Description = landscape way
                Visual = landscape way
                Exits = []
                Tags = Set.singleton World.roadside }
          yield! leg way.One way.Other hit.Mile
          yield! leg way.Other way.One (way.Miles - hit.Mile)
          PlaceJudged(place, false)
          HubJudged(place, false) ]

/// Places that somebody on the road may speak of or drive to, each with the way there: not visited, at the end of a road
/// (one with miles: not a room or a yard), over places the players know of. Not where the act's turning point happens:
/// the party finds that by itself.
let private unseen (known: Known) (world: World) =
    let turning =
        world.Arc
        |> Option.bind (fun arc ->
            StoryArc.current arc
            |> Option.bind (fun act -> StoryArc.turnOf act.Number arc)
            |> Option.map (fun beat ->
                beat.Needs @ (beat.Routes |> List.choose _.Via) |> List.choose (fun key -> StoryArc.tryCast key arc)))
        |> Option.defaultValue []
        |> List.choose (StoryArc.entityOf >> Option.bind (World.whereIs world))

    world.Locations.Keys
    |> Seq.filter (fun place ->
        not (known.Been.Contains place)
        && not (World.isRoadside world place)
        && world.Ways |> List.exists (fun way -> way.One = place || way.Other = place)
        && not (List.contains place turning))
    |> Seq.choose (fun place -> route world known (throughKnown known) place |> Option.map (fun path -> place, path))
    |> Seq.toList

/// The party's move at the end of a march through `passed`, where a companion who waits is taken along (#582).
let private goes (world: World) (passed: LocationId list) (place: LocationId) =
    Escorted.movesOver (world.PartyLocation :: passed @ [ place ]) [] world place

/// The whole path, with nothing on the way.
let private arrive (rng: Rng) (world: World) (path: LocationId list) =
    let through = List.take (path.Length - 1) path
    let marched = pass rng world through (march world path)
    marched @ goes (Evolve.fold world marched) through (List.last path)

/// A page's journey: its time, and the party where it ends, or stopped on the way at a roadside with what stopped them.
let travel
    (rng: Rng)
    (difficulty: StoryDifficulty option)
    (pages: Page list)
    (world: World)
    (journey: Journey)
    : Event list =
    let known = knownTo journey.Goal pages world

    let stop (hit: Hit) =
        let from, next = hit.Road
        let place, made = spot known world hit
        let through = journey.Path |> List.takeWhile ((<>) next)
        let marched = pass rng world through hit.Marched
        let going = goes (Evolve.fold world (marched @ made)) through place
        let there = Evolve.fold world (marched @ made @ going)
        let waiting = Encounter.foesAt there place
        let enemies = enemiesAt there place
        let brought = if waiting.IsEmpty then threatOn rng difficulty there else []
        let mayThreaten = Dangers.mayBegin pages there && not (enemies.IsEmpty && brought.IsEmpty)

        let kinds =
            weights difficulty world mayThreaten hit.Road (hit.Way.Terrain = Terrain.Rough)
            |> List.filter (fun (kind, weight) -> weight > 0 && (enemies.IsEmpty || kind = RoadKind.Threat))

        if kinds.IsEmpty then
            None
        else
            let kind, extras =
                match pick rng kinds with
                | RoadKind.News _ ->
                    let away place = throughKnown known place && not (List.contains place [ from; next; journey.Goal ])

                    match unseen known world |> List.map fst |> List.filter away with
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

            let row = rowFor rng world kind hit.Way.Terrain

            Some(
                marched
                @ made
                @ going
                @ [ RoadStopped
                        { Place = place
                          From = from
                          Next = next
                          Kind = kind
                          Row = row |> Option.map _.Id
                          Goal = journey.Goal
                          At = there.Clock } ]
                @ extras
                @ (row |> Option.map (peopleOf there place) |> Option.defaultValue [])
            )

    stopped rng world journey.Path
    |> Option.bind stop
    |> Option.defaultWith (fun () -> arrive rng world journey.Path)

// ---------- Rides ----------

/// A ride for the page after the last of `pages`, when that one brought the party to a place with work on offer (one time
/// in four) or a traveller stopped them there (one in two): to a place they have not been to, a journey
/// off. Half the time to one of `waiting`, the places where something waits that the party may miss, if it can be.
let ride (rng: Rng) (pages: Page list) (waiting: Set<LocationId>) (world: World) : Event list =
    let known = known pages world
    let happened test = List.tryLast pages |> Option.exists (_.Events >> List.exists test)
    let came = happened _.IsPartyMoved

    let metTraveller =
        happened (function
            | RoadStopped stop -> stop.Kind = RoadKind.Traveller
            | _ -> false)

    let oneIn =
        if metTraveller then Some rideFromTraveller
        elif world.Hubs.TryFind world.PartyLocation = Some true then Some rideAtHub
        else None

    match oneIn with
    | Some sides when came && world.Combat.IsNone && rng.Next sides = 1 ->
        let offers =
            unseen known world
            |> List.filter (fun (place, path) ->
                (throughKnown known place || waiting.Contains place) && isJourney world path)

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

            // Our own fare, 3 gold for 100 miles: the SRD 5.2.1 has none (#360). For the whole party.
            [ RideOffered
                  { Toward = place
                    Fare = max 1 ((miles * 3 + 99) / 100) } ]
    | _ -> []

/// The party takes the ride on offer: the whole way in one page, with nothing to stop it. `payer`: who pays, or None when
/// they lend a hand with the load. Error: there is no ride, or the payer cannot pay.
let board (rng: Rng) (pages: Page list) (world: World) (payer: CharacterId option) : Result<Event list, string> =
    match world.Ride with
    | None -> Error "nobody here offers a ride"
    | Some _ when world.Combat.IsSome -> Error "a fight is on"
    | Some ride ->
        let canPay =
            payer
            |> Option.forall (fun id ->
                List.contains id world.Party
                && world.Characters.TryFind id |> Option.exists (fun one -> Sheet.canAct one && one.Purse >= ride.Fare))

        let known = known pages world

        match route world known (throughKnown known) ride.Toward with
        | _ when not canPay -> Error $"the ride costs {ride.Fare} gold"
        | None -> Error "no road leads there now"
        | Some path ->
            Ok(
                (payer |> Option.map (fun id -> GoldChanged(id, -ride.Fare)) |> Option.toList)
                @ arrive rng world path
            )
