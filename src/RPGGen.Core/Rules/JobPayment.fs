/// What a job pays (#334, docs/design/jobs-in-play.md): code makes one ordinary promise when the job's quest is over, and it
/// is paid as any other (`PayPromise`, #251). The model never writes the sum.
module RPGGen.Core.JobPayment

/// The pay of an open job, as agreed when the party took it.
type Terms =
    {
        Quest: QuestId
        Asker: CharacterId
        /// In whole gold, for the party as it was then.
        Sum: int
        /// What the asker has given of it so far.
        Given: int
        /// Their promises from before the job: other debts.
        Older: Set<PromiseId>
    }

/// This coin is the pay of the job, whole or so near it that it is the whole: a sum shared out may be a coin or two short, and
/// may be given whole to each hero. More than that is no pay of this job.
let isWhole (world: World) (sum: int) (before: int) (gold: int64) =
    let sum = int64 sum
    let given = gold + int64 before

    gold > 0L
    && gold <= sum * int64 world.Party.Length
    && (given * 10L >= sum * 9L || given >= sum - int64 world.Party.Length)

let isWholePay (world: World) (terms: Terms) (gold: int64) = isWhole world terms.Sum terms.Given gold

/// The same for the pay of a job that is only on offer.
let isWholeOffer (world: World) (sum: int) (gold: int64) = isWhole world sum 0 gold

/// What a job on offer would pay, for each whose asker is here: an answer may pay for it as the party agrees. No quest yet.
let onOffer (world: World) : (CharacterId * int) list =
    world.Hooks
    |> List.choose (fun hook ->
        match hook.Holder, hook.Taken with
        | ContactPerson who, None when
            hook.Place.IsSome && World.present world |> List.exists (fun person -> person.Id = who)
            ->
            Some(who, SideQuests.gold world hook.Pay)
        | _ -> None)

/// The page speaks of this person, by any of their names.
let private isTold (page: Page) (person: Character) =
    not (Set.isEmpty (Set.intersect (Objects.words person.Name) (Objects.words page.Beat)))

/// What the party sold `who` on this page, in gold: a job's own thing is no sale. None when a thing has no known price.
let private soldTo (who: CharacterId) (events: Event list) (after: World) : int option =
    let ofJobs = after.Hooks |> List.choose (_.Place >> Option.bind _.Thing)

    (Some 0, events)
    ||> List.fold (fun sum event ->
        match sum, event with
        | Some sum, ItemTransferred(item, taker) when taker = HeldBy who && not (List.contains item ofJobs) ->
            after.Items.TryFind item
            |> Option.bind (fun item ->
                match Worth.treasure item with
                | 0 -> Worth.toBuy item
                | worth -> Some worth)
            |> Option.map ((+) sum)
        | _ -> sum)

/// The coin that this page brought the party from `who`, who was there and spoken of, over the price of what the party
/// sold them.
let private givenOn (who: CharacterId) (older: Set<PromiseId>) (page: Page) (after: World) =
    let events = Evolve.pageEvents page

    let isHere = World.present after |> List.exists (fun person -> person.Id = who && isTold page person)

    match soldTo who events after with
    | Some price when isHere ->
        events
        |> List.sumBy (function
            | GoldChanged(member', gold) when List.contains member' after.Party -> gold
            | PromisePaid(id, gold) when older.Contains id -> -gold
            | _ -> 0)
        |> fun coin -> max 0 (coin - price)
    | _ -> 0

let private termsOf (steps: (Page * World) list) (hook: Hook) : Terms option =
    match hook.Holder, hook.Taken with
    | ContactPerson who, Some(quest, taken) when hook.Place.IsSome ->
        steps
        |> List.tryFind (fun (page, _) -> page.Number = taken)
        |> Option.map (fun (_, atTaking) ->
            let older =
                atTaking.Promises |> List.filter (fun promise -> promise.From = who) |> List.map _.Id |> Set.ofList

            { Quest = quest
              Asker = who
              Sum = SideQuests.gold atTaking hook.Pay
              Given =
                steps
                |> List.filter (fun (page, after) -> page.Number >= taken && World.isOpenJob after hook)
                |> List.sumBy (fun (page, after) -> givenOn who older page after)
              Older = older })
    | _ -> None

let private stepsOf (pages: Page list) =
    pages
    |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    |> List.tail
    |> List.zip pages

/// The terms of the jobs that are open after the last of `pages`.
let terms (pages: Page list) : Terms list =
    let steps = stepsOf pages

    match List.tryLast steps with
    | None -> []
    | Some(_, world) -> world.Hooks |> List.filter (World.isOpenJob world) |> List.choose (termsOf steps)

/// What the one who asked owes the party for a job that ended so, in whole gold, less what they have given already. The one
/// place that says so: a party that decides against them has not met the goal, and is owed nothing by them (Ryan, 24 Dec:
/// "No pay").
let private owed (terms: Terms) (ending: QuestStatus) =
    match ending with
    | Completed _ -> max 0 (terms.Sum - terms.Given)
    | Failed _
    | Active -> 0

/// The promise of this job's pay. Its own id, so it is never taken for another debt.
let private promiseId (who: CharacterId) (HookKey hook) = PromiseId $"{Id.character who}-job-{hook}"

/// Is this promise the pay of `who`'s job?
let isPayOf (who: CharacterId) (hook: Hook) (id: PromiseId) = id = promiseId who hook.Key

/// `who` still owes the pay of this job that is over.
let isOwed (world: World) (who: CharacterId) (hook: Hook) =
    world.Promises |> List.exists (fun promise -> promise.Open && isPayOf who hook promise.Id)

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
    let steps = stepsOf pages
    let world = steps |> List.tryLast |> Option.map snd |> Option.defaultValue Evolve.empty

    world.Hooks
    |> List.choose (fun hook ->
        match hook.Holder, hook.Taken with
        | ContactPerson who, Some(quest, taken) when hook.Place.IsSome ->
            let id = promiseId who hook.Key

            let sum =
                Option.map2
                    (fun terms (quest: Quest) -> owed terms quest.Status)
                    (termsOf steps hook)
                    (World.tryQuest quest world)
                |> Option.defaultValue 0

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
