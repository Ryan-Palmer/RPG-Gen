/// What a job pays (#334, docs/design/jobs-in-play.md): code makes one ordinary promise when the job's quest is over, and it
/// is paid as any other (`PayPromise`, #251). The model never writes the sum.
module RPGGen.Core.JobPayment

/// Can they pay now? An enemy pays nothing, and owes it while they are one: peace brings their promise (`after`).
let mayPay (person: Character) = Sheet.canAct person && person.Attitude <> Hostile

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

/// What a job that the party was told of would pay, for each whose asker is here: an answer may pay for it as the party agrees. No quest yet.
let onOffer (world: World) : (CharacterId * int) list =
    world.Hooks
    |> List.choose (fun hook ->
        match hook.Holder, hook.Taken with
        | ContactPerson who, None when
            hook.Place |> Option.exists _.Told
            && World.present world
               |> List.exists (fun person -> person.Id = who && person.Life <> Dead && person.Attitude <> Hostile)
            ->
            Some(who, SideQuests.gold world hook.Pay)
        | _ -> None)

/// The words speak of this person, by any of their names.
let private isTold (words: string) (person: Character) =
    not (Set.isEmpty (Set.intersect (Objects.words person.Name) (Objects.words words)))

/// The words tell that this person, whom the log has elsewhere, pays: they speak of coin, and of no other who asked for a job.
let tellsPayBy (world: World) (words: string) (who: CharacterId) =
    let askers =
        world.Hooks
        |> List.choose (fun hook ->
            match hook.Holder with
            | ContactPerson asker when hook.Place.IsSome && (asker = who || World.isOpenJob world hook) ->
                World.tryCharacter asker world
            | _ -> None)
        |> List.distinctBy _.Id
        |> List.filter (isTold words)

    (askers |> List.map _.Id) = [ who ] && JobCoin.isTold words

/// What `who` gave of the job's pay on this page, where they were there and spoken of. Where the page speaks of two who asked
/// for a job, nobody can tell whose coin it is, and it counts for neither.
let private givenOn
    (who: CharacterId)
    (quest: QuestId)
    (sum: int)
    (older: Set<PromiseId>)
    (page: Page, before: World, after: World)
    =
    let told =
        World.present after
        |> List.filter (fun person ->
            isTold page.Beat person
            && after.Hooks
               |> List.exists (fun hook -> hook.Holder = ContactPerson person.Id && World.isOpenJob after hook))
        |> List.map _.Id

    let moves = JobCoin.ofPage quest who older page before after

    if
        told = [ who ]
        // The rules let no page give the very sum ahead (`JobAdvance`), so one that does shows nothing by it.
        && JobCoin.mayBeOf after who (JobCoin.isShownBy after who (Evolve.pageEvents page)) 0 moves page.Input
    then
        JobCoin.given sum moves
    else
        0

let private termsOf (steps: (Page * World * World) list) (hook: Hook) : Terms option =
    match hook.Holder, hook.Taken with
    | ContactPerson who, Some(quest, taken) when hook.Place.IsSome ->
        steps
        |> List.tryFind (fun (page, _, _) -> page.Number = taken)
        |> Option.map (fun (_, _, atTaking) ->
            let older =
                atTaking.Promises |> List.filter (fun promise -> promise.From = who) |> List.map _.Id |> Set.ofList

            let sum = SideQuests.gold atTaking hook.Pay

            { Quest = quest
              Asker = who
              Sum = sum
              Given =
                steps
                |> List.filter (fun (page, _, after) -> page.Number >= taken && World.isOpenJob after hook)
                |> List.sumBy (givenOn who quest sum older)
              Older = older })
    | _ -> None

/// Each page with the world before it and after it.
let private stepsOf (pages: Page list) =
    pages
    |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    |> List.pairwise
    |> List.map2 (fun page (before, after) -> page, before, after) pages

/// The terms of the jobs that are open after the last of `pages`.
let terms (pages: Page list) : Terms list =
    let steps = stepsOf pages

    match List.tryLast steps with
    | None -> []
    | Some(_, _, world) -> world.Hooks |> List.filter (World.isOpenJob world) |> List.choose (termsOf steps)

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

/// The debts that the next book took over from the last one (`Sequel`): none is about a job of this book.
let private carriedDebts (pages: Page list) : Set<PromiseId> =
    pages
    |> List.truncate 1
    |> List.map Evolve.pageEvents
    |> List.filter (List.exists _.IsSecretsCarried)
    |> List.concat
    |> List.choose (function
        | PromiseMade promise -> Some promise.Id
        | _ -> None)
    |> Set.ofList

/// The story has settled this job's pay itself, so code adds none: `who` still owes the party coin they promised in
/// words (the sum they agreed stands; a thing is no sum), or has paid such a promise since the job was taken; or the page that ended the quest
/// did it in front of them: there code pays (`JobPaid`).
let private settledInWords
    (pages: Page list)
    (world: World)
    (who: CharacterId)
    (quest: QuestId)
    (taken: int)
    (sum: int)
    =
    let jobs = world.Hooks |> List.map (fun hook -> promiseId who hook.Key)

    let carried = carriedDebts pages

    let theirs =
        world.Promises
        |> List.filter (fun promise ->
            promise.From = who
            && promise.Amount > 0
            && not (List.contains promise.Id jobs)
            && not (carried.Contains promise.Id))

    let paidSince =
        pages
        |> List.filter (fun page -> page.Number >= taken)
        |> List.collect Evolve.pageEvents
        |> List.exists (function
            | PromisePaid(id, _)
            | PromiseKept id -> theirs |> List.exists (fun promise -> promise.Id = id)
            | _ -> false)

    // As `JobPaid` judged it: they were there before the page, or the page took the party to them, and they could act.
    let paidInFront =
        pages
        |> List.indexed
        |> List.exists (fun (index, page) ->
            page.Events
            |> List.exists (function
                | QuestEnded(ended, _) -> ended = quest
                | _ -> false)
            && (let before = Evolve.ofPages (List.truncate index pages)

                let isMet (person: Character) =
                    World.present before |> List.exists (fun other -> other.Id = who)
                    || page.Events
                       |> List.exists (function
                           | PartyMoved(toward, _) -> toward = person.Location
                           | _ -> false)

                // An enemy who yielded on the page has paid on it.
                let isCalm =
                    [ before; Evolve.fold before (Evolve.pageEvents page) ]
                    |> List.choose (World.tryCharacter who)
                    |> List.exists (fun person -> person.Attitude <> Hostile)

                // The page told of them though the log had them elsewhere: then the very sum shows it (`JobPaid`).
                let isPaidUnmet (person: Character) =
                    tellsPayBy before page.Beat person.Id
                    && page.Events
                       |> List.sumBy (function
                           | GoldChanged(member', gold) when gold > 0 && List.contains member' before.Party -> gold
                           | _ -> 0)
                        =
                        sum

                World.tryCharacter who before
                |> Option.exists (fun person -> Sheet.canAct person && isCalm && (isMet person || isPaidUnmet person))
                && page.Events
                   |> List.exists (function
                       | GoldChanged(member', gold) -> gold > 0 && List.contains member' before.Party
                       | _ -> false)))

    theirs |> List.exists _.Open || paidSince || paidInFront

/// The asker paid more than the job pays in all out of their own purse, on the page that ended it and no other quest: a
/// sum haggled up, and no debt is left. Coin from anybody else, or from nobody, settles nothing.
let private paidOver (steps: (Page * World * World) list) (who: CharacterId) (quest: QuestId) (sum: int) =
    steps
    |> List.exists (fun (page, before, _) ->
        let events = Evolve.pageEvents page

        let ended =
            events
            |> List.choose (function
                | QuestEnded(id, _) -> Some id
                | _ -> None)

        let gold isTheirs =
            events
            |> List.sumBy (function
                | GoldChanged(id, gold) when isTheirs id -> gold
                | _ -> 0)

        ended = [ quest ]
        && -(gold ((=) who)) > sum
        && -(gold (fun id -> not (List.contains id before.Party))) > sum
        && gold (fun id -> List.contains id before.Party) > sum)

/// The promises of pay that the jobs call for after the last of `pages`. Read from the whole story, so one that a lost step
/// left out is made after the next page. Somebody in the party pays as the job ends (`JobPaid`); if they were elsewhere, they owe it once they have left.
let after (pages: Page list) : Event list =
    let steps = stepsOf pages

    let world =
        steps |> List.tryLast |> Option.map (fun (_, _, after) -> after) |> Option.defaultValue Evolve.empty

    world.Hooks
    |> List.choose (fun hook ->
        match hook.Holder, hook.Taken with
        | ContactPerson who, Some(quest, taken) when hook.Place.IsSome ->
            let id = promiseId who hook.Key

            let terms = termsOf steps hook

            let sum =
                Option.map2 (fun terms (quest: Quest) -> owed terms quest.Status) terms (World.tryQuest quest world)
                |> Option.defaultValue 0

            let canOwe =
                not (List.contains who world.Party)
                && World.tryCharacter who world
                   |> Option.exists (fun person -> person.Life <> Dead && person.Attitude <> Hostile)

            if
                sum = 0
                || not canOwe
                || world.Promises |> List.exists (fun promise -> promise.Id = id)
                || settledInWords pages world who quest taken sum
                || terms |> Option.exists (fun terms -> paidOver steps who quest terms.Sum)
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
