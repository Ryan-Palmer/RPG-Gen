/// People the player's words name who are at another place (#622, #624, docs/design/not-here.md). The writers are told before they write
/// that one who left is not here: the log cannot follow a page that has them turn back with a thing in their hand.
module RPGGen.Core.NotHere

/// The people whom these words name, outside what is said aloud, who are alive and at another place. `players`: the world as the players
/// know it. Not one whose name somebody here shares.
let named (players: World) (input: string) : Character list =
    let told = Cues.outsideQuotes input

    let here, away =
        players.Characters.Values
        |> List.ofSeq
        |> List.partition (fun person ->
            person.Location = players.PartyLocation || List.contains person.Id players.Party)

    away
    |> List.filter (fun person ->
        person.Life <> Dead
        && not (person.Tags.Contains "hidden")
        && Names.isNamedPerson person.Name
        && PlayersView.named person.Name told
        && not (here |> List.exists (fun other -> PlayersView.named person.Name other.Name)))

let reason (person: Character) = $"{person.Name} is not here"

/// Of these people, those who left the party or ran from a fight, and have not been with it since. Nobody else: where the log has somebody at
/// another place because the party walked on, or because an answer moved them, the pages often have them there still.
let gone (pages: Page list) (people: Character list) : Character list =
    let hasGone (person: Character) (event: Event) =
        match event with
        | CompanionLeft(who, _, _)
        | CombatantLeft(who, _) -> who = person.Id
        | _ -> false

    let events = pages |> List.collect _.Events
    let people = people |> List.filter (fun person -> events |> List.exists (hasGone person))

    if people.IsEmpty then
        []
    else
        match pages with
        | [] -> []
        | first :: rest ->
            // Each page with whoever was beside the party when it ended.
            let ends =
                rest
                |> List.scan
                    (fun (_, world) page -> page, Evolve.fold world (Evolve.pageEvents page))
                    (first, Evolve.ofPages [ first ])

            let isTogether (person: Character) (world: World) =
                world.Characters.TryFind person.Id
                |> Option.exists (fun known -> known.Location = world.PartyLocation)

            people
            |> List.filter (fun person ->
                ends
                |> List.tryFindIndexBack (snd >> isTogether person)
                |> Option.bind (fun last -> List.tryItem (last + 1) ends)
                |> Option.exists (fun (parting, _) -> parting.Events |> List.exists (hasGone person)))

/// Words put to nobody but one who has gone (`gone`): what is asked of them gets no roll, and the act says that they are not here. A won
/// roll would be told as won over them (#622). Nothing is refused: the words may call them back. `players`: the world as the players know it.
let unheard (players: World) (gone: Character list) (input: string) (actions: PlannedAction list) : PlannedAction list =
    let missing =
        lazy
            (let company =
                World.present players
                |> List.filter (fun person -> person.Life = Alive && not (List.contains person.Id players.Party))

             match Addressed.answerers players company input with
             | Addressed.Only [] ->
                 named players input
                 |> List.filter (fun person ->
                     gone |> List.exists (fun other -> other.Id = person.Id) && Addressed.isPutTo person input)
             | _ -> [])

    let isTalk (kind: ActionKind) =
        match kind with
        | NoRoll _
        | Check(_, SkillCheck(Persuasion | Deception | Intimidation | Insight | Performance), _, _, _) -> true
        | _ -> false

    actions
    |> List.map (fun action ->
        if gone.IsEmpty || not (isTalk action.Kind) then
            action
        else
            match
                missing.Value
                |> List.filter (fun person -> Cues.namesSomeone person.Name (Id.character person.Id) action.Intent)
            with
            | [] -> action
            | person :: _ ->
                { action with
                    Intent = $"{action.Intent.TrimEnd('.')}, but {person.Name} is not here to answer"
                    Kind = NoRoll(reason person) })

/// A contest with nobody here to oppose it is a check at the plain difficulty (docs/design/nobody-here.md). The Interpreter must
/// name somebody, and with nobody here it names one who is away or dead, or a companion of the hero's. Whoever the player's words
/// or the act name stays: they were meant. So does a foe that a page made next door (`nextDoor`), who comes in. Hiding from
/// somebody away has its own rule at the dice (`Mechanics.act`). Of two with one name, one gone, the other opposes, a foe first; not
/// when the words are about the dead one. Two heroes who wrestle need no names. `players`: the world as the players know it.
let unopposed (players: World) (nextDoor: CharacterId list) (input: string) (actions: PlannedAction list) =
    let isMeant (action: PlannedAction) (person: Character) =
        // "The innkeeper", of "an innkeeper, witness for the other side".
        let head =
            System.Text.RegularExpressions.Regex.Split(
                person.Concept.ToLowerInvariant(),
                @"[^\p{L}\s'’-]|\b(?:of|who|that|with|from|in|at|for|and)\b"
            )
            |> Array.head
            |> Text.words
            |> Array.tryLast

        let work =
            Cues.words person.Concept
            |> Set.filter PlayersView.isRole
            |> Set.union (Option.toList head |> Set.ofList)

        [ input; action.Intent ]
        |> List.exists (fun text ->
            Cues.namesSomeone person.Name (Id.character person.Id) text
            || not (Set.intersect work (Cues.words text)).IsEmpty)

    let isOut (person: Character) = person.Location <> players.PartyLocation || person.Life = Dead

    let namesakeHere (person: Character) =
        World.present players
        |> List.sortBy (fun other -> other.Attitude <> Hostile)
        |> List.tryFind (fun other ->
            Names.nameKey other.Name = Names.nameKey person.Name
            && other.Life = Alive
            && not (
                List.contains other.Id players.Party
                || World.isCaptive other
                || World.isBound players other
                || other.Tags.Contains "hidden"
            ))

    let isNobody (action: PlannedAction) (kind: CheckKind) (person: Character) =
        let isCompanion = List.contains person.Id players.Party

        let isWrestling =
            match kind with
            | OfStrength -> true
            | _ -> false

        person.Id <> action.Actor
        && (isCompanion && not isWrestling || isOut person && kind <> SkillCheck Stealth)
        && not (isMeant action person)

    actions
    |> List.map (fun action ->
        match action.Kind with
        | Contest(kind, opponent, opposing) when not (List.contains opponent nextDoor) ->
            match players.Characters.TryFind opponent with
            | None -> action
            | Some person ->
                let isAtBody =
                    person.Life = Dead
                    && (RightTarget.ofTheDead.IsMatch input || RightTarget.ofTheDead.IsMatch action.Intent)

                match (if isOut person && not isAtBody then namesakeHere person else None) with
                | Some other ->
                    { action with
                        Kind = Contest(kind, other.Id, opposing) }
                | None when isNobody action kind person ->
                    { action with
                        Kind = Check(action.Intent, kind, Medium, Normal, None) }
                | None -> action
        | _ -> action)
