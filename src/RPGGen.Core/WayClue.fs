/// A won look or question tells the party the way to an event (#469, docs/design/way-to-event.md). Code decides it and
/// writes the words: each true whatever the state is, and none says that anything waits there or that it matters.
module RPGGen.Core.WayClue

open System

/// A look, a search or a question put to someone.
let private finds =
    set [ Perception; Investigation; Survival; Insight; Persuasion; Intimidation; Deception ]

/// `somebody`: somebody may be heard at the place. A sound where nobody is starts a danger that nobody can meet (#383).
let private seen (somebody: bool) : (string -> string) list =
    [ fun place -> $"Fresh tracks led off from there toward {place}."
      fun place -> $"A trail of scuffs and drag marks ran off toward {place}."
      if somebody then
          fun place -> $"Faint sounds of movement carried from the direction of {place}."
      fun place -> $"A scrap of torn cloth had snagged on the way that led to {place}." ]

let private seenBack (somebody: bool) : (string -> string) list =
    [ fun place -> $"Fresh tracks led back toward {place}."
      fun place -> $"A trail of scuffs and drag marks ran back toward {place}."
      if somebody then
          fun place -> $"Faint sounds of movement carried back from {place}." ]

let private said: (string -> string -> string) list =
    [ fun name place -> $"\"I heard a commotion over toward {place},\" {name} said."
      fun name place -> $"{name} pointed the way. \"There have been noises from over at {place}.\""
      fun name place -> $"\"I saw lights moving out toward {place},\" {name} said." ]

let private saidBack: (string -> string -> string) list =
    [ fun name place -> $"\"I heard a commotion back at {place},\" {name} said."
      fun name place -> $"{name} jerked a thumb back toward {place}. \"There have been noises from back there.\""
      fun name place -> $"\"I saw lights moving back at {place},\" {name} said." ]

/// A name inside a sentence: "the Gutter-Rat".
let private inSentence (name: string) =
    if name.StartsWith("The ", StringComparison.Ordinal) then "the " + name.Substring 4
    elif name.StartsWith("A ", StringComparison.Ordinal) then "a " + name.Substring 2
    else name

/// What tells of a place on another map (#365): the road there, by where it begins and where it comes in.
let private seenFar: (string -> string -> string) list =
    [ fun road days -> $"A scrap of a road map had been left there. It showed {road}, {days}."
      fun road days -> $"Somebody had scratched directions there: {road}, {days}." ]

let private saidFar: (string -> string -> string -> string) list =
    [ fun name road days -> $"\"There was talk here of {road},\" {inSentence name} said. \"It is {days}.\""
      fun name road days -> $"{name} pointed the way. \"That would be {road}. It is {days}.\"" ]

/// `road`: "the long road from Pressing Yard to Dry Field"; `days`: "three days on foot". `beyond`: what is said of the land
/// it leads to (`Beat.Beyond`).
let farSentence (speaker: string option) (beyond: string option) (road: string) (days: string) (pick: int) : string =
    let chosen (frames: 'frame list) = frames[abs pick % frames.Length]

    match speaker, beyond with
    | Some name, Some beyond ->
        $"\"{beyond}\" {inSentence name} said. \"{road.Substring(0, 1).ToUpper()}{road.Substring 1} goes there. It is {days}.\""
    | None, Some beyond -> $"A note had been left there. It said: \"{beyond}\" Under that was {road}, {days}."
    | Some name, None -> chosen saidFar name road days
    | None, None -> chosen seenFar road days

/// The sentence: what is seen, or what a person says, and the place by its name. `back`: the party has been there.
/// `somebody`: somebody may be heard there. `pick` chooses among the frames.
let sentence (back: bool) (somebody: bool) (speaker: string option) (place: string) (pick: int) : string =
    let place = inSentence place

    let chosen (frames: 'frame list) = frames[abs pick % frames.Length]

    match speaker with
    | Some name ->
        let words = chosen (if back then saidBack else said) name place

        // "The Gutter-Rat" takes a small letter inside a sentence.
        if name.StartsWith("The ", StringComparison.Ordinal) then
            words.Replace($"\" {name}", $"\" the {name.Substring 4}")
        else
            words
    | None -> chosen (if back then seenBack somebody else seen somebody) place

/// Whether somebody may be heard at the event's place: somebody living is there, or the event needs a person or a creature.
let private hasSomebody (world: World) (beat: Beat) (place: LocationId option) =
    let isThere (person: Character) =
        person.Life <> Dead && Some person.Location = place && not (List.contains person.Id world.Party)

    let isNeeded (entry: CastEntry) =
        List.contains entry.Key beat.Needs && (entry.Kind = CastPerson || entry.Kind = CastCreature)

    world.Characters.Values |> Seq.exists isThere
    || world.Arc |> Option.exists (_.Cast >> List.exists isNeeded)

/// Whether one of the party won a look or a question among `rolls`.
let won (world: World) (rolls: RollResult list) =
    rolls
    |> List.exists (function
        | Checked(who, SkillCheck skill, _, _, true) -> List.contains who world.Party && finds.Contains skill
        | _ -> false)

/// What a won look or question tells on this page: the events that record it and its sentence. `world`: as the page's
/// dice leave it. `pages`: before this page. `asked`: the person a question was put to, who says it if they can. None
/// without a win, in a fight, on the road, or with no event left to tell of. The road to the land where the act now happens needs
/// no win (#365): nothing else there can lead the party on.
let tell
    (world: World)
    (pages: Page list)
    (rolls: RollResult list)
    (asked: Character option)
    : (Event list * string) option =
    let isWon = won world rolls

    if
        world.Combat.IsSome
        || World.isRoadside world world.PartyLocation
        || not (isWon || (World.isAbroad world && not (Dangers.holds pages world)))
    then
        None
    else
        let placeFor (own: CastEntry) =
            StoryArc.entityOf own
            |> Option.orElseWith (fun () -> StoryArc.namesake world own)
            |> Option.bind (function
                | Location place -> Some place
                | _ -> None)

        let visited = pages |> Seq.collect _.Events |> Evolve.visited

        let farRoad (own: CastEntry) = placeFor own |> Option.bind (CastMade.roadBetween world world.PartyLocation)

        // The road to another map is told of once, though somebody's words may have laid it before (#365): the map has it from then on.
        let isTold (road: CastMade.LongRoad) =
            let gate = World.placeName world road.Gate

            pages
            |> Seq.collect _.Events
            |> Seq.exists (function
                | WayFound(_, words, _) ->
                    words.Contains("the long road", StringComparison.OrdinalIgnoreCase)
                    && words.Contains(inSentence gate)
                | _ -> false)

        let mayTell own =
            match farRoad own with
            // Told by the names of the land, not by the place's own.
            | Some road -> not (isTold road)
            | None -> isWon && PlayersView.mayName pages world (placeFor own) own.Name

        world
        |> StoryArc.wayToTell mayTell
        |> Option.map (fun (beat, own) ->
            let place = placeFor own

            let back = place |> Option.exists visited.Contains

            // A creature or a foe does not point the way, nor one of the party.
            let speaker =
                asked
                |> Option.filter (fun person ->
                    person.Life <> Dead
                    && person.Location = world.PartyLocation
                    && person.Attitude <> Hostile
                    && Srd.talks person.StatBlock
                    && not (List.contains person.Id world.Party))
                |> Option.map _.Name

            let number = pages.Length

            let pick = number + StoryArc.beatKey(beat.Key).Length + own.Name.Length

            let words =
                match farRoad own with
                | Some road ->
                    let nameOf place = inSentence world.Locations[place].Name

                    let land =
                        World.regionOf road.Gate world
                        |> Option.map (fun region -> $", in {region.Name}")
                        |> Option.defaultValue ""

                    let beyond =
                        world.Arc
                        |> Option.filter (fun _ -> World.isAbroad world)
                        |> Option.bind (fun arc ->
                            StoryArc.current arc |> Option.bind (fun act -> StoryArc.turnOf (act.Number - 1) arc))
                        |> Option.bind _.Beyond

                    farSentence
                        speaker
                        beyond
                        $"the long road from {nameOf road.Near} to {nameOf road.Gate}{land}"
                        (Road.onFoot (Road.lengthOf road.Way))
                        pick
                | None -> sentence back (hasSomebody world beat place) speaker own.Name pick

            WayFound(beat.Key, words, number) :: CastMade.wayTo world back world.PartyLocation number beat, words)

/// The sentence that the page's events record, if any.
let told (events: Event list) =
    events
    |> List.tryPick (function
        | WayFound(_, words, _) -> Some words
        | _ -> None)
