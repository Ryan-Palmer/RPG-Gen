/// What code sees to at the place of an open job (#334, docs/design/jobs-in-play.md section 3a), read from the pages since the
/// party took it. Somebody there stands in the way: the first page that begins at the place is theirs to answer, and until
/// it is over the goal cannot be met. What gives the trouble away is told by code, and a failed look never hides it.
module RPGGen.Core.JobVisit

/// An open job whose goal cannot be met yet: `By` has not been heard.
type Held =
    { Quest: QuestId
      Thing: Item option
      By: CharacterId }

/// The open jobs with a place, each with its quest and the page it was taken on.
let private openJobs (world: World) =
    world.Hooks
    |> List.choose (fun hook ->
        match hook.Place, hook.Taken with
        | Some place, Some(quest, taken) when World.isOpenJob world hook -> Some(place, quest, taken)
        | _ -> None)

/// Each page after page `taken`, and whether the party was at `place` when it began and when it ended.
let private visits (pages: Page list) (place: JobPlace) (taken: int) =
    let ends =
        pages
        |> List.scan
            (fun at page ->
                Evolve.pageEvents page
                |> List.fold
                    (fun at event ->
                        match event with
                        | StoryBegan(_, start) -> Some start
                        | PartyMoved(toward, _) -> Some toward
                        | _ -> at)
                    at)
            None
        |> List.map ((=) (Some place.At))

    List.zip pages (List.pairwise ends) |> List.filter (fun (page, _) -> page.Number > taken)

/// The party has walked in on a page after they took the job, so what is in view there has been told.
let private walkedIn (pages: Page list) (place: JobPlace) (taken: int) =
    visits pages place taken |> List.exists (snd >> snd)

/// Whoever is against the goal has had their page: one began at the place, after the party had walked in.
let private heard (pages: Page list) (place: JobPlace) (taken: int) =
    let sinceWalkingIn = visits pages place taken |> List.skipWhile (snd >> snd >> not)
    sinceWalkingIn.Length > 1

/// Can they stand in the way: at the place, able to act, and not one of the party?
let private canStand (world: World) (place: JobPlace) =
    not (List.contains place.Against world.Party)
    && World.tryCharacter place.Against world
       |> Option.exists (fun person -> person.Location = place.At && Sheet.canAct person)

/// The open jobs whose goal the next page cannot meet. `world`: after the last of `pages`.
let held (world: World) (pages: Page list) : Held list =
    openJobs world
    |> List.filter (fun (place, _, taken) -> canStand world place && not (heard pages place taken))
    |> List.map (fun (place, quest, _) ->
        { Quest = quest
          Thing = place.Thing |> Option.bind world.Items.TryFind
          By = place.Against })

/// Who answers the party on the next page, whoever they speak to: the party is at a job's place, has seen it, and has not
/// heard the one who is against the goal. Nobody in a fight.
let speaker (world: World) (pages: Page list) : Character option =
    if world.Combat.IsSome then
        None
    else
        openJobs world
        |> List.tryPick (fun (place, _, taken) ->
            if
                place.At = world.PartyLocation
                && canStand world place
                && walkedIn pages place taken
                && not (heard pages place taken)
            then
                World.tryCharacter place.Against world
            else
                None)

/// Why the rules refuse `op` while a goal is held. `takerOf`: whose hands or pack a target is.
let refused (takerOf: string -> CharacterId option) (world: World) (held: Held list) (op: Op) : string option =
    let toParty (Destination target) = takerOf target |> Option.exists (fun who -> List.contains who world.Party)

    let why (held: Held) =
        let name =
            World.tryCharacter held.By world |> Option.map _.Name |> Option.defaultValue (Id.character held.By)

        $"{name} stands in the way and the party has not heard them out: the goal is not met on this page, and nobody hands over or finds what it is about; leave this out"

    held
    |> List.tryFind (fun held ->
        match op, held.Thing with
        | CompleteQuest(quest, _), _ -> quest = held.Quest
        | TransferItem(item, target), Some thing -> item = thing.Id && toParty target
        // A second one made, under a shorter name.
        | CreateItem made, Some thing ->
            let words = Objects.words made.Name

            not words.IsEmpty && Set.isSubset words (Objects.words thing.Name) && toParty made.Destination
        | _ -> false)
    |> Option.map why

let private isLook =
    function
    | SkillCheck(Perception | Investigation) -> true
    | _ -> false

/// Did a member of the party look, on a page with these rolls, and was it a success?
let private looks (world: World) (rolls: RollResult list) =
    rolls
    |> List.choose (function
        | Checked(who, check, _, _, success) when isLook check && List.contains who world.Party -> Some success
        | _ -> None)

/// The jobs at the party's place whose sign the players have been told of. `world`: after the last of `pages`.
let private known (world: World) (pages: Page list) =
    openJobs world
    |> List.filter (fun (place, _, taken) ->
        place.At = world.PartyLocation
        && if place.InView then
               walkedIn pages place taken
           else
               visits pages place taken
               |> List.exists (fun (page, (began, _)) -> began && looks world page.Rolls |> List.contains true))

/// What is plain to see on the next page, since the players have been told of it: no failed look hides it.
let inSight (world: World) (pages: Page list) : string list =
    known world pages |> List.map (fun (place, _, _) -> place.Shown)

/// What code tells on a page: what gives the trouble away, when the party walks in, or finds it by a good look, or looks
/// again and rolls badly. `before`: the world after the last of `pages`; `after`: at the end of the page.
let told (before: World) (pages: Page list) (after: World) (rolls: RollResult list) : string list =
    if before.Combat.IsSome || after.Combat.IsSome then
        []
    else
        let known = known before pages |> List.map (fun (place, _, _) -> place.At)
        let looks = looks before rolls

        openJobs before
        |> List.choose (fun (place, _, _) ->
            let isKnown = List.contains place.At known
            let began = place.At = before.PartyLocation

            if place.InView && not isKnown && place.At = after.PartyLocation then
                Some $"In plain view there: {place.Shown}"
            elif not place.InView && not isKnown && began && List.contains true looks then
                Some $"The look finds this: {place.Shown}"
            elif isKnown && began && List.contains false looks && not (List.contains true looks) then
                Some $"Still in plain view: {place.Shown}"
            else
                None)
