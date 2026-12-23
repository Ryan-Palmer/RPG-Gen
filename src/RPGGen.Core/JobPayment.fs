/// What a side quest pays (#334, docs/design/side-quests-in-play.md section 6): code makes one ordinary promise when the
/// job is done, and the promise is paid as any other (`PayPromise`, #251). The model never writes the sum.
module RPGGen.Core.JobPayment

/// Whole gold for each level of the party's highest member, for the whole party (Ryan, 22 Dec; to be tuned in play).
let goldPerLevel (pay: JobPay) =
    match pay with
    | Unpaid -> 0
    | Small -> 5
    | Fair -> 15
    | Rich -> 40

/// What this world's party earns for a job, in whole gold.
let gold (world: World) (pay: JobPay) =
    let level = world.Party |> List.choose world.Characters.TryFind |> List.map _.Level |> List.fold max 1

    goldPerLevel pay * level

/// A promise's coin is in copper until #329 lands.
let private copper (gold: int) = gold * 100

/// The promise of this job's pay, from whoever the party returns to. Its own id, so it is never taken for another debt.
let promiseId (who: CharacterId) (SideKey side) = PromiseId $"{Id.character who}-job-{side}"

let private giver (side: SideQuest) =
    match side.HandIn with
    | Some(ContactPerson who) -> Some who
    | Some(ContactPlace _)
    | None -> None

/// The job's own promise, open or not.
let private promiseOf (world: World) (side: SideQuest) =
    giver side
    |> Option.bind (fun who -> world.Promises |> List.tryFind (fun promise -> promise.Id = promiseId who side.Key))

/// The story has settled this job's pay itself, so code adds none: `who` still owes the party something they promised in
/// words (the sum they agreed stands), or has paid such a promise since the job was taken; or a member's coin went up
/// with them there, on the last page or the page that finished the quest.
let private settledInWords (pages: Page list) (world: World) (side: SideQuest) (taken: int) (who: CharacterId) =
    let jobs =
        world.Sides
        |> List.choose (fun other -> giver other |> Option.map (fun giver -> promiseId giver other.Key))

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

    let last = pages |> List.tryLast |> Option.map _.Number

    let paidLoose =
        pages
        |> List.indexed
        |> List.exists (fun (index, page) ->
            let finishes =
                page.Events
                |> List.exists (function
                    | QuestEnded(quest, Completed _) -> quest = side.Quest
                    | _ -> false)

            (Some page.Number = last || finishes)
            && (let after = Evolve.ofPages (List.truncate (index + 1) pages)

                let coin =
                    page.Events
                    |> List.sumBy (function
                        | GoldChanged(member', cp) when List.contains member' after.Party -> cp
                        | _ -> 0)

                coin > 0 && World.present after |> List.exists (fun person -> person.Id = who)))

    theirs |> List.exists _.Open || paidSince || paidLoose

/// What code does about the jobs' pay after page `page`. `world`: after it, with what the step made of the side quests
/// (`SideQuests.reached`, `SideQuests.after`). A job settled on this page is owed, by a person outside the party; a job
/// whose pay was handed over is over, with no question asked; and a job whose quest failed is owed nothing more.
let after (pages: Page list) (world: World) (page: int) : Event list =
    world.Sides
    |> List.collect (fun side ->
        let hook = world.Hooks |> List.tryFind (fun hook -> hook.Key = side.Hook)

        match side.Stage, promiseOf world side, giver side, hook with
        | SideReturning settled, None, Some who, Some({ Taken = Some(_, taken) } as hook) when settled = page ->
            let sum = gold world hook.Pay

            if sum = 0 || List.contains who world.Party || settledInWords pages world side taken who then
                []
            else
                [ PromiseMade
                      { Id = promiseId who side.Key
                        From = who
                        Cp = copper sum
                        Item = None
                        For = $"the job \"{hook.Title}\""
                        Made = world.Clock
                        Open = true } ]
        | SideReturning _, Some promise, _, _ when not promise.Open ->
            SideQuests.reached side page (List.last side.Beats)
        | SideEnded(_, QuestOver), Some promise, _, _ when promise.Open -> [ PromiseLapsed promise.Id ]
        | _ -> [])
