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

/// Of these people, those for whom an act of this page was refused as they are not here, by whatever rule.
let refusedFor (rolls: RollResult list) (people: Character list) =
    people
    |> List.filter (fun person ->
        rolls
        |> List.exists (function
            | Refused(_, why) -> why.EndsWith(reason person)
            | _ -> false))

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
