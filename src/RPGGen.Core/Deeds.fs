/// The deed that an act's great moment waits for (docs/design/deed-turns.md): the event is told as the heroes arrive, and what
/// they do about it ends the act. Pure: whether an act is a deed is a closed question (`Engine/DeedPrompts.fs`).
module RPGGen.Core.Deeds

let words = [ "YES"; "NO" ]

/// How sure both option orders must be. A deed missed can be done again on the next page; a book closed by a small act cannot
/// be opened again.
let sure = 0.8

/// In the last act, where a deed ends the whole book. On the two spent sets every line that was to end it had 0.98 or more, and the
/// highest of the others 0.79; in play, calming an animal that the danger held had 0.83 to 0.90 and closed a book.
let sureOfTheEnd = 0.95

let isDeed (isLast: bool) (odds: Map<string, float> option list) =
    Odds.allAtLeast (if isLast then sureOfTheEnd else sure) words "YES" odds

/// What the heroes may act on now.
type Facing =
    {
        Act: Act
        IsLast: bool
        /// The great moment, told at the place where they stand.
        Told: Beat option
        /// Those here who own one of the story's dangers. In the last act they are enough without the moment.
        Owners: Character list
    }

let private isOver (how: Faced) =
    match how with
    | Faced.Deed(_, _, _, cameOff) -> cameOff
    | Faced.Fought(won, _) -> won
    | Faced.Left
    | Faced.NothingLeft -> false

let private isFailed (how: Faced) =
    match how with
    | Faced.Deed(_, _, _, cameOff) -> not cameOff
    | Faced.Fought(won, _) -> not won
    | Faced.Left
    | Faced.NothingLeft -> false

/// The pages of this act on which the heroes tried and nothing came off.
let failedPages (world: World) (act: int) : int list =
    world.Faced
    |> List.filter (fun (number, _, _) -> number = act)
    |> List.groupBy (fun (_, page, _) -> page)
    |> List.filter (fun (_, met) ->
        let hows = met |> List.map (fun (_, _, how) -> how)
        hows |> List.exists isFailed && not (hows |> List.exists isOver))
    |> List.map fst

/// The people who own one of the story's dangers, of any act, whom a deed can still be done to and who stand before the party.
let private ownersHere (world: World) (arc: Arc) : Character list =
    let dealt = StoryArc.dealtWith world

    arc.Acts
    |> List.choose _.Front.Owner
    |> List.distinct
    |> List.choose (StoryArc.characterOf arc >> Option.bind (fun id -> World.tryCharacter id world))
    |> List.filter (fun person ->
        person.Life <> Dead
        && person.Location = world.PartyLocation
        && not (person.Tags.Contains "hidden")
        && not (List.contains person.Id world.Party)
        && not (world.Bound.ContainsKey person.Id)
        && not (dealt.Contains person.Id))

/// The people whom the moment is about, but for the heroes.
let private neededPeople (world: World) (arc: Arc) (moment: OpenMoment) : CharacterId list =
    StoryArc.tryBeat moment.Beat arc
    |> Option.map (fun beat -> beat.Needs |> List.choose (StoryArc.characterOf arc))
    |> Option.defaultValue []
    |> List.filter (fun id -> not (List.contains id world.Party))

/// The owner of an act's danger, while they are alive and no deed has dealt with them.
let private ownerAtLarge (world: World) (arc: Arc) (act: Act) : Character option =
    act.Front.Owner
    |> Option.bind (StoryArc.characterOf arc)
    |> Option.bind (fun id -> World.tryCharacter id world)
    |> Option.filter (fun owner -> owner.Life <> Dead && not ((StoryArc.dealtWith world).Contains owner.Id))

/// A thing that the moment is about is still there to act on.
let private thingWaits (world: World) (arc: Arc) (moment: OpenMoment) : bool =
    StoryArc.tryBeat moment.Beat arc
    |> Option.map (fun beat -> beat.Needs |> List.choose (fun key -> StoryArc.tryCast key arc))
    |> Option.defaultValue []
    |> List.exists (fun entry ->
        match StoryArc.entityOf entry with
        | Some(EntityRef.Item _) -> not (StoryArc.gone world entry)
        | _ -> false)

/// The moment is before the heroes: they stand where it was told. The last act's goes with them: it waits however long that takes,
/// its people may walk off and its thing be carried away, and where it needs only a place there may be nothing left there to act on.
let private isBefore (world: World) (isLast: bool) (moment: OpenMoment) = isLast || StoryArc.isAtMoment world moment

/// What stands before the heroes that a deed may settle: the act's great moment where it was told, and in the last act, once
/// all but one of its smaller events are over, whoever owns a danger, wherever they are. None in a campaign file's story.
let facing (world: World) : Facing option =
    match world.Arc with
    | Some arc when arc.Closed.IsNone && not (StoryArc.fromFile arc) ->
        StoryArc.current arc
        |> Option.bind (fun act ->
            let isLast = arc.Acts |> List.forall (fun other -> other.Number <= act.Number)

            let told =
                world.Moment
                |> Option.filter (fun moment -> moment.Act = act.Number && isBefore world isLast moment)
                |> Option.bind (fun moment -> StoryArc.tryBeat moment.Beat arc)

            let smaller = StoryArc.beatsOf act.Number arc |> List.filter (fun beat -> not beat.Turn)
            let over = smaller |> List.filter (StoryArc.waiting >> not) |> List.length

            // Not by an opened turning point: an owner met early must not close a book whose smaller events still wait.
            let isInReach = world.Moment.IsSome || (act.Detailed && over >= StoryArc.nodesForTurn world act)

            let owners = ownersHere world arc

            if told.IsNone && (not isLast || not isInReach || owners.IsEmpty) then
                None
            else
                Some
                    { Act = act
                      IsLast = isLast
                      Told = told
                      Owners = owners })
    | _ -> None

/// Whether an act was tried, and whether its own roll came off: no other roll of the page counts. None: nothing was tried.
let cameOff (action: PlannedAction) (rolls: RollResult list) : bool option =
    let isStopped (roll: RollResult) =
        match roll with
        | Refused _
        | Skipped _ -> true
        | _ -> false

    match action.Kind with
    | TakeRest _
    | Impossible _
    | Help _
    | Dodge _
    | Flee _
    | Yield _
    | Breathe _ -> None
    | _ when rolls |> List.exists isStopped -> None
    | _ ->
        let results =
            rolls
            |> List.choose (fun roll ->
                match roll with
                | Checked(who, _, _, _, success) when who = action.Actor -> Some success
                // Against the actor's spell or feature.
                | Checked(_, SavingThrow _, _, _, saved) -> Some(not saved)
                | Contested(who, _, _, _, actorWins) when who = action.Actor -> Some actorWins
                | Attacked(who, _, _, _, _, hit, _, _) when who = action.Actor -> Some hit
                | _ -> None)

        Some(results.IsEmpty || List.contains true results)

let private helpWords =
    System.Text.RegularExpressions.Regex(
        @"\b(?:help|assist|aid|support)(?:s|ing|ed)?\s+(?!(?:of|from|by)\b)((?:\S+\s*){1,2})",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
    )

/// Whether an act only helps another hero, who acts on this page too: then theirs is the deed, by their roll. Code reads it, as the
/// question took both such lines of its blind set for deeds.
let isHelping (world: World) (acting: CharacterId list) (action: PlannedAction) : bool =
    let others =
        acting
        |> List.distinct
        |> List.filter ((<>) action.Actor)
        |> List.choose (fun id -> World.tryCharacter id world)

    helpWords.Matches action.Intent
    |> Seq.exists (fun found ->
        others
        |> List.exists (fun other -> Cues.namesSomeone other.Name (Id.character other.Id) found.Groups[1].Value))

/// The heroes' acts of a round of a fight that may be a deed: not a blow, and a roll of the hero's own came off, with none that failed.
/// `turns`: each one's rolls. An act without a roll settles nothing while the foes go on striking.
let wonInRound
    (world: World)
    (orders: PlannedAction list)
    (turns: (CharacterId * RollResult list) list)
    : PlannedAction list =
    let own (who: CharacterId) =
        turns
        |> List.filter (fun (actor, _) -> actor = who)
        |> List.collect snd
        |> List.choose (function
            | Checked(actor, (SkillCheck _ | AbilityCheck _), _, _, success) when actor = who -> Some success
            | Contested(actor, _, _, _, actorWins) when actor = who -> Some actorWins
            | _ -> None)

    let acting = orders |> List.map _.Actor

    orders
    |> List.filter (fun action ->
        let rolled = own action.Actor

        (action.Kind.IsCheck || action.Kind.IsContest)
        && List.contains action.Actor world.Party
        && not (isHelping world acting action)
        && not rolled.IsEmpty
        && List.forall id rolled)

/// Whom an act is done to, of those who own a danger: its target, or the one its words name.
let doneTo (owners: Character list) (action: PlannedAction) : CharacterId option =
    let aimed =
        match action.Kind with
        | Attack(target, _)
        | Contest(_, target, _) -> [ target ]
        | Cast(_, targets) -> targets
        | UseFeature(_, target) -> Option.toList target
        | _ -> []

    owners
    |> List.tryFind (fun owner ->
        List.contains owner.Id aimed || Cues.namesSomeone owner.Name (Id.character owner.Id) action.Intent)
    |> Option.map _.Id

/// How a page at the moment ended the act.
type End =
    | CameOff
    | AtAPrice

type Verdict =
    {
        Act: int
        Met: Faced list
        /// None: the act goes on.
        End: End option
    }

/// A deed that came off was done to this one.
let settles (who: CharacterId) (verdict: Verdict) =
    verdict.Met
    |> List.exists (function
        | Faced.Deed(_, _, Some owner, true) -> owner = who
        | _ -> false)

/// What the page's deeds come to: one that came off ends the act, and so does the third page of failed ones. `gone`: a lost
/// fight left no foe to try again on.
let verdict (world: World) (page: int) (act: int) (gone: bool) (met: Faced list) : Verdict option =
    if met.IsEmpty then
        None
    else
        let failed = failedPages world act |> List.filter ((<>) page) |> List.length

        Some
            { Act = act
              Met = met
              End =
                if met |> List.exists isOver then Some CameOff
                elif met |> List.exists isFailed && (gone || failed + 1 >= StoryArc.tries) then Some AtAPrice
                else None }

let events (arc: Arc) (page: int) (verdict: Verdict) : Event list =
    [ for how in verdict.Met do
          MomentFaced(verdict.Act, page, how)
      if verdict.End.IsSome then
          yield! StoryArc.ended arc page verdict.Act ]

type private Ended =
    {
        /// The world as the fight began.
        Start: World
        /// Everybody who was in it against the party, whoever fell or fled on the way too.
        Foes: Set<CharacterId>
        How: FightEnd
    }

let private foesOf (world: World) : Set<CharacterId> =
    match world.Combat with
    | None -> Set.empty
    | Some fight ->
        Set.ofList
            [ for combatant in fight.Order do
                  if combatant.Side = FoeSide then
                      combatant.Id
              yield! fight.Fled |> Option.defaultValue [] ]

/// The fights that end on these round pages. One page may begin a fight and end it, and another may follow at once.
/// `start`: the world before them, where a fight may be on already.
let private fightsEnded (start: World) (rounds: Page list) : Ended list =
    let step (world: World, (began: World, foes: Set<CharacterId>), ended: Ended list) (event: Event) =
        let next = Evolve.evolve world event

        match event with
        | FightBegan _ -> next, (world, foesOf next), ended
        | FightEnded how ->
            next,
            (began, foes),
            { Start = began
              Foes = foes
              How = how }
            :: ended
        | _ -> next, (began, Set.union foes (foesOf next)), ended

    let _, _, ended =
        rounds |> List.collect Evolve.pageEvents |> List.fold step (start, (start, foesOf start), [])

    List.rev ended

/// One ended fight as a try at the open moment, and whether it left nobody to try again on. None: it was not there, or had
/// nothing to do with it.
let private asTry (world: World) (fight: Ended) : (int * bool * Faced) option =
    facing fight.Start
    |> Option.bind (fun facing ->
        let isAgainstOwner = facing.Owners |> List.exists (fun owner -> fight.Foes.Contains owner.Id)

        let isAgainstNeeded =
            Option.map2 (neededPeople fight.Start) fight.Start.Arc fight.Start.Moment
            |> Option.exists (List.exists fight.Foes.Contains)

        // While the owner of the last act's danger is at large, whoever only serves them does not end a book by falling.
        let atLarge =
            if facing.IsLast then
                fight.Start.Arc |> Option.bind (fun arc -> ownerAtLarge fight.Start arc facing.Act)
            else
                None

        // Robbers paid off have nothing to do with the story, unless they are the ones it is about.
        let isAboutIt =
            match atLarge with
            | Some owner -> fight.Foes.Contains owner.Id
            | None when facing.IsLast ->
                // A foe whom the event names may fall while the thing at stake is as it was.
                let waits =
                    Option.map2 (thingWaits fight.Start) fight.Start.Arc fight.Start.Moment
                    |> Option.defaultValue false

                isAgainstOwner || isAgainstNeeded && not waits
            | None -> isAgainstOwner || isAgainstNeeded

        let isHere (foe: CharacterId) =
            World.tryCharacter foe world
            |> Option.exists (fun foe -> foe.Life <> Dead && foe.Location = fight.Start.PartyLocation)

        // The last moment may have gone with the party (`isBefore`): whom they meet on the way has nothing to do with it either.
        let isThere = fight.Start.Moment |> Option.exists (StoryArc.isAtMoment fight.Start)

        if not isAboutIt && (facing.IsLast || fight.How.IsBoughtOff || not isThere) then
            None
        else
            Some(
                facing.Act.Number,
                fight.How.IsBoughtOff || not (fight.Foes |> Set.exists isHere),
                Faced.Fought(fight.How.IsWon || fight.How.IsRouted, Set.toList fight.Foes)
            ))

/// The fights at the moment that have ended since the last ordinary page, read on the next one, as an act never ends on a round.
/// `pages`: before this one.
let afterFight (world: World) (pages: Page list) : Verdict option =
    // The page of a fall is no ordinary page either.
    let isFall =
        pages |> List.tryLast |> Option.exists (fun last -> last.Round.IsNone)
        && Aftermath.outsidePlot pages

    let played = if isFall then List.truncate (pages.Length - 1) pages else pages
    let rounds = played |> List.rev |> List.takeWhile _.Round.IsSome |> List.rev

    match world.Arc |> Option.bind StoryArc.current with
    | Some act when not rounds.IsEmpty ->
        let start = Evolve.ofPages (List.truncate (played.Length - rounds.Length) played)

        let tries =
            fightsEnded start rounds
            |> List.choose (asTry world)
            |> List.filter (fun (number, _, _) -> number = act.Number)

        verdict
            world
            pages.Length
            act.Number
            (tries |> List.exists (fun (_, gone, _) -> gone))
            (tries |> List.map (fun (_, _, how) -> how))
    | _ -> None

/// The fight at the moment that no page has read (`pages`: up to the last): a journey asks nothing about deeds.
let unread (pages: Page list) : Event list =
    match List.tryLast pages with
    | Some last when
        last.Round.IsNone
        && not (
            Evolve.pageEvents last
            |> List.exists (function
                | MomentFaced(_, _, Faced.Fought _) -> true
                | _ -> false)
        )
        ->
        let earlier = List.truncate (pages.Length - 1) pages
        let before = Evolve.ofPages earlier

        match before.Arc, afterFight before earlier with
        | Some arc, Some verdict -> events arc last.Number verdict
        | _ -> []
    | _ -> []

/// The act's end after a page with no deed that ended it (`world`: after the page): the heroes have left an earlier act's moment, or nothing
/// that it needed is left to act on. The last act's waits for them, wherever they go, and while the owner of its danger is at large.
let without (world: World) (page: int) : Event list =
    match world.Arc, world.Moment with
    | Some arc, Some moment when arc.Closed.IsNone && world.Combat.IsNone ->
        let isLast = arc.Acts |> List.forall (fun act -> act.Number <= moment.Act)

        let ownerIsLeft =
            isLast && StoryArc.tryAct moment.Act arc |> Option.bind (ownerAtLarge world arc) |> Option.isSome

        let needed =
            StoryArc.tryBeat moment.Beat arc
            |> Option.map (fun beat -> beat.Needs |> List.choose (fun key -> StoryArc.tryCast key arc))
            |> Option.defaultValue []
            |> List.filter (fun entry ->
                match StoryArc.entityOf entry with
                | Some(EntityRef.Character _)
                | Some(EntityRef.Item _) -> true
                | _ -> false)

        let ends how = MomentFaced(moment.Act, page, how) :: StoryArc.ended arc page moment.Act

        if
            page > moment.Page
            && not needed.IsEmpty
            && not ownerIsLeft
            && needed |> List.forall (StoryArc.gone world)
        then
            ends Faced.NothingLeft
        elif not isLast && not (StoryArc.isAtMoment world moment) then
            ends Faced.Left
        else
            []
    | _ -> []

/// Those who owned a danger that the heroes' own deed ended (for the next book): whom a deed that came off was done to, or who fell
/// in a won fight, and the last act's own when a deed settled that act.
let beaten (world: World) : Set<CharacterId> =
    match world.Arc with
    | None -> Set.empty
    | Some arc ->
        let last = arc.Acts |> List.tryLast

        let settled =
            last
            |> Option.filter (fun act ->
                world.Faced |> List.exists (fun (number, _, how) -> number = act.Number && isOver how))

        let owner (act: Act) = act.Front.Owner |> Option.bind (StoryArc.characterOf arc)

        let owners = arc.Acts |> List.choose owner |> Set.ofList

        Set.intersect owners (StoryArc.dealtWith world)
        |> Set.union (settled |> Option.bind owner |> Option.toList |> Set.ofList)

/// How an act went for the heroes by what they did at its great moment. None: it goes on, or it ended without them.
let wentWell (world: World) (act: int) : bool option =
    let met = world.Faced |> List.choose (fun (number, _, how) -> if number = act then Some how else None)
    let isEnded = world.Arc |> Option.bind (StoryArc.tryAct act) |> Option.exists _.Ended.IsSome

    if not isEnded then None
    elif met |> List.exists isOver then Some true
    elif met |> List.exists isFailed then Some false
    else None

/// What the heroes did at an act's great moment and what came of it, for the pages after. None: the log has nothing of it.
let told (world: World) (act: int) : string option =
    let name (id: CharacterId) = World.tryCharacter id world |> Option.map _.Name |> Option.defaultValue "somebody"
    let met = world.Faced |> List.choose (fun (number, _, how) -> if number = act then Some how else None)
    let isEnded = world.Arc |> Option.bind (StoryArc.tryAct act) |> Option.exists _.Ended.IsSome

    let tried (how: Faced) =
        match how with
        | Faced.Deed(who, what, _, _) -> Some $"{what.Trim().TrimEnd('.')} ({name who})"
        | Faced.Fought(_, foes) ->
            let against = foes |> List.map name |> List.distinct |> String.concat ", "
            Some $"they fought {against}"
        | Faced.Left
        | Faced.NothingLeft -> None

    let line (hows: Faced list) = hows |> List.choose tried |> List.distinct |> String.concat "; "

    match met |> List.filter isOver, met |> List.filter isFailed, List.tryLast met with
    | (_ :: _ as over), _, _ -> Some $"{line over}. It came off."
    | [], [], Some Faced.Left -> Some "The party went away and left it as it was."
    | [], failed, Some Faced.Left -> Some $"{line failed}. It failed, and then the party went away."
    | [], [], Some Faced.NothingLeft -> Some "It was over before the party did anything about it."
    | [], (_ :: _ as failed), _ when isEnded -> Some $"{line failed}. It failed, and that had its price."
    | _ -> None
