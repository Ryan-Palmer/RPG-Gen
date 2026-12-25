/// Part of a job's pay may come before it is done (#334, docs/design/jobs-in-play.md section 4c), but never all of it, and
/// never more than the sum in all. `Rewards.unfinished` refuses the whole sum in coin while the job is open; this is about
/// the rest once a part is given, and about the asker's own promises.
module RPGGen.Core.JobAdvance

let private coins (accepted: (int * Op * World) list) =
    accepted
    |> List.choose (fun (index, op, world) ->
        match op with
        | ChangeGold(who, gold) when gold > 0 && List.contains who world.Party -> Some(index, gold)
        | _ -> None)

/// The asker's promises that the answer pays, but for debts older than the job.
let private promised (terms: JobPayment.Terms) (accepted: (int * Op * World) list) =
    accepted
    |> List.choose (fun (index, op, world) ->
        match op with
        | PayPromise(id, _, gold, _) when gold > 0 && not (terms.Older.Contains id) ->
            world.Promises
            |> List.tryFind (fun promise -> promise.Id = id && promise.From = terms.Asker)
            |> Option.map (fun _ -> index, gold)
        | _ -> None)

let private refusedFor (accepted: (int * Op * World) list) (after: World) (terms: JobPayment.Terms) =
    let sum (payments: (int * int) list) = payments |> List.sumBy (snd >> int64)

    let isHere = World.present after |> List.exists (fun person -> person.Id = terms.Asker)

    let coins = if isHere then coins accepted else []
    let promised = promised terms accepted
    let left = int64 (terms.Sum - terms.Given)
    let isOpen = World.tryQuest terms.Quest after |> Option.exists _.Status.IsActive

    let excess =
        if isOpen && not promised.IsEmpty && sum promised + sum coins >= left then promised @ coins
        elif isOpen && terms.Given > 0 && sum coins = left then coins
        elif not isOpen && terms.Given > 0 && sum coins = int64 terms.Sum then coins
        else []
        |> List.map (fun (index, _) ->
            index,
            if isOpen then
                "the job is not done yet, and its pay is never all given before: leave this out"
            else
                $"{terms.Given} gold of the pay is given already: only {left} is left")

    let isPartPaid = terms.Given > 0 || (not coins.IsEmpty && sum coins < int64 terms.Sum)

    let again =
        accepted
        |> List.choose (fun (index, op, _) ->
            match op with
            | PromiseReward(who, gold, None, _) when who = terms.Asker && gold = terms.Sum && isPartPaid ->
                Some(index, $"part of the {terms.Sum} gold is given: promise only the rest of it")
            | _ -> None)

    excess @ again

/// The payments and promises of an answer that give too much of an open job's pay, or give it too soon, by position, each
/// with its reason. `terms`: of the jobs open before the page; `accepted`: as `Promises.duplicates` takes them; `after`: the
/// world after them all.
let refused (terms: JobPayment.Terms list) (accepted: (int * Op * World) list) (after: World) : (int * string) list =
    terms |> List.collect (refusedFor accepted after) |> List.distinctBy fst
