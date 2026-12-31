/// Sticky DCs (#135, docs/design/sticky-dcs.md): the same thing keeps its DC. What a check is against is a side
/// question after the Interpreter (the target question, Ryan 11 Dec): its answer is one id of everything here (the
/// things, the exits, the place itself, the people and creatures) or "none". The first skill or ability check rolled
/// against a thing, an exit or the place stores its difficulty for that skill (`DcSet`); a later check of the skill
/// against it rolls at the stored difficulty, whatever the Interpreter picks, until it changes (`DcsForgotten`). A
/// check against a person or a creature stores nothing: its DC is fresh every time (Ryan, 11 Dec), and its tie is
/// kept on the action only to be measured.
module RPGGen.Core.Obstacles

/// Something here a check can be made against: the id the target question offers, the key its DCs are stored under,
/// and the words that show it in the question.
type Candidate =
    { Id: ObstacleId
      Obstacle: Obstacle
      Label: string }

/// The target question's answer for no target.
[<Literal>]
let noTarget = "none"

/// An exit as an obstacle: the two places it joins, in id order.
let way (first: LocationId) (second: LocationId) = if first <= second then Way(first, second) else Way(second, first)

/// What is here to make a check against: the things lying here, the exits the players can see (by the id of the
/// place each leads to), the place itself, and the characters here (people and creatures, the party's other members
/// too). Not what someone carries.
let here (world: World) : Candidate list =
    let things =
        World.itemsAt world.PartyLocation world
        |> List.filter (fun item -> not (item.Tags.Contains "destroyed"))
        |> List.map (fun item ->
            { Id = ObstacleId(Id.item item.Id)
              Obstacle = Thing item.Id
              Label = $"{item.Name}: {item.Description}" })

    let exits =
        world.Locations.TryFind world.PartyLocation
        |> Option.map _.Exits
        |> Option.defaultValue []
        |> List.filter (fun exit -> not (exit.Tags.Contains "hidden") && exit.To <> world.PartyLocation)
        |> List.distinctBy _.To
        |> List.map (fun exit ->
            let place =
                world.Locations.TryFind exit.To |> Option.map _.Name |> Option.defaultValue (Id.location exit.To)

            { Id = ObstacleId(Id.location exit.To)
              Obstacle = way world.PartyLocation exit.To
              Label = $"the way to {place}: {exit.Label}" })

    let place =
        world.Locations.TryFind world.PartyLocation
        |> Option.map (fun location ->
            { Id = ObstacleId(Id.location location.Id)
              Obstacle = Scene location.Id
              Label = $"this place, {location.Name}: {location.Description}" })
        |> Option.toList

    let characters =
        World.present world
        |> List.map (fun character ->
            { Id = ObstacleId(Id.character character.Id)
              Obstacle = Person character.Id
              Label = $"{character.Name}: {character.Concept}" })

    things @ exits @ place @ characters
    |> List.distinctBy _.Id
    |> List.filter (fun candidate -> Id.obstacle candidate.Id <> noTarget)

/// Does a check against this obstacle keep its DC? A thing, an exit or the place does; a person or a creature does
/// not (Ryan, 11 Dec).
let keepsDc (obstacle: Obstacle) =
    match obstacle with
    | Person _ -> false
    | Thing _
    | Way _
    | Scene _ -> true

/// The difficulty set for this kind of check against the obstacle, if one is.
let private stored (dcs: SetDc list) (against: Obstacle) (check: CheckKind) =
    dcs
    |> List.tryFind (fun held -> held.Against = against && held.Check = check)
    |> Option.map _.Difficulty

/// Can the players see this candidate: not a person (outside the party) or thing tagged hidden (#247: the Interpreter
/// passes its view's world, where what the arc made and no page named is tagged hidden too).
let private seen (world: World) (candidate: Candidate) =
    match candidate.Obstacle with
    | Person id ->
        List.contains id world.Party
        || world.Characters.TryFind id |> Option.exists (fun person -> not (person.Tags.Contains "hidden"))
    | Thing id -> world.Items.TryFind id |> Option.exists (fun item -> not (item.Tags.Contains "hidden"))
    | Way _
    | Scene _ -> true

/// The candidates the target question offers for an action: everything here the players can see but the actor, for a
/// skill or ability check only (a saving throw resists something that happens to the character; its DC is not the
/// thing's). Empty: no question.
let offered (world: World) (action: PlannedAction) =
    match action.Kind with
    | Check(_, (SkillCheck _ | AbilityCheck _), _, _, _) ->
        here world
        |> List.filter (fun candidate -> candidate.Obstacle <> Person action.Actor && seen world candidate)
    | _ -> []

/// The target question's answer as an `against`: one of the offered ids, or None for "none" or anything else.
let tie (offered: Candidate list) (answer: string) =
    offered |> List.tryFind (fun candidate -> Id.obstacle candidate.Id = answer) |> Option.map _.Id

/// The obstacle a check's `against` means: something here, for a skill or ability check. Code refuses a tie to
/// anything else (something that is not here, a saving throw).
let private target (world: World) (check: CheckKind) (against: ObstacleId option) =
    match check, against with
    | (SkillCheck _ | AbilityCheck _), Some id -> here world |> List.tryFind (fun candidate -> candidate.Id = id)
    | _ -> None

/// The obstacle a check's `against` means, when it keeps a DC (not a person or a creature).
let private keeping (world: World) (check: CheckKind) (against: ObstacleId option) =
    target world check against |> Option.filter (fun candidate -> keepsDc candidate.Obstacle)

/// The actions with `against` checked and stored DCs applied, and how many checks kept a DC already set and how many
/// of those the Interpreter had given another difficulty. Run after the target question and before any roll decision
/// (Mechanics.settleTrivial, the roll check), so a lock set at Medium is not opened by a later "very easy".
/// - `against` stays only on a skill or ability check, for something here; otherwise it is dropped.
/// - For a thing, an exit or the place, the difficulty becomes the one stored for it and that skill, or the one an
///   earlier action on this page gave it (two members trying the same thing on one page roll against one DC). A tie
///   to a person or a creature stays on the action, and its difficulty is the Interpreter's.
let settle (world: World) (actions: PlannedAction list) =
    let step (dcs: SetDc list, kept: int, changed: int) (action: PlannedAction) =
        match action.Kind with
        | Check(reason, check, difficulty, advantage, Some id) ->
            match target world check (Some id) with
            | None ->
                { action with
                    Kind = Check(reason, check, difficulty, advantage, None) },
                (dcs, kept, changed)
            | Some candidate when not (keepsDc candidate.Obstacle) -> action, (dcs, kept, changed)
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
        keeping world check against
        |> Option.exists (fun candidate -> (stored world.Dcs candidate.Obstacle check).IsSome)
    | _ -> false

/// Does the check stick to something here (a stored DC stands for it, or its roll sets one)? Such a check takes the
/// story's DC bias (#154) at the roll, on the stored pick, not on the action (`Mechanics.biasDc`).
let sticks (world: World) (check: CheckKind) (against: ObstacleId option) = (keeping world check against).IsSome

/// The difficulty a check rolls at, and the event that stores it: the stored one for what it is against, or the
/// asked one, which then stands for later checks. No obstacle (None, a saving throw, an id that is not here): the
/// asked difficulty and no event; so for a person or a creature.
let rolling (world: World) (check: CheckKind) (asked: Difficulty) (against: ObstacleId option) =
    match keeping world check against with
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

/// Does the event change the obstacle? Then its DCs no longer hold (the door is barred, the chest is carried off).
/// When in doubt it counts: a forgotten DC only means the Interpreter picks again.
let changes (obstacle: Obstacle) (event: Event) =
    let entity (target: EntityRef) =
        match obstacle, target with
        | Thing item, Item id -> id = item
        | Way(one, other), Location id -> id = one || id = other
        | Scene place, Location id -> id = place
        | _ -> false

    match obstacle, event with
    | Thing item, ItemTransferred(changed, _)
    | Thing item, ItemDestroyed(changed, _) -> changed = item
    | Way _, ExitAdded(from, exit) -> way from exit.To = obstacle
    | _, TagSet(target, _)
    | _, TagRemoved(target, _)
    | _, DescriptionUpdated(target, _) -> entity target
    | _ -> false

/// The locks that the page opened (#584): a won roll was against a locked thing here, and the page then took something out of it, so it is open. The
/// answer often forgot to say so. A chest heaved onto a cart takes nothing out. Won Sleight of Hand on it is its lock picked, and won strength its lock
/// or lid forced, with nothing taken yet too. The act must say so, for a hand is as quick at a trap, or at palming the whole box. `before`: the world before the page; `after`: with
/// `events`, the page's.
let opened (before: World) (played: (PlannedAction * RollResult list) list) (events: Event list) (after: World) =
    let isTakenFrom container =
        events
        |> List.exists (function
            | ItemTransferred(item, toward) ->
                toward <> InContainer container
                && before.Items.TryFind item |> Option.exists (fun inside -> inside.Holder = InContainer container)
            | _ -> false)

    let isPicking (action: PlannedAction) reason check =
        let says words = (Cues.wholeWords words).IsMatch $"{action.Intent} {reason}"

        match check with
        | SkillCheck SleightOfHand ->
            says [ "unlock(?:s|ing)?" ]
            || (says [ "lock" ] && says [ "pick(?:s|ing)?"; "open(?:s|ing)?"; "works?" ])
        | AbilityCheck Strength
        | SkillCheck Athletics ->
            let breaks =
                [ "smash(?:es|ing)?"; "break(?:s|ing)?"; "bash(?:es|ing)?"; "pr(?:y|ies|ying)"; "pris(?:es?|ing)" ]

            let forces =
                [ "forc(?:es?|ing)"
                  "wrench(?:es|ing)?"
                  "lever(?:s|ing)?"
                  "heav(?:es?|ing)"
                  "kick(?:s|ing)?"
                  "lift(?:s|ing)?"
                  "tear(?:s|ing)?"
                  "rip(?:s|ping)?"
                  "pull(?:s|ing)?"
                  "crack(?:s|ing)?" ]

            not (says [ "shut"; "closed" ])
            && (says breaks
                || says [ "open(?:s|ing)?" ]
                || (says forces && says [ "lock"; "lid"; "hasp"; "padlock"; "catch" ]))
        | _ -> false

    played
    |> List.choose (fun (action, rolls) ->
        match action.Kind with
        | Check(reason, check, _, _, against) when
            rolls
            |> List.exists (function
                | Checked(_, _, _, _, won) -> won
                | _ -> false)
            ->
            target before check against
            |> Option.map (fun candidate -> candidate, isPicking action reason check)
        | _ -> None)
    |> List.choose (fun (candidate, isPicked) ->
        match candidate.Obstacle with
        | Thing item when
            seen before candidate
            && (isPicked || isTakenFrom item)
            // Not when the page locks it again.
            && not (List.contains (TagSet(EntityRef.Item item, "locked")) events)
            && after.Items.TryFind item |> Option.exists _.Tags.Contains("locked")
            ->
            Some(TagRemoved(EntityRef.Item item, "locked"))
        | _ -> None)
    |> List.distinct

/// The `DcsForgotten` events a page ends with: one for each obstacle with a DC in `world` (the world after the
/// page) that one of the page's events changes. A DC set on the page is forgotten too when the page changes the
/// thing: the lock that was picked is not the lock it was.
let forgotten (world: World) (events: Event list) =
    world.Dcs
    |> List.map _.Against
    |> List.distinct
    |> List.filter (fun obstacle -> events |> List.exists (changes obstacle))
    |> List.map DcsForgotten
