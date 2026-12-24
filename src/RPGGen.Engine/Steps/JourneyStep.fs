/// A page that is only a journey (#348, docs/design/travel.md section 13): Core has moved the party, passed the time and
/// rolled what stops them, so code writes the beat, the summary and the shot, and the Narrator alone tells it.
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
            { row with
                Text = row.Text.Replace("{place}", world.Locations[about].Name) }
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

/// The page as code makes it, not yet told, and the note for the Narrator.
let draft (header: StoryHeader) (pages: Page list) (input: string) (journey: Road.Journey) : Page * string =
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

    // Day by day, in the order it happened: told apart from the walking, a camp was put before all of it.
    let camped =
        match nights, walked - lastDay - (nights - 1) * 8 * 60 with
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

    let beat, summary, shot, note =
        match stop with
        | Some stop ->
            let spot = nameOf stop.Place

            let walked =
                if nights = 0 then
                    $"After {lastWalk} of walking, before they are there,"
                else
                    $"The day after, when they have walked for {lastWalk} and are not there yet,"

            let text, stake = met after stop

            let here =
                events
                |> List.choose (function
                    | CharacterCreated person -> Some person.Name
                    | _ -> None)
                |> listed

            let stopped =
                if stop.Kind.IsWeather then
                    $"{walked} the weather changes: {after.Weather}. They stop by the road."
                else
                    $"{walked} they come upon something and stop. {text}{stake}"

            $"The party leaves {start} on the road to {nameOf stop.Goal}.{past}{camped} {stopped}",
            $"On the road from {start} to {nameOf stop.Goal} the party stopped. {text}",
            $"{party} on the road, seen from behind. Before them: {text}",
            RoadPrompts.stopNote stop.Kind.IsThreat here spot
        | None ->
            let arrival = nameOf after.PartyLocation

            let onward =
                if journey.Goal = after.PartyLocation then
                    ""
                else
                    $" It is a stage on the way: {nameOf journey.Goal} is further off."

            let walking = if nights = 0 then "They walk" else "The day after, they walk"

            $"The party walks from {start} to {arrival}.{past}{camped} {walking} for {lastWalk}, nothing stops them, and they come to {arrival}. They are there now.{onward}",
            $"The party travelled from {start} to {arrival}.",
            $"A wide shot: {party} arrive at {arrival}.",
            RoadPrompts.arrivalNote arrival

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
    note

/// What of the page's events the Narrator is told as facts: the beat has the road, its hours and its places.
let told (events: Event list) =
    events
    |> List.filter (function
        | LocationCreated _
        | ExitAdded _
        | TimeAdvanced _
        | PartyMoved _ -> false
        | _ -> true)
