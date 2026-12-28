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

/// The sentence: what is seen, or what a person says, and the place by its name. `back`: the party has been there.
/// `somebody`: somebody may be heard there. `pick` chooses among the frames.
let sentence (back: bool) (somebody: bool) (speaker: string option) (place: string) (pick: int) : string =
    let place =
        if place.StartsWith("The ", StringComparison.Ordinal) then "the " + place.Substring 4
        elif place.StartsWith("A ", StringComparison.Ordinal) then "a " + place.Substring 2
        else place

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
/// without a win, in a fight, on the road, or with no event left to tell of.
let tell
    (world: World)
    (pages: Page list)
    (rolls: RollResult list)
    (asked: Character option)
    : (Event list * string) option =
    if world.Combat.IsSome || World.isRoadside world world.PartyLocation || not (won world rolls) then
        None
    else
        let placeFor (own: CastEntry) =
            StoryArc.entityOf own
            |> Option.orElseWith (fun () -> StoryArc.namesake world own)
            |> Option.bind (function
                | Location place -> Some place
                | _ -> None)

        world
        |> StoryArc.wayToTell (fun own -> PlayersView.mayName pages world (placeFor own) own.Name)
        |> Option.map (fun (beat, own) ->
            let visited = pages |> Seq.collect _.Events |> Evolve.visited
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

            let words =
                sentence
                    back
                    (hasSomebody world beat place)
                    speaker
                    own.Name
                    (number + StoryArc.beatKey(beat.Key).Length + own.Name.Length)

            WayFound(beat.Key, words, number) :: CastMade.wayTo world back world.PartyLocation number beat, words)

/// The sentence that the page's events record, if any.
let told (events: Event list) =
    events
    |> List.tryPick (function
        | WayFound(_, words, _) -> Some words
        | _ -> None)
