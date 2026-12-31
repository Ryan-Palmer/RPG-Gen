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

/// What came of each roll to get an answer out of this person: won or lost.
let private outcomes (world: World) (person: Character) (actions: PlannedAction list) (rolls: RollResult list) =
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

/// Did the party try to get an answer out of this person on this page and win no such roll? Not Insight, which reads
/// them: what they say is still theirs.
let heldOut (world: World) (actions: PlannedAction list) (rolls: RollResult list) (person: Character) =
    let isInsight (action: PlannedAction) =
        match action.Kind with
        | Check(_, SkillCheck Insight, _, _, _)
        | Contest(SkillCheck Insight, _, _) -> true
        | _ -> false

    let results = outcomes world person (actions |> List.filter (isInsight >> not)) rolls
    not results.IsEmpty && not (List.contains true results)

/// What the party failed to notice, find, recall or read in somebody on this page: the acts whose roll was lost.
let ownLosses (world: World) (actions: PlannedAction list) (rolls: RollResult list) =
    let isOwn =
        function
        | SkillCheck(Insight | Perception | Investigation | History | Arcana | Religion | Nature | Medicine | Survival) ->
            true
        | _ -> false

    actions
    |> List.filter (fun action ->
        List.contains action.Actor world.Party
        && match action.Kind with
           | Check(_, check, _, _, _) when isOwn check ->
               rolls
               |> List.exists (function
                   | Checked(actor, rolled, _, _, false) -> actor = action.Actor && rolled = check
                   | _ -> false)
           | _ -> false)

/// Were this person's own rolls won: at least one, and every one of them.
let wonFrom (world: World) (actions: PlannedAction list) (rolls: RollResult list) (person: Character) =
    match outcomes world person actions rolls with
    | [] -> false
    | results -> List.forall id results

/// Whom the party won over on this page (#444): somebody pressed for an answer who may tell what they hide (`mayTell`),
/// every such roll against them won.
let wonOver
    (world: World)
    (pages: Page list)
    (company: Character list)
    (actions: PlannedAction list)
    (rolls: RollResult list)
    =
    mayTell pages company |> List.filter (wonFrom world actions rolls)

/// Today's pages on which the party lost a roll to get an answer out of this person (#444, docs/design/hides.md), the
/// newest first: when such a page went for what they hide, that is closed until the next day, whoever asks. No page of an
/// ask to join the party, and none of a fight. A long rest ends the day too, also one that somebody broke off in the night
/// (#338): the party has all the good of it, though the clock may still stand before midnight.
let lostToday (world: World) (pages: Page list) (person: Character) =
    let day (world: World) = World.minutes world.Clock / 1440

    let isLost (page: Page) =
        page.Round.IsNone
        && outcomes world person page.Actions page.Rolls |> List.contains false
        && not (
            page.Events
            |> List.exists (function
                | JoinRefused(who, _) -> who = person.Id
                | _ -> false)
        )

    // The day on which the page began: its own events may sleep into the next.
    let isToday (page: Page) =
        day (Evolve.ofPages (pages |> List.takeWhile (fun other -> other.Number < page.Number))) = day world

    pages
    |> List.rev
    |> Seq.takeWhile (fun page -> not (page.Events |> List.exists _.IsLongRestEnded))
    |> Seq.filter isLost
    |> Seq.takeWhile isToday
    |> List.ofSeq

/// Whom a roll only asks something, as far as code can tell (docs/design/people-tell.md): one hero's Persuasion or Insight
/// against somebody here, whom no difficulty stands for. Threats, lies and contests keep their roll. So does a foe, whoever is
/// behind an act, somebody who has held out against a roll today, and somebody with a secret who was pressed on the last page.
let mayBePlain (world: World) (pages: Page list) (company: Character list) (action: PlannedAction) =
    let lastActions = pages |> List.tryLast |> Option.map _.Actions |> Option.defaultValue []

    match action.Kind with
    | Check(_, SkillCheck(Persuasion | Insight), _, _, Some(ObstacleId target)) when
        List.contains action.Actor world.Party && not (Obstacles.holdsDc world action)
        ->
        let isBehindAnAct (person: Character) =
            world.Arc
            |> Option.exists (fun arc ->
                arc.Acts
                |> List.choose _.Front.Owner
                |> List.choose (fun owner -> StoryArc.tryCast owner arc)
                |> List.exists (fun entry -> StoryArc.entityOf entry = Some(EntityRef.Character person.Id)))

        let isDanger (person: Character) =
            Dangers.live pages world |> Option.exists (fun danger -> danger.Foe = person.Id)

        company
        |> List.tryFind (fun person -> person.Id = CharacterId target)
        |> Option.filter (fun person ->
            person.Attitude <> Hostile
            && not (isBehindAnAct person)
            && not (isDanger person)
            && (lostToday world pages person).IsEmpty
            && ((mayTell pages [ person ]).IsEmpty || (pressed world [ person ] lastActions).IsEmpty))
    | _ -> None

/// The rolls against these people are not made: they only answer.
let withPlain (world: World) (plain: Character list) (actions: PlannedAction list) =
    actions
    |> List.map (fun action ->
        match action.Kind with
        | Check(_, SkillCheck(Persuasion | Insight), _, _, Some(ObstacleId target)) when
            List.contains action.Actor world.Party
            && plain |> List.exists (fun person -> person.Id = CharacterId target)
            ->
            { action with
                Kind = NoRoll "a plain question, no roll needed" }
        | _ -> action)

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

    // Never the answer that ended a danger (#492): the roll is another act.
    let isFree (action: PlannedAction) = isAble action && action.Kind.IsNoRoll && not (Dangers.obeyed [ action ])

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

/// May this act be the asking of these people: a check or contest to get an answer out of them, or out of nobody named?
/// No song or bluff that is put to nobody.
let private mayAsk (world: World) (people: Character list) (action: PlannedAction) =
    let isOf (person: CharacterId) = people |> List.exists (fun other -> other.Id = person)

    List.contains action.Actor world.Party
    && match action.Kind with
       | Check(_, SkillCheck(Performance | Deception), _, _, None) -> false
       | Check(_, check, _, _, None) -> getsAnswers check
       | Check(_, check, _, _, Some(ObstacleId target)) -> getsAnswers check && isOf (CharacterId target)
       | Contest(check, opponent, _) -> getsAnswers check && isOf opponent
       | _ -> false

/// The dice are not asked for what the party has earned: a check or contest to get an answer out of these people, or out
/// of nobody named, needs no roll. Every other act keeps its own, a search on the same page too, and so does a song or a
/// bluff put to nobody. Of two such rolls code cannot tell which is the asking (the other may be for a ring), so both
/// stay; the truth is told whatever they say.
let withoutRoll (world: World) (asked: Asked) (actions: PlannedAction list) =
    let isAsking = mayAsk world asked.People
    let isOne = (actions |> List.filter isAsking).Length = 1

    actions
    |> List.map (fun action ->
        if isOne && isAsking action then
            { action with
                Kind = NoRoll "they have earned this answer, no roll needed" }
        else
            action)

/// Nor for what somebody has closed for today (`lostToday`): no roll is left to get it out of them.
let withClosed (world: World) (person: Character) (actions: PlannedAction list) =
    actions
    |> List.map (fun action ->
        if mayAsk world [ person ] action then
            { action with
                Kind = NoRoll "they would not tell it today" }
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
