/// A page that is only a journey (#348, docs/design/travel.md section 13): Core has moved the party, passed the time and
/// rolled what stops them, so code writes the beat, the summary and the shot. Each page has one author: code tells the whole
/// of one with foes ahead, an encounter from the road table or a night, the Narrator the whole of any other.
module RPGGen.Engine.JourneyStep

open System
open RPGGen.Core
open RPGGen.Core.Tables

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

/// The `way`-th of a list, which begins again at its end.
let private turn (way: int) (ways: 'way list) = ways[way % ways.Length]

/// A way of `Journeys` with its slots filled: {walk}, or {Walk} where it begins a sentence.
let private filled (slots: (string * string) list) (text: string) =
    slots
    |> List.fold
        (fun (text: string) (slot, words) ->
            text.Replace($"{{{slot}}}", words).Replace($"{{{opening slot}}}", if words = "" then "" else opening words))
        text
    |> opening

/// The way for the light: `light` is `Illustrate.partOfDay`'s.
let private inLight (light: string) (way: Journeys.ByLight) = if light = "in daylight" then way.Day else way.Dark

/// The day after `nights` nights on the road: "second".
let private dayAfter (nights: int) =
    [ "second"
      "third"
      "fourth"
      "fifth"
      "sixth"
      "seventh"
      "eighth"
      "ninth"
      "tenth"
      "eleventh"
      "twelfth"
      "thirteenth"
      "fourteenth"
      "fifteenth"
      "sixteenth"
      "seventeenth"
      "eighteenth"
      "nineteenth"
      "twentieth"
      "twenty-first"
      "twenty-second"
      "twenty-third"
      "twenty-fourth"
      "twenty-fifth"
      "twenty-sixth"
      "twenty-seventh"
      "twenty-eighth"
      "twenty-ninth"
      "thirtieth" ]
    |> List.tryItem (nights - 1)
    |> Option.defaultValue "latest"

/// Foes seen ahead: that they are a danger, how far off, and that nothing has happened yet. `isKnown`: the party has met
/// them on an earlier page.
let private danger (way: int) (party: string) (isKnown: Character -> bool) (foes: Character list) =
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

    let ways =
        match List.distinct kinds with
        | [ Some "wolf" ] -> Journeys.wolves
        | [ Some "bandit" ] -> Journeys.robbers
        | _ -> Journeys.others

    filled [ "who", who; "party", party ] (turn way ways)

/// Whether code told the page of these events: a journey with foes ahead, an encounter from the road table or a
/// night.
let private isByCode (events: Event list) =
    events |> List.exists _.IsRoadTaken
    && events
       |> List.exists (function
           | RoadStopped stop -> not stop.Kind.IsWeather
           | event -> event.IsLongRestEnded)

/// Which way to tell the next of its kind: one further for each before it, so that a list is told to its end before it
/// begins again.
let private nth (header: StoryHeader) (before: int) = int (header.Seed % 1000UL) + before

/// What the reader calls somebody: the people of the road table have only a look ("the hawk catcher").
let private calling (person: Character) =
    let isOfTheRoad =
        OnTheRoad.met |> List.exists (_.People >> List.exists (fun met -> met.Look = person.Concept))

    if isOfTheRoad then $"the {person.Name.ToLowerInvariant()}" else inside person.Name

/// Those the players can see who stay when the party goes (#483): everybody at a roadside, where there is nobody else. At any
/// other place only somebody whom the last page or the players' lines since they came have named: a town is full of people.
let private leftBehind (pages: Page list) (before: World) =
    let seen = PlayersView.seen pages "" before
    let goes = Escorted.along before |> List.map _.Id |> Set.ofList

    let sinceTheyCame =
        pages
        |> List.tryFindIndexBack (Evolve.pageEvents >> List.exists _.IsPartyMoved)
        |> Option.map (fun index -> List.skip index pages)
        |> Option.defaultValue pages

    let isNamed (person: Character) =
        sinceTheyCame
        |> List.exists (fun page -> Cues.namesSomeone person.Name (Id.character person.Id) page.Input)
        || pages
           |> List.tryLast
           |> Option.exists _.Narration.Contains(person.Name, StringComparison.OrdinalIgnoreCase)

    PlayersView.present seen.World
    |> List.filter (fun person ->
        person.Life <> Dead
        && person.Attitude <> Hostile
        && not (List.contains person.Id before.Party || goes.Contains person.Id)
        && not (PlayersView.namesHidden seen person.Name)
        && (World.isRoadside before before.PartyLocation || isNamed person))

/// What code says above the Narrator's text, if anything, as a paragraph of its own.
let above (page: Page) = if page.Narration = "" then "" else page.Narration + "\n\n"

/// The page as code makes it, and the note for the Narrator who is to tell it (under `above`); None: code has told it.
/// `asked`: as `Escorted.waiting`.
let draftWith
    (asked: Event list)
    (header: StoryHeader)
    (pages: Page list)
    (input: string)
    (journey: Road.Journey)
    : Page * string option =
    let waiting = Escorted.waiting pages (Evolve.ofPages pages) input asked
    let before = Evolve.fold (Evolve.ofPages pages) waiting
    let rng = Rng.forPageMixed header.Seed pages.Length
    let travelled = Road.travel rng header.Difficulty pages before journey
    let arrived = Evolve.fold before travelled
    // The DCs of what the page changed (#135), as every page forgets them.
    let events = travelled @ Obstacles.forgotten arrived travelled
    let after = Evolve.fold before events
    let events = waiting @ events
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

    // Pages with nights are counted apart from the others that code told, since each has ways of its own.
    let way =
        let told = pages |> List.map _.Events |> List.filter isByCode
        let withNights, without = told |> List.partition (List.exists _.IsLongRestEnded)
        nth header (if nights > 0 then withNights.Length else without.Length)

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

    // Who walks: the dead are still of the party, and the fallen are carried. Not a companion who waited at the end (#582).
    let names =
        after.Party
        |> List.filter (fun id -> List.contains id before.Party)
        |> List.choose after.Characters.TryFind
        |> List.filter Sheet.canAct
        |> List.map _.Name

    let party = listed names

    let stop =
        events
        |> List.tryPick (function
            | RoadStopped stop -> Some stop
            | _ -> None)

    let light = Illustrate.partOfDay after.Clock

    let toldAs (weather: string) (ways: string list) =
        let words = weather.Trim().TrimEnd '.'
        " " + filled [ "weather", words[..0].ToLowerInvariant() + words[1..] ] (turn way ways)

    // Only when it is another than on the last journey: ten pages with the same rain tired a reader.
    let weather =
        let last =
            pages
            |> List.tryFindIndexBack (_.Events >> List.exists _.IsRoadTaken)
            |> Option.map (fun index -> (Evolve.ofPages (List.truncate (index + 1) pages)).Weather)

        if String.IsNullOrWhiteSpace before.Weather || last = Some before.Weather then
            ""
        else
            toldAs before.Weather Journeys.weather

    /// The slots of the ways to tell it. No page says where they set out: the reader was there.
    let slots goal =
        [ "party", party
          "goal", inside goal
          "walk", lastWalk
          "nights", (if nights = 1 then "a night" else $"{howMany nights} nights")
          "day", dayAfter nights
          "hour", Array.last (light.Split ' ') ]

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
                let ways = if nights = 0 then Journeys.along else Journeys.laterDay
                filled (slots goal) (turn way ways |> inLight light) + weather

            let summary, narration, note =
                match rowOf after stop |> Option.bind _.Told with
                // What the later pages know of it is what the page says.
                | Some words -> $"{summary} {words}", $"{there} {words}", None
                | None when stop.Kind.IsThreat ->
                    // Counted over the threats alone, so that no two in a row are told in the same way.
                    let before' = before.Stops |> List.filter _.Kind.IsThreat |> List.length

                    let ahead =
                        Encounter.foesAt after stop.Place
                        |> danger (nth header before') party (fun foe -> before.Characters.ContainsKey foe.Id)

                    $"{summary} {text}", $"{there} {ahead}", None
                | None when nights = 0 -> $"{summary} {text}", "", Some(RoadPrompts.weatherNote (nameOf stop.Place))
                | None ->
                    let turned = if after.Weather.Contains "clear" then Journeys.skyCleared else Journeys.weatherTurned

                    $"{summary} {text}", $"""{there} {filled [ "weather", after.Weather ] (turn way turned)}""", None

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
                let atHour = if light = "in daylight" then "" else $", {light}"

                // What the place looks like, in the state's own words, if they give away no name.
                let look =
                    let words =
                        after.Locations[after.PartyLocation].Description.Trim().Split('\n')[0]
                        |> Speech.sentences
                        |> List.tryHead
                        |> Option.defaultValue ""

                    let ended = if words.EndsWith '!' || words.EndsWith '?' then words else words.TrimEnd '.' + "."

                    let seen = PlayersView.seenOn pages events arrival after

                    // Once: the second time that a page ended with the same words, it read as a page told twice.
                    let isShown (words: string) =
                        pages
                        |> List.exists (fun page ->
                            page.Events |> List.exists _.IsRoadTaken && page.Narration.Contains(words[1..].TrimEnd '.'))

                    // A word that is part of a name keeps its capital.
                    let isName =
                        Seq.append
                            (after.Locations.Values |> Seq.map _.Name)
                            (after.Characters.Values |> Seq.map _.Name)
                        |> Seq.exists (_.Split(' ') >> Array.contains (words.Split(' ')[0]))

                    if words = "" || words = arrival || isShown words || PlayersView.namesHidden seen words then "."
                    elif isName && not (words.StartsWith "The ") then $": {ended}"
                    else $": {ended[..0].ToLowerInvariant()}{ended[1..]}"

                let slots = [ "passing", turn way Journeys.passing; "place", there ] @ slots (nameOf journey.Goal)

                let came = filled slots (turn way Journeys.quiet)

                let further =
                    if journey.Goal = after.PartyLocation then "" else " " + filled slots (turn way Journeys.further)

                // Come to another land (#592), its weather counts, not the road's.
                let weather =
                    if after.Weather = before.Weather then weather else toldAs after.Weather Journeys.weatherThere

                $"{came}{atHour}{look}{weather}{further}"

            let walking = if nights = 0 then "They walk" else "The day after, they walk"

            $"The party walks from {start} to {arrival}.{past}{camped} {walking} {arrived}",
            $"The party travelled from {start} to {arrival}.",
            $"A wide shot: {party} arrive at {arrival}.",
            (if nights = 0 then "" else arrivedAt),
            (if nights = 0 then Some(RoadPrompts.arrivalNote arrival) else None)

    // Companions who wait somewhere else, said once: on the first journey since they were left (#582).
    let apart =
        let lastSet =
            pages
            |> List.tryFindIndexBack (_.Events >> List.exists _.IsRoadTaken)
            |> Option.map (fun index -> pages |> List.truncate (index + 1) |> Evolve.ofPages)

        after.Characters.Values
        |> Seq.filter (fun person ->
            person.Life <> Dead
            && World.isAway after person
            && World.isAway before person
            // On the way back to them, nobody goes on without them.
            && person.Location <> journey.Goal
            && lastSet
               |> Option.forall (fun then' ->
                   then'.Characters.TryFind person.Id |> Option.forall (World.isAway then' >> not)))
        |> Seq.toList

    // Who goes with them and who stays, first on the page, whoever tells the rest.
    let company =
        let journeys = pages |> List.filter (_.Events >> List.exists _.IsRoadTaken) |> List.length

        let told slot people ways =
            match people with
            | [] -> []
            | people ->
                [ filled
                      [ "party", party; slot, people |> List.map calling |> listed ]
                      (turn (nth header journeys) ways) ]

        told "along" (Escorted.along before) Journeys.cameAlong
        @ told "stayed" (Escorted.staying before @ apart @ leftBehind pages before) Journeys.stayed

    // A companion who waited where they come to (#582).
    let met =
        match
            after.Party
            |> List.filter (fun id -> not (List.contains id before.Party))
            |> List.map (fun id -> calling after.Characters[id])
        with
        | [] -> []
        | people -> [ $"{listed people} had waited as they were asked, and the party was together again." ]

    let summary = summary :: company @ met |> String.concat " "
    let note = note |> Option.map (fun note -> note :: met |> String.concat " ")

    let narration = company @ (if narration = "" then [] else narration :: met) |> String.concat " "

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

/// `draftWith`, with nobody asked about.
let draft (header: StoryHeader) (pages: Page list) (input: string) (journey: Road.Journey) =
    draftWith [] header pages input journey

/// What of the page's events the Narrator is told as facts: the beat has the road and its places.
let told (events: Event list) =
    events
    |> List.filter (fun event -> event.IsCharacterCreated || event.IsItemCreated || event.IsWeatherSet)
