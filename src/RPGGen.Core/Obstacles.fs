/// Sticky DCs (#135, docs/design/sticky-dcs.md): the same thing keeps its DC. The first skill or ability check rolled
/// against a person, a thing or an exit stores its difficulty for that kind of check (`DcSet`); a later check of the
/// kind against it rolls at the stored difficulty, whatever the Interpreter picks, until the thing changes
/// (`DcsForgotten`). Code owns the number; the Interpreter only says what the check is against, and only among the
/// things here that the player's words name or that already hold a DC.
module RPGGen.Core.Obstacles

/// Something here a check can be made against: the id the Interpreter writes, the key its DCs are stored under, and
/// the words that name it.
type Candidate =
    { Id: ObstacleId
      Obstacle: Obstacle
      Names: string }

/// An exit as an obstacle: the two places it joins, in id order.
let way (first: LocationId) (second: LocationId) = if first <= second then Way(first, second) else Way(second, first)

/// Words of an exit's label that say how one goes, not what the way is ("climb the stairs", "walk back through the
/// market"): they never name the exit. Labels in the saved runs are mostly such phrases.
let private goingWords =
    set
        [ "climb"
          "climbs"
          "climbing"
          "walk"
          "walks"
          "walking"
          "descend"
          "descends"
          "descending"
          "ascend"
          "ascends"
          "ascending"
          "step"
          "steps"
          "stepping"
          "return"
          "returns"
          "returning"
          "follow"
          "follows"
          "following"
          "run"
          "runs"
          "running"
          "sprint"
          "scramble"
          "ride"
          "head"
          "heads"
          "heading"
          "lead"
          "leads"
          "leading"
          "back"
          "down"
          "out"
          "into"
          "onto"
          "from"
          "toward"
          "towards"
          "through"
          "along"
          "across"
          "forward"
          "over"
          "under"
          "way"
          "short"
          "long" ]

/// The words that name an exit: its label without the going words, each also without a plural s ("doors" is named
/// by "the door"), and the name of the place it leads to.
let private exitNames (world: World) (exit: Exit) =
    let label =
        Cues.words exit.Label
        |> Set.filter (fun word -> not (goingWords.Contains word))
        |> Set.toList
        |> List.collect (fun word ->
            if word.Length > 3 && word.EndsWith "s" then
                [ word; word.Substring(0, word.Length - 1) ]
            else
                [ word ])

    let destination = world.Locations.TryFind exit.To |> Option.map _.Name |> Option.toList
    String.concat " " (label @ destination)

/// What is here to make a check against: the people who are not of the party and not dead, the things lying here,
/// and the exits the players can see (by the id of the place each leads to). Not the place itself: in the saved dev
/// runs the checks of one kind in one place are mostly against different things (spikes/phase6/sticky_dcs.fsx). Not
/// what someone carries.
let here (world: World) : Candidate list =
    let people =
        World.present world
        |> List.filter (fun character -> character.Kind = NonPlayer && character.Life <> Dead)
        |> List.map (fun character ->
            { Id = ObstacleId(Id.character character.Id)
              Obstacle = Person character.Id
              Names = character.Name })

    let things =
        World.itemsAt world.PartyLocation world
        |> List.filter (fun item -> not (item.Tags.Contains "destroyed"))
        |> List.map (fun item ->
            { Id = ObstacleId(Id.item item.Id)
              Obstacle = Thing item.Id
              Names = item.Name })

    let exits =
        world.Locations.TryFind world.PartyLocation
        |> Option.map _.Exits
        |> Option.defaultValue []
        |> List.filter (fun exit -> not (exit.Tags.Contains "hidden") && exit.To <> world.PartyLocation)
        |> List.distinctBy _.To
        |> List.map (fun exit ->
            { Id = ObstacleId(Id.location exit.To)
              Obstacle = way world.PartyLocation exit.To
              Names = exitNames world exit })

    people @ things @ exits

/// Do the words name this candidate (Cues.namesSomeone: its id, or a whole name word of 3+ letters)?
let private names (words: string) (candidate: Candidate) =
    Cues.namesSomeone candidate.Names (Id.obstacle candidate.Id) words

/// The ids the Interpreter may give as what a check is against: the things here that the player's words name, and
/// the things here that already hold a DC ("Bram climbs up after her" names no cliff, but the cliff's DC is set).
/// None on most turns, and then the schema has no `against` field and the request is the one it was before #135.
let offered (world: World) (input: string) =
    let holdsDc (candidate: Candidate) = world.Dcs |> List.exists (fun held -> held.Against = candidate.Obstacle)

    here world
    |> List.filter (fun candidate -> names input candidate || holdsDc candidate)
    |> List.map _.Id

/// The difficulty set for this kind of check against the obstacle, if one is.
let stored (dcs: SetDc list) (against: Obstacle) (check: CheckKind) =
    dcs
    |> List.tryFind (fun held -> held.Against = against && held.Check = check)
    |> Option.map _.Difficulty

/// The obstacle a check's `against` means: something here, for a skill or ability check. A saving throw resists
/// something that happens to the character; its DC is not the thing's.
let private target (world: World) (check: CheckKind) (against: ObstacleId option) =
    match check, against with
    | (SkillCheck _ | AbilityCheck _), Some id -> here world |> List.tryFind (fun candidate -> candidate.Id = id)
    | _ -> None

/// The Interpreter's actions with `against` checked and stored DCs applied, and how many checks kept a DC already
/// set and how many of those the Interpreter had given another difficulty. Run before any roll decision
/// (Mechanics.settleTrivial, the roll check), so a lock set at Medium is not opened by a later "very easy".
/// - `against` stays only on a skill or ability check, for something here that the action's words name (its intent,
///   and the player's line when it is the only action); otherwise it is dropped. The id enum forces some id, and a
///   wrong one would give a wrong DC.
/// - The difficulty becomes the one stored for that thing and kind of check, or the one an earlier action on this
///   page gave it (two members trying the same thing on one page roll against one DC).
let settle (world: World) (input: string) (actions: PlannedAction list) =
    let alone = actions.Length = 1

    let step (dcs: SetDc list, kept: int, changed: int) (action: PlannedAction) =
        match action.Kind with
        | Check(reason, check, difficulty, advantage, Some id) ->
            let words = if alone then action.Intent + " " + input else action.Intent

            match target world check (Some id) |> Option.filter (names words) with
            | None ->
                { action with
                    Kind = Check(reason, check, difficulty, advantage, None) },
                (dcs, kept, changed)
            | Some candidate ->
                match stored dcs candidate.Obstacle check with
                | Some held ->
                    { action with
                        Kind = Check(reason, check, held, advantage, Some id) },
                    (dcs, kept + 1, changed + (if held = difficulty then 0 else 1))
                // A very easy check never rolls (Mechanics.settleTrivial), so it sets nothing.
                | None when difficulty = VeryEasy -> action, (dcs, kept, changed)
                | None ->
                    action,
                    (dcs
                     @ [ { Against = candidate.Obstacle
                           Check = check
                           Difficulty = difficulty } ],
                     kept,
                     changed)
        | _ -> action, (dcs, kept, changed)

    let settled, (_, kept, changed) = actions |> List.mapFold step (world.Dcs, 0, 0)
    settled, kept, changed

/// Is this a check against something that already holds a DC for its kind? Such a check always rolls: the roll check
/// (Mechanics.rollCheckCandidate) must not ask whether an Easy one needs a roll, or a lock failed at DC 10 would open
/// on the retry with no dice.
let holdsDc (world: World) (action: PlannedAction) =
    match action.Kind with
    | Check(_, check, _, _, against) ->
        target world check against
        |> Option.exists (fun candidate -> (stored world.Dcs candidate.Obstacle check).IsSome)
    | _ -> false

/// Does the check stick to something here (a stored DC stands for it, or its roll sets one)? Such a check takes the
/// story's DC bias (#154) at the roll, on the stored pick, not on the action (`Mechanics.biasDc`).
let sticks (world: World) (check: CheckKind) (against: ObstacleId option) = (target world check against).IsSome

/// The difficulty a check rolls at, and the event that stores it: the stored one for what it is against, or the
/// asked one, which then stands for later checks. No obstacle (None, a saving throw, an id that is not here): the
/// asked difficulty and no event.
let rolling (world: World) (check: CheckKind) (asked: Difficulty) (against: ObstacleId option) =
    match target world check against with
    | None -> asked, []
    | Some candidate ->
        match stored world.Dcs candidate.Obstacle check with
        | Some held -> held, []
        | None ->
            asked,
            [ DcSet
                  { Against = candidate.Obstacle
                    Check = check
                    Difficulty = asked } ]

/// Does the event change the obstacle? Then its DCs no longer hold (the guard is alerted, the door is barred, the
/// chest is carried off). When in doubt it counts: a forgotten DC only means the Interpreter picks again.
let changes (obstacle: Obstacle) (event: Event) =
    let entity (target: EntityRef) =
        match obstacle, target with
        | Person who, Character id -> id = who
        | Thing item, Item id -> id = item
        | Way(one, other), Location id -> id = one || id = other
        | _ -> false

    match obstacle, event with
    | Person who, AttitudeChanged(changed, _)
    | Person who, LifeChanged(changed, _)
    | Person who, ConditionAdded(changed, _, _)
    | Person who, ConditionRemoved(changed, _)
    | Person who, CharacterMoved(changed, _) -> changed = who
    | Thing item, ItemTransferred(changed, _)
    | Thing item, ItemDestroyed(changed, _) -> changed = item
    | Way _, ExitAdded(from, exit) -> way from exit.To = obstacle
    | _, TagSet(target, _)
    | _, TagRemoved(target, _)
    | _, DescriptionUpdated(target, _) -> entity target
    | _ -> false

/// The `DcsForgotten` events a page ends with: one for each obstacle with a DC in `world` (the world after the
/// page) that one of the page's events changes. A DC set on the page is forgotten too when the page changes the
/// thing: the lock that was picked is not the lock it was.
let forgotten (world: World) (events: Event list) =
    world.Dcs
    |> List.map _.Against
    |> List.distinct
    |> List.filter (fun obstacle -> events |> List.exists (changes obstacle))
    |> List.map DcsForgotten
