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

    let whole quests asker sum before =
        let moves =
            JobAnswer.moves
                (fun _ -> false)
                quests
                [ asker ]
                people
                denials.Said
                denials.WonByHand
                (Denials.withoutPay denials accepted)
                after
            |> JobCoin.searched denials.Said

        // Halda has the five gold as the clerk signs, and neither the words nor the page tell of any coin: that he is named explains nothing.
        let isUntold =
            not (List.isEmpty quests)
            && not (people |> List.exists (fun person -> person.Id = asker))
            && not (JobCoin.isTold $"{denials.Said} {denials.Page}")

        let moves =
            if isUntold then
                { moves with
                    Sources = moves.Sources |> List.filter (_.IsNamed >> not) }
            else
                moves

        let pay = JobCoin.ofJob sum before moves

        if
            JobCoin.mayBeOf
                after
                asker
                (JobCoin.isShownIn after asker (accepted |> List.map (fun (_, op, _) -> op)))
                // Before they have said yes, the sum alone shows nothing.
                (if List.isEmpty quests then 0 else sum - before)
                moves
                denials.Said
            && JobCoin.isWhole moves.Party sum before (JobCoin.total pay)
        then
            pay
        else
            []

    let because reason = List.map (fun (gain: JobCoin.Gain) -> gain.At, reason)

    let taken =
        denials.Jobs
        |> List.collect (fun terms ->
            match World.tryQuest terms.Quest after with
            // What comes from the dead or an enemy is found.
            | Some quest when
                quest.Status.IsActive
                && World.tryCharacter terms.Asker after
                   |> Option.exists (fun asker -> asker.Life <> Dead && asker.Attitude <> Hostile)
                ->
                let pay = whole [ quest.Id ] terms.Asker terms.Sum terms.Given

                let isHere = World.present after |> List.exists (fun person -> person.Id = terms.Asker)
                let left = int64 (terms.Sum - terms.Given)

                // With the asker away, only the very sum is taken for their pay.
                if isHere || JobCoin.total pay = left || pay |> List.forall (fun gain -> gain.Gold = left) then
                    because (Rewards.notEnded quest.Title) pay
                else
                    []
            | _ -> [])

    let onOffer =
        JobPayment.onOffer after
        |> List.collect (fun (asker, sum) ->
            whole [] asker sum 0
            |> because "nobody pays for a job before it is done: leave this out, or give only a small part of it now")

    taken @ onOffer |> List.distinctBy fst
