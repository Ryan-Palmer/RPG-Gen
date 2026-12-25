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

/// Whom the party won over on this page (#444, docs/design/hides.md): somebody pressed for an answer, every such roll
/// against them won.
let wonOver (world: World) (company: Character list) (actions: PlannedAction list) (rolls: RollResult list) =
    let results (person: Character) =
        actions
        |> List.filter (fun action -> pressed world [ person ] [ action ] |> List.isEmpty |> not)
        |> List.collect (fun action ->
            rolls
            |> List.choose (function
                | Checked(actor, check, _, _, success) when
                    actor = action.Actor
                    && (match action.Kind with
                        | Check(_, asked, _, _, _) -> asked = check
                        | _ -> false)
                    ->
                    Some success
                | Contested(actor, _, opponent, _, actorWins) when
                    actor = action.Actor && opponent = person.Id && action.Kind.IsContest
                    ->
                    Some actorWins
                | _ -> None))

    company
    |> List.filter (fun person ->
        match results person with
        | [] -> false
        | results -> List.forall id results)

/// What the people here hide and nobody has won out of them (#444): in this build of the test, a notebook secret without
/// clues that names its person.
let hiddenBy (world: World) (people: Character list) =
    world.Notebook.Secrets
    |> List.filter (fun secret -> secret.Clues.IsEmpty && secret.EarnedOn.IsNone)
    |> List.choose (fun secret ->
        people
        |> List.tryFind (fun person -> PlayersView.named person.Name secret.Truth)
        |> Option.map (fun person ->
            { Truth = secret.Truth
              People = [ person ] }))

/// The notebook once this truth is earned on page `number`.
let earn (number: int) (asked: Asked) (notebook: DmNotebook) =
    { notebook with
        Secrets =
            notebook.Secrets
            |> List.map (fun secret ->
                if secret.Truth = asked.Truth then { secret with EarnedOn = Some number } else secret) }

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
