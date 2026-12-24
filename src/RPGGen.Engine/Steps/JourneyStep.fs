/// A page that is only a journey (#348, docs/design/travel.md section 13): Core has moved the party, passed the time and
/// rolled what stops them, so code writes the beat, the summary and the shot. Each page has one author: code tells the whole
/// of one with foes ahead, an encounter from the road table or a night, the Narrator the whole of any other.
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

/// Where the party is when something stops it on its first day: how far along which road, and the light, if it is not
/// day. `way`: which of five ways to say it.
let private along (way: int) (party: string list) start goal (land: Terrain option) (hours: string) (light: string) =
    let everybody = listed party
    let be = if party.Length = 1 then "was" else "were"
    let atHour = if light = "in daylight" then "" else $", {light}"

    let country =
        match land with
        | Some Terrain.Rough -> "rough country"
        | Some Terrain.Open -> "open country"
        | None -> "road"

    match way % 5, party with
    | 0, _ -> $"{everybody} {be} {hours} out from {start}, on the road to {goal}{atHour}."
    | 1, _ -> $"{everybody} had come {hours} from {start} on the road to {goal}{atHour}."
    | 2, _ when atHour <> "" ->
        $"It was {light.Split(' ')[1]} on the road to {goal}, and {everybody} {be} {hours} out from {start}."
    | 3, lead :: (_ :: _ as rest) ->
        $"{lead} was in front and {listed rest} behind, {hours} along the road from {start} to {goal}{atHour}."
    | 3, _ -> $"{everybody} was alone, {hours} along the road from {start} to {goal}{atHour}."
    | _ -> $"On the road to {goal}{atHour}, {hours} of {country} lay behind {everybody}."

/// The day after `nights` nights on the road: "second".
let private dayAfter (nights: int) =
    [ "second"; "third"; "fourth"; "fifth"; "sixth"; "seventh" ]
    |> List.tryItem (nights - 1)
    |> Option.defaultValue "last"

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

/// Foes seen ahead: that they are a danger, how far off, and that nothing has happened yet. `way`: which of three ways to
/// say it. `isKnown`: the party has met them on an earlier page.
let private danger (way: int) (isKnown: Character -> bool) (foes: Character list) =
    // Foes of the road's own have a kind, by their look, and names that describe them ("Grey Wolf").
    let kinds =
        foes
        |> List.map (fun foe ->
            Road.foes |> List.tryPick (fun (kind, _, look, _) -> if foe.Concept = look then Some kind else None))

    let who =
        List.zip foes kinds
        |> List.map (fun (foe, kind) ->
            let look = foe.Visual.Trim().TrimEnd '.'

            match kind with
            | Some _ -> (if isKnown foe then "the " else "a ") + foe.Name.ToLowerInvariant()
            // A foe of the story's own, left by a road, is shown by its own look.
            | None when look.StartsWith "a " || look.StartsWith "an " -> $"{inside foe.Name}, {look},"
            | None -> inside foe.Name)
        |> String.concat " and "

    match List.distinct kinds, way % 3 with
    | [ Some "wolf" ], 0 ->
        $"Some way ahead, {who} stood across the road, lean and low to the ground, and did not give way. That was how wolves stood before a hunt. Nothing had sprung yet."
    | [ Some "wolf" ], 1 ->
        $"{opening who} had come out onto the road some way ahead, lean and hungry, and had caught the scent of travellers. The next move might be a rush. So far there was only the stare."
    | [ Some "wolf" ], _ ->
        $"A low growl came from some way ahead, where {who} stood on the road, lean and bristling. Teeth were showing. Nobody had been bitten yet."
    | [ Some "bandit" ], 0 ->
        $"Some way ahead, {who} stood in the middle of the road, in patched leather, with a cloth over the lower face. It could only be a robbery in the making. Nobody had called out yet, and no weapon was drawn."
    | [ Some "bandit" ], 1 ->
        $"The road was watched. Some way ahead, {who} waited beside it to rob whoever came by, in patched leather, with a cloth pulled up to the eyes. So far there had been no word and no blow."
    | [ Some "bandit" ], _ ->
        $"Patched leather, and a cloth over the lower face so that nobody could swear to it afterwards: {who} meant to rob the next travellers on that road, and here they came. There was still some way between the two sides, and nothing had happened yet."
    | _, 0 -> $"Some way ahead, {who} stood on the road, and meant harm. Nothing had happened yet."
    | _, 1 ->
        $"{opening who} had the road ahead, still some way off, and meant harm to whoever came along it. So far nobody had come closer."
    | _ ->
        $"The road ahead was not safe. Some way off, {who} had seen the travellers and did not make room. It had not come to blows yet."

/// Whether code told the page of these events: a journey with foes ahead, an encounter from the road table or a
/// night.
let private isByCode (events: Event list) =
    events |> List.exists _.IsRoadTaken
    && events
       |> List.exists (function
           | RoadStopped stop -> not stop.Kind.IsWeather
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

    // The spot of an earlier stop has a name of ours, which is not for the players nor the Narrator.
    let start =
        if World.isRoadside after before.PartyLocation then
            "the last stopping place"
        else
            nameOf before.PartyLocation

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

    // Who walks: the dead are still of the party, and the fallen are carried.
    let names =
        after.Party |> List.choose after.Characters.TryFind |> List.filter Sheet.canAct |> List.map _.Name

    let party = listed names

    let stop =
        events
        |> List.tryPick (function
            | RoadStopped stop -> Some stop
            | _ -> None)

    let from = inside start
    let light = Illustrate.partOfDay after.Clock

    // Only when it is another than on the last journey: ten pages with the same rain tired a reader.
    let weather =
        let last =
            pages
            |> List.tryFindIndexBack (_.Events >> List.exists _.IsRoadTaken)
            |> Option.map (fun index -> (Evolve.ofPages (List.truncate (index + 1) pages)).Weather)

        let now = before.Weather.Trim().TrimEnd '.'

        if now = "" || last = Some before.Weather then
            ""
        else
            $" The weather was {now[..0].ToLowerInvariant()}{now[1..]}."

    /// The days before the last, when there were nights.
    let days goal =
        let setOut =
            match way % 3 with
            | 0 -> $"{party} took the road from {from} to {inside goal}."
            | 1 -> $"{party} left {from} for {inside goal}."
            | _ when firstDay + (nights - 1) * Srd.marchingHoursPerDay * 60 + lastDay > Srd.marchingHoursPerDay * 60 ->
                $"For {party}, the road from {from} to {inside goal} was longer than a day."
            | _ -> $"For {party}, the rest of the day was too short for the road from {from} to {inside goal}."

        $"{setOut}{weather} {nightsTold way firstDay nights}"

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

            let summary = $"On the road from {start} to {goal} the party stopped."

            // Where they are when it stops them.
            let there =
                if nights = 0 then
                    let land =
                        before.PartyLocation :: through @ [ stop.Next ]
                        |> List.pairwise
                        |> List.choose (fun (one, other) ->
                            after.Ways |> List.tryFind (fun way -> Set [ way.One; way.Other ] = Set [ one; other ]))
                        |> List.map _.Terrain
                        |> List.distinct
                        |> List.tryExactlyOne

                    along way names from (inside goal) land lastWalk light + weather
                else
                    let hour = if light = "in daylight" then "" else $"{light.Split(' ')[1]} on "
                    $"{days goal}\n\nIt was {hour}the {dayAfter nights} day, {lastWalk} into its walk."

            let summary, narration, note =
                match rowOf after stop |> Option.bind _.Told with
                // What the later pages know of it is what the page says.
                | Some told -> $"{summary} {told}", $"{there} {told}", None
                | None when stop.Kind.IsThreat ->
                    // Counted over the threats alone, so that no two in a row are told in the same way.
                    let before' = before.Stops |> List.filter _.Kind.IsThreat |> List.length

                    let told =
                        Encounter.foesAt after stop.Place
                        |> danger (int (header.Seed % 3UL) + before') (fun foe -> before.Characters.ContainsKey foe.Id)

                    $"{summary} {text}", $"{there} {told}", None
                | None when nights = 0 -> $"{summary} {text}", "", Some(RoadPrompts.weatherNote (nameOf stop.Place))
                | None ->
                    $"{summary} {text}",
                    $"{there} The weather changed. There was {after.Weather} now, and the walk came to a halt beside the road.",
                    None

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
                let there = inside arrival
                let day = dayAfter nights
                let atHour = if light = "in daylight" then "" else $", {light}"

                // What the place looks like, in the state's own words, if they give away no name.
                let look =
                    let words =
                        after.Locations[after.PartyLocation]
                            .Description.Trim()
                            .Split([| ". "; "\n" |], StringSplitOptions.None)[0]

                    let seen = PlayersView.seenOn pages events arrival after

                    // A word that is part of a name keeps its capital.
                    let isName =
                        Seq.append
                            (after.Locations.Values |> Seq.map _.Name)
                            (after.Characters.Values |> Seq.map _.Name)
                        |> Seq.exists (_.Split(' ') >> Array.contains (words.Split(' ')[0]))

                    if words = "" || words = arrival || PlayersView.namesHidden seen words then "."
                    elif isName && not (words.StartsWith "The ") then $": {words.TrimEnd '.'}."
                    else $": {words[..0].ToLowerInvariant()}{words[1..].TrimEnd '.'}."

                let came =
                    match way % 3 with
                    | 0 -> $"The {day} day's walk was {lastWalk} long, and it ended at {there}{atHour}{look}"
                    | 1 ->
                        $"The day after had {lastWalk} of walking in it, and brought {party} to {there}{atHour}{look}"
                    | _ ->
                        $"After {lastWalk} of the {day} day's walk{atHour}, the road brought {party} to {there}{look}"

                let further =
                    if journey.Goal = after.PartyLocation then
                        ""
                    else
                        $" It was a stage on the way: {inside (nameOf journey.Goal)} was further off."

                $"{days (nameOf journey.Goal)}\n\n{came}{further}"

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
