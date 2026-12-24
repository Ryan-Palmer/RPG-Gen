/// A page that is only a journey (#348, docs/design/travel.md section 13): Core has moved the party, passed the time and
/// rolled what stops them, so code writes the beat, the summary and the shot. Code also tells the nights and what the road
/// table has stopped them with, in words written beforehand; the Narrator tells the walk, and an arrival.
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

/// What the road table says of a stop, with its place put in; None for weather and threats.
let private rowOf (world: World) (stop: RoadStop) =
    stop.Row
    |> Option.bind (fun id -> Tables.OnTheRoad.met |> List.tryFind (fun row -> row.Id = id))
    |> Option.map (fun row ->
        match stop.Kind with
        | RoadKind.News(Some about) ->
            let named (text: string) = text.Replace("{place}", world.Locations[about].Name)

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

/// How a journey's page is told: code's words before and after the Narrator's ("" for none), and what the Narrator is given.
type Telling =
    {
        Nights: string
        Met: string
        Beat: string
        Note: string
        /// The page's events as the Narrator may know them: not what code tells after its words.
        Events: Event list
        /// The places that the page is about; the Narrator is given no other.
        Places: Set<LocationId>
    }

/// The page's words, once the Narrator has written its own.
let whole (telling: Telling) (narrated: string) =
    [ telling.Nights; narrated; telling.Met ] |> List.filter ((<>) "") |> String.concat "\n\n"

let private opening (text: string) = string (Char.ToUpper text[0]) + text[1..]

/// The step from the Narrator's walk to what the road table has: that the walk stopped, after how long, and for a person
/// or a thing. `way`: which of three ways to say it.
let private stoppedFor (way: int) (nights: int) (minutes: int) (isPerson: bool) =
    let walk = if nights = 0 then "the walk" else "the day's walk"
    let hours = howLong minutes

    match way % 3, isPerson with
    | 0, true -> $"{opening hours} into {walk}, there was somebody to stop for."
    | 0, false -> $"{opening hours} into {walk}, there was something to stop for."
    | 1, true -> $"{opening hours} into {walk}, the road had company."
    | 1, false -> $"{opening hours} into {walk}, there was something worth a closer look."
    | _, true -> $"{opening walk} had gone on for {hours} when it came to a halt, for somebody was there."
    | _, false -> $"{opening walk} had gone on for {hours} when it came to a halt, for there was something to see."

/// The nights on the road, for the page. `first`: the minutes walked before the first. `way`: which of three ways to say
/// it. Nothing about the hour or the sky: they may have set out at any time.
let private nightsTold (way: int) (first: int) (nights: int) =
    let walk = howLong first

    let firstNight, secondNight =
        match way % 3 with
        | 0 ->
            $"The first day was {walk} of walking, and it ended in a camp beside the road.",
            "The next day was all walking too, and ended in another camp."
        | 1 ->
            $"{opening walk} of road made up the first day, and then there was a camp beside it, and sleep.",
            "The next day went the same way, and so did the night after it."
        | _ ->
            $"The first day's walk was {walk} long, and the night was a camp beside the road.",
            "All the next day went by in walking, and the second night in another camp."

    let more = opening (howMany (nights - 1))

    let firstNight, secondNight, moreNights =
        if first < 15 then
            "There was no walking left in the first day, and the night was a camp beside the road.",
            "The next day was all walking, and ended in another camp.",
            $"{more} more days were all walking, each with a camp at its end."
        else
            firstNight, secondNight, $"{more} more days went the same way, each with its camp at the end."

    match nights with
    | 0 -> ""
    | 1 -> firstNight
    | 2 -> $"{firstNight} {secondNight}"
    | _ -> $"{firstNight} {moreNights}"

/// The page as code makes it, not yet told, and how it is told.
let draft (header: StoryHeader) (pages: Page list) (input: string) (journey: Road.Journey) : Page * Telling =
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

    // Of all the walking, what the last day had; the whole days between two camps are eight hours each.
    let walked = World.minutes after.Clock - World.minutes before.Clock - nights * 16 * 60

    let lastDay =
        events
        |> List.tryPick (function
            | RoadTaken(_, marched) when nights > 0 -> Some marched
            | _ -> None)
        |> Option.defaultValue walked

    let firstDay = walked - lastDay - (nights - 1) * 8 * 60

    let way = int (header.Seed % 3UL) + pages.Length
    let nightsTold = nightsTold way firstDay nights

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
    let party = after.Party |> List.choose after.Characters.TryFind |> List.map _.Name |> listed

    let stop =
        events
        |> List.tryPick (function
            | RoadStopped stop -> Some stop
            | _ -> None)

    let places = [ before.PartyLocation; after.PartyLocation; journey.Goal ] @ through |> Set.ofList

    // To the Narrator the days before the last are over, since code has told them; it gets the hours of the last.
    let setOut toward =
        if nights = 0 then
            $"The party leaves {start} on the road to {toward}.{past}"
        else
            let from = Illustrate.partOfDay (GameTime(World.minutes after.Clock - lastDay))

            $"The party is on the road from {start} to {toward}.{past} This walk begins {from} and ends {Illustrate.partOfDay after.Clock}."

    let beat, summary, shot, telling =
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

            let telling =
                let row = rowOf after stop

                match row, row |> Option.bind _.Told with
                | Some row, Some told ->
                    { Nights = nightsTold
                      Met = $"{stoppedFor way nights lastDay (not row.People.IsEmpty)} {told}"
                      Beat = $"{setOut goal} They walk for {lastWalk} and are still on the way."
                      Note = RoadPrompts.walkNote (nights > 0) (nameOf stop.Place)
                      Events =
                        events |> List.filter (fun event -> not (event.IsCharacterCreated || event.IsRoadStopped))
                      Places = places }
                | _ ->
                    { Nights = nightsTold
                      Met = ""
                      Beat = $"{setOut goal} After {lastWalk} of walking, before they are there, {stopped}"
                      Note = RoadPrompts.stopNote (nights > 0) stop.Kind.IsThreat (nameOf stop.Place)
                      Events = events
                      Places = places }

            $"The party leaves {start} on the road to {goal}.{past}{camped} {onTheWay} {stopped}",
            $"On the road from {start} to {goal} the party stopped. {text}",
            $"{party} on the road, seen from behind. Before them: {text}",
            telling
        | None ->
            let arrival = nameOf after.PartyLocation

            let onward =
                if journey.Goal = after.PartyLocation then
                    ""
                else
                    $" It is a stage on the way: {nameOf journey.Goal} is further off."

            let arrived =
                $"for {lastWalk}, nothing stops them, and they come to {arrival}. They are there now.{onward}"

            let walking = if nights = 0 then "They walk" else "The day after, they walk"

            $"The party walks from {start} to {arrival}.{past}{camped} {walking} {arrived}",
            $"The party travelled from {start} to {arrival}.",
            $"A wide shot: {party} arrive at {arrival}.",
            { Nights = nightsTold
              Met = ""
              Beat = $"{setOut arrival} They walk {arrived}"
              Note = RoadPrompts.arrivalNote (nights > 0) arrival
              Events = events
              Places = places }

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
      Narration = ""
      Shot = Some { Shot = shot; Mood = "" }
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty },
    telling

/// What of the page's events the Narrator is told as facts: the beat has the road, its hours and its places, and code
/// tells the nights.
let told (events: Event list) =
    events
    |> List.filter (fun event -> event.IsCharacterCreated || event.IsItemCreated || event.IsWeatherSet)
