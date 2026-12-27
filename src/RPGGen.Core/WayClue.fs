/// A won look or question tells the party the way to an event (#469, docs/design/way-to-event.md). Code decides it and
/// writes the words: each true whatever the state is, and none says that anything waits there or that it matters.
module RPGGen.Core.WayClue

open System

/// A look, a search or a question put to someone.
let private finds =
    set [ Perception; Investigation; Survival; Insight; Persuasion; Intimidation; Deception ]

let private seen: (string -> string) list =
    [ fun place -> $"Fresh tracks led off from there toward {place}."
      fun place -> $"A trail of scuffs and drag marks ran off toward {place}."
      fun place -> $"Faint sounds of movement carried from the direction of {place}."
      fun place -> $"A scrap of torn cloth had snagged on the way that led to {place}." ]

let private seenBack: (string -> string) list =
    [ fun place -> $"Fresh tracks led back toward {place}."
      fun place -> $"A trail of scuffs and drag marks ran back toward {place}."
      fun place -> $"Faint sounds of movement carried back from {place}." ]

let private said: (string -> string -> string) list =
    [ fun name place -> $"\"I heard a commotion over toward {place},\" {name} said."
      fun name place -> $"{name} pointed the way. \"There have been noises from over at {place}.\""
      fun name place -> $"\"I saw lights moving out toward {place},\" {name} said." ]

let private saidBack: (string -> string -> string) list =
    [ fun name place -> $"\"I heard a commotion back at {place},\" {name} said."
      fun name place -> $"{name} jerked a thumb over one shoulder. \"There have been noises from back at {place}.\""
      fun name place -> $"\"I saw lights moving back at {place},\" {name} said." ]

/// The sentence: what is seen, or what a person says, and the place by its name. `back`: the party has been there.
/// `pick` chooses among the frames.
let sentence (back: bool) (speaker: string option) (place: string) (pick: int) : string =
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
    | None -> chosen (if back then seenBack else seen) place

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
                sentence back speaker own.Name (number + StoryArc.beatKey(beat.Key).Length + own.Name.Length)

            WayFound(beat.Key, words, number) :: CastMade.wayTo world back world.PartyLocation number beat, words)

/// The sentence that the page's events record, if any.
let told (events: Event list) =
    events
    |> List.tryPick (function
        | WayFound(_, words, _) -> Some words
        | _ -> None)

/// What somebody sees or hears of a way.
let private signs =
    set
        [ "track"
          "tracks"
          "trail"
          "scuff"
          "scuffs"
          "drag"
          "mark"
          "marks"
          "print"
          "prints"
          "footprint"
          "footprints"
          "sound"
          "sounds"
          "noise"
          "noises"
          "movement"
          "footstep"
          "footsteps"
          "cloth"
          "scrap"
          "light"
          "lights"
          "commotion" ]

/// Words that point along a way.
let private directions =
    set [ "toward"; "towards"; "from"; "direction"; "back"; "led"; "leads"; "leading"; "way"; "path"; "at" ]

/// Whether the text tells of a way to the place, not only of the place (#550): a sentence that names it points along a
/// way, and it or the one before has a sign of one. Chosen on the saved pages that told a way (docs/design/way-to-event.md).
let tells (place: CastEntry) (text: string) =
    let name =
        if place.Name.StartsWith("The ", StringComparison.OrdinalIgnoreCase) then
            place.Name.Substring 4
        else
            place.Name

    // The place's own words are no sign: "Lights' Path" names a place and points nowhere.
    let holds (words: Set<string>) (sentence: string) =
        let own = sentence.Replace(name, "", StringComparison.OrdinalIgnoreCase).ToLowerInvariant()

        Text.RegularExpressions.Regex.Matches(own, "[a-z]+")
        |> Seq.exists (fun word -> words.Contains word.Value)

    "" :: List.ofArray (Text.RegularExpressions.Regex.Split(text, "(?<=[.!?][\"\u201D']?)\\s+"))
    |> List.pairwise
    |> List.exists (fun (before, own) ->
        StoryArc.namesPlace place own && holds directions own && (holds signs own || holds signs before))
