/// A thing of the story's plan that lies where the party stands and that no page has shown (evening 5, docs/design/there-to-find.md). The
/// Resolver has it in its list of things here, and is told that the players have never heard of it.
module RPGGen.Core.ThereToFind

/// The things of the story's plan that lie here unseen. A job's own are told as the party comes (`JobVisit`).
let private unseen (pages: Page list) (world: World) : Item list =
    let ofJobs =
        world.Hooks
        |> List.choose _.Place
        |> List.collect (fun place -> Option.toList place.Thing @ Option.toList place.Carried)

    match
        World.plannedThings world
        |> List.filter (fun item ->
            item.Holder = InLocation world.PartyLocation
            && not (item.Tags.Contains "destroyed")
            && not (List.contains item.Id ofJobs))
    with
    | [] -> []
    | things ->
        let seen = PlayersView.seen pages "" world
        things |> List.filter (fun item -> not (PlayersView.showsItem seen item.Id))

/// The one thing that lies here to be found, where one of the party has won a look or a feat of strength. With two such things code cannot
/// tell which. `before`: the world before the dice.
let here (pages: Page list) (before: World) (rolls: RollResult list) : Item option =
    let isWon =
        rolls
        |> List.exists (function
            | Checked(who,
                      (SkillCheck(Investigation | Perception | Survival | Athletics) | AbilityCheck Strength),
                      _,
                      _,
                      true) -> List.contains who before.Party
            | _ -> false)

    if before.Combat.IsSome || not isWon then
        None
    else
        match unseen pages before with
        | [ item ] when PlayersView.mayName pages before None item.Name -> Some item
        | _ -> None
