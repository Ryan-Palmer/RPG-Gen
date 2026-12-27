/// Part of a job's pay may come before it is done (#334, docs/design/jobs-in-play.md section 4c), but never all of it: this counts
/// what was given before, and a sum so near the whole that it is the whole. Which coin is the job's, `JobCoin` says. The pay at
/// the end is code's own (`JobPaid`), and what comes after it is `JobClosed`'s.
module RPGGen.Core.JobAdvance

/// The payments of an answer that give all of a job's pay before it is done, or what is left of it, by position, each with its
/// reason; and the same for a job on offer, as the party says yes. `accepted`: as `Promises.duplicates` takes them; `after`:
/// the world after them all.
let refused (denials: Denials.Denials) (accepted: (int * Op * World) list) (after: World) : (int * string) list =
    let people =
        (accepted |> List.collect (fun (_, _, world) -> World.present world)) @ World.present after
        |> List.distinctBy _.Id

    let gold = Rewards.gains accepted |> Map.ofList
    let goldAt index = gold.TryFind index |> Option.defaultValue 0L

    let whole quests asker sum before reason =
        let moves =
            JobAnswer.moves (fun _ -> false) quests [ asker ] people denials.Said denials.WonByHand accepted after

        let pay = JobCoin.ofJob sum before moves

        if JobCoin.isWhole moves.Party sum before (pay |> List.sumBy snd) then
            pay |> List.map (fun (index, _) -> index, reason)
        else
            []

    let taken =
        denials.Jobs
        |> List.collect (fun terms ->
            match World.tryQuest terms.Quest after with
            | Some quest when quest.Status.IsActive ->
                let pay = whole [ quest.Id ] terms.Asker terms.Sum terms.Given (Rewards.notEnded quest.Title)

                let isHere = World.present after |> List.exists (fun person -> person.Id = terms.Asker)
                let gold = pay |> List.sumBy (fst >> goldAt)
                let left = int64 (terms.Sum - terms.Given)

                // With the asker away, only the very sum is taken for their pay.
                if isHere || gold = left || pay |> List.forall (fst >> goldAt >> (=) left) then pay else []
            | _ -> [])

    let onOffer =
        JobPayment.onOffer after
        |> List.collect (fun (asker, sum) ->
            whole
                []
                asker
                sum
                0
                "nobody pays for a job before it is done: leave this out, or give only a small part of it now")

    taken @ onOffer |> List.distinctBy fst
