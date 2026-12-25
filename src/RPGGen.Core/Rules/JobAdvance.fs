/// Part of a job's pay may come before it is done (#334, docs/design/jobs-in-play.md section 4c), but never all of it.
/// `Rewards.unfinished` refuses the whole sum to the coin; this counts what was given before, and a sum so near the whole that it is
/// the whole. The pay at the end is code's own (`JobPaid`).
module RPGGen.Core.JobAdvance

let private coins (accepted: (int * Op * World) list) =
    accepted
    |> List.choose (fun (index, op, world) ->
        let isMember who = List.contains who world.Party

        match op with
        | ChangeGold(who, gold) when gold > 0 && isMember who -> Some(index, int64 gold)
        | CreateItem({ Category = ItemCategory.Treasure
                       Worth = Some value
                       Destination = Destination target }) when
            value > 0 && Denials.holderOf world Set.empty target |> Option.exists isMember
            ->
            Some(index, int64 value)
        | _ -> None)

let private refusedFor (accepted: (int * Op * World) list) (after: World) (terms: JobPayment.Terms) =
    let isOpen = World.tryQuest terms.Quest after |> Option.exists _.Status.IsActive

    let isHere = World.present after |> List.exists (fun person -> person.Id = terms.Asker)

    let coins = if isOpen && isHere then coins accepted else []
    let total = coins |> List.sumBy snd

    if JobPayment.isWholePay after terms total then
        coins
        |> List.map (fun (index, _) ->
            index, "the job is not done yet, and its pay is never all given before: leave this out")
    else
        []

/// The same for a job on offer, as the party says yes. Not when anybody but the asker takes goods: the coin may be their price.
let private refusedOnOffer (accepted: (int * Op * World) list) (after: World) =
    let coins = coins accepted
    let total = coins |> List.sumBy snd
    let takers = accepted |> List.choose (fun (_, op, world) -> Rewards.handedIn world op |> Option.map snd)

    let isPaid (asker, sum) = takers |> List.forall ((=) asker) && JobPayment.isWholeOffer after sum total

    if JobPayment.onOffer after |> List.exists isPaid then
        coins
        |> List.map (fun (index, _) ->
            index, "nobody pays for a job before it is done: leave this out, or give only a small part of it now")
    else
        []

/// The pay of a job that has just ended, given again (#334): the same coin from the same person, with nothing sold to them,
/// no other promise of theirs paid and no quest ended.
let private refusedAgain (accepted: (int * Op * World) list) (after: World) =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let coins = coins accepted
        let total = coins |> List.sumBy snd

        let hasReason who =
            accepted
            |> List.exists (fun (_, op, world) ->
                op.IsPayPromise || op.IsCompleteQuest || Rewards.handedIn world op |> Option.exists (snd >> (=) who))

        let isAgain (hook: Hook) =
            match hook.Holder, hook.Taken with
            | ContactPerson who, Some(quest, _) when hook.Place.IsSome ->
                World.tryQuest quest start |> Option.exists _.Status.IsCompleted
                && World.present after |> List.exists (fun person -> person.Id = who)
                && total > 0L
                && total <= int64 System.Int32.MaxValue
                && Promises.justPaid start who (int total) None
                && not (hasReason who)
            | _ -> false

        if start.Hooks |> List.exists isAgain then
            coins
            |> List.map (fun (index, _) ->
                index, "this is the job's pay again, and it has just been paid: leave it out, and let nobody pay twice")
        else
            []

/// The payments of an answer that give all of a job's pay before it is done, or what is left of it, or give it again once it
/// is paid, by position, each with its reason. `terms`: of the jobs open before the page; `accepted`: as `Promises.duplicates` takes them; `after`: the world after
/// them all.
let refused (terms: JobPayment.Terms list) (accepted: (int * Op * World) list) (after: World) : (int * string) list =
    (terms |> List.collect (refusedFor accepted after))
    @ refusedOnOffer accepted after
    @ refusedAgain accepted after
    |> List.distinctBy fst
