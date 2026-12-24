/// A page that is only a journey (#348, docs/design/travel.md section 13): Core has moved the party, passed the time and
/// rolled what stops them, so code writes the beat, the summary and the shot. Each page has one author: code tells the whole
/// of one with an encounter from the road table or with a night, the Narrator the whole of any other.
module RPGGen.Engine.JourneyStep

open System
open RPGGen.Core

let private listed (names: string list) =
    match List.rev names with
    | [] -> ""
    | [ only ] -> only
    | last :: earlier -> String.Join(", ", List.rev earlier) + " and " + last

let private howMany (count: int) =
    [ "no"
      "one"
      "two"
      "three"
      "four"
      "five"
      "six"
      "seven"
      "eight"
      "nine"
      "ten"
      "eleven"
      "twelve" ]
    |> List.tryItem count
    |> Option.defaultValue (string count)

/// "three hours", "a day and a half": as somebody would say it.
let howLong (minutes: int) =
    match (minutes + 15) / 30 with
    | halves when halves <= 1 -> "half an hour"
    | 2 -> "an hour"
    | 3 -> "an hour and a half"
    | halves when halves % 2 = 0 -> $"{howMany (halves / 2)} hours"
    | halves -> $"{howMany (halves / 2)} and a half hours"

/// "The Salt Pans" inside a sentence.
let private inside (name: string) = if name.StartsWith "The " then $"the {name[4..]}" else name

/// What the road table says of a stop, with its place put in; None for weather and threats.
let private rowOf (world: World) (stop: RoadStop) =
    stop.Row
    |> Option.bind (fun id -> Tables.OnTheRoad.met |> List.tryFind (fun row -> row.Id = id))
    |> Option.map (fun row ->
        match stop.Kind with
        | RoadKind.News(Some about) ->
            let named (text: string) = text.Replace("{place}", inside world.Locations[about].Name)

            { row with
                Text = named row.Text
                Told = row.Told |> Option.map named }
        | _ -> row)

/// What stands before the party at a stop, and what is at stake in it.
let private met (after: World) (stop: RoadStop) =
    match rowOf after stop, stop.Kind with
    | Some row, _ -> row.Text, $" At stake: {row.Choice}"
    | None, RoadKind.Weather -> $"The weather has changed: {after.Weather}.", ""
    | None, RoadKind.Threat ->
        let foes =
            Encounter.foesAt after stop.Place
            |> List.map (fun foe -> $"{foe.Name} ({foe.Description})")
            |> listed

        $"Ahead on the road, seen in time and still some way off: {foes}.", ""
    | None, _ -> "Something by the road makes them stop and look.", ""

let private opening (text: string) = string (Char.ToUpper text[0]) + text[1..]

/// Who set out, from where to where, over what land (None: more than one kind) and in what weather. `light`: the hour at
/// the start. `way`: which of five ways to say it.
let private setOut
    (way: int)
    party
    start
    goal
    (past: string list)
    (land: Terrain option)
    (weather: string)
    (light: string)
    =
    let everybody = listed party
    let past = if past.IsEmpty then "" else $", past {listed past}"
    let over = if land = Some Terrain.Rough then $", over rough country{past}" else past
    let weather = weather.Trim().TrimEnd '.' |> fun words -> words[..0].ToLowerInvariant() + words[1..]

    // "In thick fog", but not "in mild and grey": that is told in a sentence of its own.
    let isThing =
        weather.StartsWith "a "
        || weather.StartsWith "an "
        || List.contains weather Road.skies
        || Samples.openings.Values |> Seq.exists (fun opening -> opening.Weather = weather)

    let inWeather = if weather = "a clear sky" then "under a clear sky" else $"in {weather}"
    let last = if isThing then $", {inWeather}" else ""

    let first =
        match way % 5, party with
        | 1, _ when isThing -> $"{opening inWeather}, {everybody} left {start} by the road to {goal}{over}."
        | 2, _ -> $"It was {light.Split(' ')[1]} when {everybody} set out from {start} for {goal}{over}{last}."
        | 3, _ when land.IsSome ->
            let country = if land = Some Terrain.Rough then "rough" else "open"
            $"The road from {start} to {goal} ran through {country} country{past}, and {everybody} took it{last[1..]}."
        | 4, lead :: (_ :: _ as rest) ->
            $"{lead} went in front on the road from {start} to {goal}{over}, with {listed rest} behind{last}."
        | 4, _ -> $"{everybody} walked alone on the road from {start} to {goal}{over}{last}."
        | _ -> $"{everybody} took the road from {start} to {goal}{over}{last}."

    if isThing || weather = "" then first else $"{first} The weather was {weather}."

/// The walk that a stop or an arrival comes in: "the walk", or after nights on the road "the second day's walk".
let private walkOf (nights: int) =
    match nights with
    | 0 -> "the walk"
    | nights ->
        [ "second"; "third"; "fourth"; "fifth"; "sixth"; "seventh" ]
        |> List.tryItem (nights - 1)
        |> Option.map (fun day -> $"the {day} day's walk")
        |> Option.defaultValue "the last day's walk"

/// That the walk stopped, after how long, and for a person or a thing. `light`: "", or ", at dusk". `way`: which of three
/// ways to say it.
let private stoppedFor (way: int) (walk: string) (light: string) (hours: string) (isPerson: bool) =
    match way % 3, isPerson with
    | 0, true -> $"{opening hours} into {walk}{light}, there was somebody to stop for."
    | 0, false -> $"{opening hours} into {walk}{light}, there was something to stop for."
    | 1, true -> $"{opening hours} into {walk}{light}, the road had company."
    | 1, false -> $"{opening hours} into {walk}{light}, there was something worth a closer look."
    | _, true -> $"After {hours}{light}, {walk} came to a halt, for somebody was there."
    | _, false -> $"After {hours}{light}, {walk} came to a halt, for there was something to see."

/// The nights on the road, one or more. `first`: the minutes walked before the first. `way`: which of three ways to say it.
let private nightsTold (way: int) (first: int) (nights: int) =
    let walk = howLong first

    let firstNight =
        match way % 3 with
        | _ when first < 15 -> "There was no walking left in the first day, and the night was a camp beside the road."
        | 0 -> $"The first day was {walk} of walking, and it ended in a camp beside the road."
        | 1 -> $"{opening walk} of road made up the first day, and then there was a camp beside it, and sleep."
        | _ -> $"The first day's walk was {walk} long, and the night was a camp beside the road."

    match nights with
    | 1 -> firstNight
    | 2 -> $"{firstNight} The next day was all walking, and ended in another camp."
    | _ -> $"{firstNight} {opening (howMany (nights - 1))} more days were all walking, each with a camp at its end."

/// Whether code told the page of these events: a journey with an encounter from the road table, or with a night.
let private isByCode (events: Event list) =
    events |> List.exists _.IsRoadTaken
    && events
       |> List.exists (function
           | RoadStopped stop -> stop.Row.IsSome
           | event -> event.IsLongRestEnded)

/// The page as code makes it, and the note for the Narrator who is to tell it; None: code has told it.
let draft (header: StoryHeader) (pages: Page list) (input: string) (journey: Road.Journey) : Page * string option =
    let before = Evolve.ofPages pages
    let rng = Rng.forPageMixed header.Seed pages.Length
    let travelled = Road.travel rng header.Difficulty pages before journey
    let arrived = Evolve.fold before travelled
    // The DCs of what the page changed (#135), as every page forgets them.
    let events = travelled @ Obstacles.forgotten arrived travelled
    let after = Evolve.fold before events
    let nameOf place = after.Locations[place].Name
    let start = nameOf before.PartyLocation

    let through =
        events
        |> List.collect (function
            | RoadTaken(through, _) -> through
            | _ -> [])

    let past =
        if through.IsEmpty then "" else $" The road takes them past {listed (List.map nameOf through)}."

    let nights = events |> List.filter _.IsLongRestEnded |> List.length

    // The walking of the last day, and of the first; the whole days between two camps are eight hours each.
    let lastDay =
        events
        |> List.tryPick (function
            | RoadTaken(_, marched) when nights > 0 -> Some marched
            | _ -> None)
        |> Option.defaultValue (World.minutes after.Clock - World.minutes before.Clock)

    let firstDay = Srd.marchingHoursPerDay * 60 - Road.marchedToday before

    // One further for each such page before it, so that no two in a row are told in the same way.
    let way = int (header.Seed % 15UL) + (pages |> List.filter (_.Events >> isByCode) |> List.length)

    // Day by day, in the order it happened: told apart from the walking, a camp was put before all of it.
    let camped =
        match nights, firstDay with
        | 0, _ -> ""
        | _, first when first < 15 -> " They camp by the road for the night."
        | _, first -> $" They walk for {howLong first} and camp by the road for the night."
        + (match nights with
           | 0
           | 1 -> ""
           | 2 -> " They walk all the next day and camp again."
           | _ -> $" They walk all day for {howMany (nights - 1)} days more and camp each night.")

    let lastWalk = howLong lastDay
    let names = after.Party |> List.choose after.Characters.TryFind |> List.map _.Name
    let party = listed names

    let stop =
        events
        |> List.tryPick (function
            | RoadStopped stop -> Some stop
            | _ -> None)

    /// Code's words from the start to the last day's walk, and the light at the end of it: "" by day, or when just told.
    let toTheLastDay toward ends =
        // The spot of an earlier stop has a name of ours, which is not for the page.
        let isOurs = World.isRoadside after
        let from = if isOurs before.PartyLocation then "the last halt" else inside start
        let past = through |> List.filter (isOurs >> not) |> List.map (nameOf >> inside)

        let land =
            before.PartyLocation :: through @ [ ends ]
            |> List.pairwise
            |> List.choose (fun (one, other) ->
                after.Ways |> List.tryFind (fun way -> Set [ way.One; way.Other ] = Set [ one; other ]))
            |> List.map _.Terrain
            |> List.distinct
            |> List.tryExactlyOne

        let first, last = Illustrate.partOfDay before.Clock, Illustrate.partOfDay after.Clock
        let told = setOut way names from (inside (nameOf toward)) past land before.Weather first
        let isTold = nights = 0 && way % 5 = 2 && last = first

        (if nights = 0 then told else $"{told} {nightsTold way firstDay nights}"),
        (if last = "in daylight" || isTold then "" else $", {last}")

    let beat, summary, shot, narration, note =
        match stop with
        | Some stop ->
            let goal = nameOf stop.Goal
            let text, stake = met after stop

            let onTheWay =
                if nights = 0 then
                    $"After {lastWalk} of walking, before they are there,"
                else
                    $"The day after, when they have walked for {lastWalk} and are not there yet,"

            let stopped =
                if stop.Kind.IsWeather then
                    $"the weather changes: {after.Weather}. They stop by the road."
                else
                    $"they come upon something and stop. {text}{stake}"

            let row = rowOf after stop
            let summary = $"On the road from {start} to {goal} the party stopped."

            let summary, narration, note =
                match row, row |> Option.bind _.Told with
                | None, _ when nights = 0 ->
                    $"{summary} {text}", "", Some(RoadPrompts.stopNote stop.Kind.IsThreat (nameOf stop.Place))
                | Some row, Some told ->
                    // What the later pages know of it is what the page says.
                    let way', light = toTheLastDay stop.Goal stop.Next
                    let stopped = stoppedFor way (walkOf nights) light lastWalk (not row.People.IsEmpty)
                    $"{summary} {told}", $"{way'}\n\n{stopped} {told}", None
                | _ ->
                    let way', light = toTheLastDay stop.Goal stop.Next

                    let ahead =
                        if stop.Kind.IsWeather then
                            $"the weather changed. There was {after.Weather} now, and the walk came to a halt beside the road."
                        else
                            let foes =
                                Encounter.foesAt after stop.Place
                                |> List.map (fun foe ->
                                    if before.Characters.ContainsKey foe.Id then
                                        foe.Name
                                    else
                                        $"a {foe.Name.ToLowerInvariant()}")
                                |> listed

                            $"there was danger on the road ahead: {foes}. It was seen in time and was still some way off, with room to turn aside, hide, talk or go round."

                    $"{summary} {text}", $"{way'}\n\n{opening lastWalk} into {walkOf nights}{light}, {ahead}", None

            $"The party leaves {start} on the road to {goal}.{past}{camped} {onTheWay} {stopped}",
            summary,
            $"{party} on the road, seen from behind. Before them: {text}",
            narration,
            note
        | None ->
            let arrival = nameOf after.PartyLocation

            let onward =
                if journey.Goal = after.PartyLocation then
                    ""
                else
                    $" It is a stage on the way: {nameOf journey.Goal} is further off."

            let arrived =
                $"for {lastWalk}, nothing stops them, and they come to {arrival}. They are there now.{onward}"

            let arrivedAt =
                let way', light = toTheLastDay journey.Goal after.PartyLocation
                let there = inside arrival

                let came =
                    match way % 3 with
                    | 0 -> $"{opening (walkOf nights)} was {lastWalk} long, and it ended at {there}{light}."
                    | 1 ->
                        $"The day after had {lastWalk} of walking in it, and brought {listed names} to {there}{light}."
                    | _ -> $"After {lastWalk} of {walkOf nights}{light}, the road came to {there}."

                let further =
                    if journey.Goal = after.PartyLocation then
                        ""
                    else
                        $" It was a stage on the way: {inside (nameOf journey.Goal)} was further off."

                $"{way'}\n\n{came}{further}"

            let walking = if nights = 0 then "They walk" else "The day after, they walk"

            $"The party walks from {start} to {arrival}.{past}{camped} {walking} {arrived}",
            $"The party travelled from {start} to {arrival}.",
            $"A wide shot: {party} arrive at {arrival}.",
            (if nights = 0 then "" else arrivedAt),
            (if nights = 0 then Some(RoadPrompts.arrivalNote arrival) else None)

    { Number = pages.Length
      Input = input
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast =
        Some
            [ for event in events do
                  match event with
                  | CharacterCreated person -> person.Id
                  | _ -> () ]
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = beat
      Summary = summary
      Narration = narration
      Shot = Some { Shot = shot; Mood = "" }
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty },
    note

/// What of the page's events the Narrator is told as facts: the beat has the road and its places.
let told (events: Event list) =
    events
    |> List.filter (fun event -> event.IsCharacterCreated || event.IsItemCreated || event.IsWeatherSet)
