/// A truth the party has earned and no page has told yet (#507, docs/design/earned-told.md): whose telling it is once they
/// ask for it, the roll that may not hide it, and the lore that may not give it away unread.
module RPGGen.Core.Truths

/// The truth that the player's words ask for, and who may tell it.
type Asked =
    { Truth: string
      People: Character list }

/// Skills that get an answer out of somebody.
let private getsAnswers =
    function
    | SkillCheck(Persuasion | Deception | Intimidation | Performance | Insight) -> true
    | _ -> false

/// Whom the player's words press for an answer, by the rolls: a party member's check or contest to get an answer out of
/// somebody here. They were spoken to, whoever else is there (the crew, not the bell-ringer beside them).
let pressed (world: World) (company: Character list) (actions: PlannedAction list) =
    let targets =
        actions
        |> List.filter (fun action -> List.contains action.Actor world.Party)
        |> List.choose (fun action ->
            match action.Kind with
            | Check(_, check, _, _, Some(ObstacleId target)) when getsAnswers check -> Some(CharacterId target)
            | Contest(check, opponent, _) when getsAnswers check -> Some opponent
            | _ -> None)

    company |> List.filter (fun person -> List.contains person.Id targets)

/// The dice are not asked for what the party has earned: a check or contest to get an answer out of these people, or out
/// of nobody named, needs no roll. Every other act keeps its own, a search on the same page too, and so does a song or a
/// bluff put to nobody. Of two such rolls code cannot tell which is the asking (the other may be for a ring), so both
/// stay; the truth is told whatever they say.
let withoutRoll (world: World) (asked: Asked) (actions: PlannedAction list) =
    let tells (person: CharacterId) = asked.People |> List.exists (fun teller -> teller.Id = person)

    let mayBeTheAsking (action: PlannedAction) =
        List.contains action.Actor world.Party
        && match action.Kind with
           | Check(_, SkillCheck(Performance | Deception), _, _, None) -> false
           | Check(_, check, _, _, None) -> getsAnswers check
           | Check(_, check, _, _, Some(ObstacleId target)) -> getsAnswers check && tells (CharacterId target)
           | Contest(check, opponent, _) -> getsAnswers check && tells opponent
           | _ -> false

    let isOne = (actions |> List.filter mayBeTheAsking).Length = 1

    actions
    |> List.map (fun action ->
        if isOne && mayBeTheAsking action then
            { action with
                Kind = NoRoll "they have earned this answer, no roll needed" }
        else
            action)

/// The ask with only those of `mayAnswer` as its tellers; None when nobody of them is left.
let whoStillTells (mayAnswer: Character list) (asked: Asked) =
    match
        asked.People
        |> List.filter (fun teller -> mayAnswer |> List.exists (fun person -> person.Id = teller.Id))
    with
    | [] -> None
    | people -> Some { asked with People = people }

/// The Resolver's ops without the lore and the facts that copy a waiting truth: code writes the lore, once a page has told
/// it. With the lore closed, Gemma wrote the truth as a fact on 18 of 80 pages.
let withoutLore (world: World) (waiting: string list) (ops: Op list) =
    let tellers = waiting |> List.map (Copies.givesAway world)
    let givesAway text = tellers |> List.exists (fun gives -> gives text)

    ops
    |> List.partition (function
        | AddLore text -> not (givesAway text)
        | SetFact(key, value) -> not (givesAway value || givesAway (key.Replace('-', ' ')))
        | _ -> true)

/// Where the one who can tell an earned truth (#380) stands for the next page. Nobody is brought to the party.
type Teller =
    /// With the party.
    | IsHere of Character
    /// A page has shown them; they are at this place.
    | IsAt of Character * place: string
    /// No page has shown them, and the party is in their place, or at the scene that needs them.
    | MayBeHere of CastEntry
    /// No page has shown them: the party may hear of them, and of their place if the plan has one.
    | HearOf of CastEntry * place: string option

/// The main story's beat with this truth, and who knows it.
let private knownBeat (world: World) (truth: string) =
    world.Arc
    |> Option.bind (fun arc ->
        arc.Beats
        |> List.tryPick (fun beat ->
            match beat.Truth, beat.Knows with
            | Some held, Some knower when held = truth ->
                arc.Cast
                |> List.tryFind (fun entry -> entry.Key = knower.Who)
                |> Option.map (fun entry -> arc, beat, knower, entry)
            | _ -> None))

/// The one who did what this truth tells, if the plan says that they did and they are in the world.
let culprit (world: World) (truth: string) : CharacterId option =
    match knownBeat world truth with
    | Some(_, _, knower, { Bound = Some(Character id, _) }) when knower.IsBehind -> Some id
    | _ -> None

/// Who can tell this earned truth, and where they are for the party. None: nobody, they are dead, or they travel with the
/// party.
let teller (pages: Page list) (world: World) (truth: string) : Teller option =
    knownBeat world truth
    |> Option.bind (fun (arc, beat, knower, entry) ->
        let placeOf key = arc.Cast |> List.tryFind (fun other -> other.Key = key && other.Kind = CastPlace)

        // Where the plan has them, or else where the beat happens.
        let planned =
            knower.At |> Option.bind placeOf |> Option.orElseWith (fun () -> beat.Needs |> List.tryPick placeOf)

        let isAtScene =
            StoryArc.nextTurn world |> Option.exists (fun next -> next.Key = beat.Key)
            && List.contains entry.Key beat.Needs

        let unmet (place: string option) isTheirs =
            if isTheirs || isAtScene then MayBeHere entry else HearOf(entry, place)

        match entry.Bound with
        | Some(Character id, _) ->
            match world.Characters.TryFind id with
            | Some person when person.Life = Dead || List.contains id world.Party -> None
            | None -> None
            | Some person ->
                let isHere = person.Location = world.PartyLocation
                let place = world.Locations.TryFind person.Location |> Option.map _.Name

                let isShown = (PlayersView.world pages world).Characters[id].Tags.Contains "hidden" |> not

                match isShown, isHere, place with
                | true, true, _ -> Some(IsHere person)
                | true, false, Some place -> Some(IsAt(person, place))
                | true, false, None -> None
                | false, _, _ -> Some(unmet place isHere)
        | Some _ -> None
        | None ->
            let isTheirs = planned |> Option.exists (StoryArc.present world)
            Some(unmet (planned |> Option.map _.Name) isTheirs))
