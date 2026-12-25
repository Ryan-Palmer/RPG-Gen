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

/// Those of these people whose own secret the dice may open (#444, docs/design/hides.md): nobody of the story's arc, so that
/// one won roll does not open the main plot.
let mayTell (pages: Page list) (company: Character list) =
    let ofArc = PlayersView.ofArc pages
    company |> List.filter (fun person -> not (ofArc.Contains(EntityRef.Character person.Id)))

/// Whom the party won over on this page (#444): somebody pressed for an answer who may tell what they hide (`mayTell`),
/// every such roll against them won.
let wonOver
    (world: World)
    (pages: Page list)
    (company: Character list)
    (actions: PlannedAction list)
    (rolls: RollResult list)
    =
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

    mayTell pages company
    |> List.filter (fun person ->
        match results person with
        | [] -> false
        | results -> List.forall id results)

/// The page's actions with a roll to get out of this person what the words go for (#444), when none is there: a Persuasion
/// check at Medium in place of the asker's act without a roll. `planned`: the Interpreter's own answer, which says whether it was a threat or a lie,
/// and by whom, though the roll check took its roll away.
let withRoll (world: World) (person: Character) (planned: PlannedAction list) (actions: PlannedAction list) =
    let isAble (action: PlannedAction) =
        List.contains action.Actor world.Party
        && world.Characters.TryFind action.Actor |> Option.exists Sheet.canAct

    let meant =
        planned
        |> List.filter isAble
        |> List.tryPick (fun action ->
            match action.Kind with
            | Check(_, check, _, _, _)
            | Contest(check, _, _) when getsAnswers check -> Some(action.Actor, check)
            | _ -> None)

    let isFree (action: PlannedAction) = isAble action && action.Kind.IsNoRoll

    let asker =
        meant
        |> Option.map fst
        |> Option.orElse (actions |> List.tryFind isFree |> Option.map _.Actor)
        |> Option.orElse (actions |> List.tryFind isAble |> Option.map _.Actor)

    match asker with
    | None -> actions
    | Some asker ->
        let check = meant |> Option.map snd |> Option.defaultValue (SkillCheck Persuasion)

        let roll =
            Check(
                $"to get out of {person.Name} what they hide",
                check,
                Medium,
                Normal,
                Some(ObstacleId(Id.character person.Id))
            )

        match actions |> List.tryFindIndex (fun action -> isFree action && action.Actor = asker) with
        | Some index -> actions |> List.updateAt index { actions[index] with Kind = roll }
        | None ->
            actions
            @ [ { Actor = asker
                  Intent = $"presses {person.Name} for an answer"
                  Kind = roll } ]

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
