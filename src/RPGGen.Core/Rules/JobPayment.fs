/// What a job pays (#334, docs/design/jobs-in-play.md): code makes one ordinary promise when the job's quest is over, and it
/// is paid as any other (`PayPromise`, #251). The model never writes the sum.
module RPGGen.Core.JobPayment

/// What the one who asked owes the party for a job that ended so, in whole gold. The one place that says so: a party that
/// decides against them has not met the goal, and is owed nothing by them (Ryan, 24 Dec: "No pay").
let private owed (world: World) (hook: Hook) (ending: QuestStatus) =
    match ending with
    | Completed _ -> SideQuests.gold world hook.Pay
    | Failed _
    | Active -> 0

/// The promise of this job's pay. Its own id, so it is never taken for another debt.
let private promiseId (who: CharacterId) (HookKey hook) = PromiseId $"{Id.character who}-job-{hook}"

/// The story has settled this job's pay itself, so code adds none: `who` still owes the party something they promised in
/// words (the sum they agreed stands), or has paid such a promise since the job was taken; or a member's coin went up with
/// them there, on the page that ended the quest.
let private settledInWords (pages: Page list) (world: World) (who: CharacterId) (quest: QuestId) (taken: int) =
    let jobs = world.Hooks |> List.map (fun hook -> promiseId who hook.Key)

    let theirs =
        world.Promises
        |> List.filter (fun promise -> promise.From = who && not (List.contains promise.Id jobs))

    let paidSince =
        pages
        |> List.filter (fun page -> page.Number >= taken)
        |> List.collect Evolve.pageEvents
        |> List.exists (function
            | PromisePaid(id, _)
            | PromiseKept id -> theirs |> List.exists (fun promise -> promise.Id = id)
            | _ -> false)

    let paidLoose =
        pages
        |> List.indexed
        |> List.exists (fun (index, page) ->
            let ends =
                page.Events
                |> List.exists (function
                    | QuestEnded(ended, _) -> ended = quest
                    | _ -> false)

            ends
            && (let after = Evolve.ofPages (List.truncate (index + 1) pages)

                let coin =
                    page.Events
                    |> List.sumBy (function
                        | GoldChanged(who, gold) when List.contains who after.Party -> gold
                        | _ -> 0)

                coin > 0 && World.present after |> List.exists (fun person -> person.Id = who)))

    theirs |> List.exists _.Open || paidSince || paidLoose

/// The promises of pay that the jobs call for after the last of `pages`. Read from the whole story, so one that a lost step
/// left out is made after the next page. Somebody in the party owes it once they have left.
let after (pages: Page list) : Event list =
    let world = Evolve.ofPages pages

    world.Hooks
    |> List.choose (fun hook ->
        match hook.Holder, hook.Taken with
        | ContactPerson who, Some(quest, taken) when hook.Place.IsSome ->
            let id = promiseId who hook.Key

            let sum =
                World.tryQuest quest world |> Option.map (_.Status >> owed world hook) |> Option.defaultValue 0

            let canOwe =
                not (List.contains who world.Party)
                && World.tryCharacter who world |> Option.exists (fun person -> person.Life <> Dead)

            if
                sum = 0
                || not canOwe
                || world.Promises |> List.exists (fun promise -> promise.Id = id)
                || settledInWords pages world who quest taken
            then
                None
            else
                Some(
                    PromiseMade
                        { Id = id
                          From = who
                          Amount = sum
                          Item = None
                          For = $"the job \"{hook.Title}\""
                          Made = world.Clock
                          Open = true }
                )
        | _ -> None)
