/// The pay of a job is code's (#334, docs/design/jobs-in-play.md section 4e): one agreed sum, shared between the heroes, once, on
/// the page that ends the job in front of the one who asked. The model never writes it. Where they are not there, code
/// makes their promise after the page (`JobPayment.after`).
module RPGGen.Core.JobPaid

type Settled =
    {
        Ops: Op list
        /// The answer had written another sum than the one paid, so its words may name it.
        IsChanged: bool
    }

/// In front of the party, or where the answer takes them.
let private canPay (world: World) (ops: Op list) (who: CharacterId) =
    not (List.contains who world.Party)
    && JobEnd.isMet world ops who
    && World.tryCharacter who world |> Option.exists Sheet.canAct

/// One op of the pay that the answer wrote itself: the gains that `JobCoin` gives to the jobs, the same sums taken from the
/// asker's purse, and a cost that takes away just what a hero is given.
let private isWritten
    (world: World)
    (askers: CharacterId list)
    (pay: (int * int64) list)
    (isAll: bool)
    (index: int, op: Op)
    =
    match op with
    | _ when pay |> List.exists (fst >> (=) index) -> true
    | ChangeGold(who, gold) when gold < 0 && List.contains who world.Party ->
        pay |> List.exists (snd >> (=) -(int64 gold))
    | ChangeGold(who, gold) when List.contains who askers ->
        isAll || gold < 0 && -(int64 gold) = (pay |> List.sumBy snd)
    | _ -> false

/// The answer with the pay of the jobs it ends written by code. `terms`: of the jobs open before the page; `refused`: those
/// whose ending the rules will not have; `said`: the player's words. All jobs that end here are paid at once, so no job's pay is
/// taken for another's.
let settle
    (world: World)
    (terms: JobPayment.Terms list)
    (refused: Set<QuestId>)
    (said: string)
    (ops: Op list)
    : Settled =
    // The pay is owed by the job itself, on offer or open, so no words of its asker promise coin again.
    let askers =
        world.Hooks
        |> List.filter (fun hook -> hook.Place.IsSome && (hook.Taken.IsNone || World.isOpenJob world hook))
        |> List.map _.Holder

    let ops =
        ops
        |> List.filter (function
            | PromiseReward(who, _, None, _) -> not (List.contains (ContactPerson who) askers)
            | _ -> true)

    // A job with no pay is no part of this: a coin of thanks is the asker's own, as any gift.
    let ended =
        terms
        |> List.filter (fun terms ->
            terms.Sum > 0
            && not (refused.Contains terms.Quest)
            && ops |> List.exists (Completion.completes >> Option.exists (fst >> (=) terms.Quest)))

    let payable, away = ended |> List.partition (fun terms -> canPay world ops terms.Asker)
    let accepted = ops |> List.mapi (fun index op -> index, op, world)

    /// The gains that are the pay of these jobs, all of them together or each by its own sum.
    let payOf (jobs: JobPayment.Terms list) =
        if jobs.IsEmpty then
            [], false
        else
            let moves =
                JobAnswer.moves
                    (fun _ -> false)
                    (jobs |> List.map _.Quest)
                    (jobs |> List.map _.Asker)
                    (World.present world)
                    said
                    false
                    accepted
                    world

            let sum = jobs |> List.sumBy _.Sum
            let given = jobs |> List.sumBy _.Given

            match JobCoin.ofJob sum given moves with
            | [] ->
                ((moves, []), jobs)
                ||> List.fold (fun (moves, found) terms ->
                    let pay = JobCoin.ofJob terms.Sum terms.Given moves

                    { moves with
                        Gains = moves.Gains |> List.except pay },
                    found @ pay)
                |> snd,
                false
            | pay -> pay, moves.Sources.IsEmpty

    let pay, isAll = payOf payable

    // Not there to pay it, so code makes their promise after the page.
    let owed =
        away
        |> List.collect (fun terms ->
            let pay = payOf [ terms ] |> fst

            if payable.IsEmpty && JobCoin.isWhole world.Party.Length terms.Sum terms.Given (pay |> List.sumBy snd) then
                pay
            else
                [])

    let isPay = isWritten world (payable |> List.map _.Asker) pay isAll
    let isOwed = isWritten world [] owed false

    let shares =
        payable
        |> List.collect (fun terms ->
            Payments.divide
                (max 0 (terms.Sum - terms.Given))
                (world.Party |> List.map (fun who -> { Member = who; Amount = 0 })))
        |> List.map (fun share -> ChangeGold(share.Member, share.Amount))

    let written = pay |> List.sumBy snd

    { Ops =
        (ops |> List.indexed |> List.filter (fun op -> not (isPay op || isOwed op)) |> List.map snd)
        @ shares
      IsChanged =
        written <> 0L
        && written <> (payable |> List.sumBy (fun terms -> int64 (max 0 (terms.Sum - terms.Given)))) }
