/// The pay of a job is code's (#334, docs/design/jobs-in-play.md section 4e): one agreed sum, shared between the heroes, once, on
/// the page that ends the job in front of the one who asked. The model never writes it. Where they are not there, code
/// makes their promise after the page (`JobPayment.after`).
module RPGGen.Core.JobPaid

type Settled =
    {
        Ops: Op list
        /// The answer had written another sum than the one paid, so its words may name it.
        IsChanged: bool
        /// The jobs that code pays here, and the coin it wrote for them.
        Paid: QuestId list * Op list
    }

/// In front of the party or one of it, or where the answer takes them.
let private canPay (world: World) (ops: Op list) (who: CharacterId) =
    JobEnd.isMet world ops who && World.tryCharacter who world |> Option.exists JobPayment.mayPay

/// One op of the pay that the answer wrote itself (`payments`), or the same sum taken from the purse of one of `askers`.
let private isWritten (askers: CharacterId list) (payments: JobCoin.Gain list list) (index: int, op: Op) =
    let sums = List.concat payments :: payments |> List.map JobCoin.total

    match op with
    | _ when payments |> List.exists (List.exists (fun gain -> gain.At = index)) -> true
    | ChangeGold(who, gold) -> gold < 0 && List.contains who askers && List.contains -(int64 gold) sums
    | _ -> false

/// The answer with the pay of the jobs it ends written by code. `terms`: of the jobs open before the page; `refused`: those
/// whose ending the rules will not have; `said`: the player's words; `told`: the answer's own. All jobs that end here are paid at once, so no job's pay is
/// taken for another's.
let settle
    (world: World)
    (terms: JobPayment.Terms list)
    (refused: Set<QuestId>)
    (said: string)
    (told: string)
    (byHand: bool)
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

    // A job with no pay is no part of this: a coin of thanks is the asker's own, as any gift. Nor is one whose asker is dead:
    // nobody is left to owe it, so who pays now is somebody else.
    let ended =
        terms
        |> List.filter (fun terms ->
            terms.Sum > 0
            && World.tryCharacter terms.Asker world |> Option.exists (fun person -> person.Life <> Dead)
            && not (refused.Contains terms.Quest)
            && ops |> List.exists (Completion.completes >> Option.exists (fst >> (=) terms.Quest)))

    // The others are not there to pay it, so code makes their promise after the page.
    let met = ended |> List.filter (fun terms -> canPay world ops terms.Asker)
    let accepted = ops |> List.mapi (fun index op -> index, op, world)

    let moves =
        JobAnswer.moves
            (fun _ -> false)
            (ended |> List.map _.Quest)
            (ended |> List.map _.Asker)
            (World.present world)
            said
            (byHand || JobCoin.isSearching said)
            accepted
            world

    let moves = JobCoin.searched said moves

    // Only the player's words say that something was found: no roll does.
    let moves =
        if byHand then
            moves
        else
            { moves with
                Sources = moves.Sources |> List.map (fun source -> if source.IsFound then JobCoin.Sought else source) }

    let written =
        if not met.IsEmpty && moves.Sources.IsEmpty then
            [ moves.Gains ]
        else
            JobCoin.atEnd (ended |> List.map (fun terms -> terms.Sum, terms.Given)) moves

    // The log has the one who asked elsewhere, but the answer tells of them and writes their pay: it is paid here, and once.
    let payable =
        match met, ended with
        | [], [ terms ] when
            not written.IsEmpty
            && World.tryCharacter terms.Asker world |> Option.exists JobPayment.mayPay
            && JobPayment.tellsPayBy world told terms.Asker
            ->
            ended
        | _ -> met

    let owed = payable |> List.sumBy (fun terms -> max 0 (terms.Sum - terms.Given))

    /// The answer wrote the pay and what else came as one sum, and tells the other: "40 gold in the chest", and 55 for the party.
    let isWithin =
        let others = JobCoin.total moves.Gains - int64 owed

        written.IsEmpty
        && not moves.Sources.IsEmpty
        && owed > 0
        && others > 0L
        // A find of twice the pay: the sum that the text tells is the pay, and not the find.
        && others <> int64 owed
        && Text.sums told |> Set.exists (fun sum -> int64 sum = others)
        // "30 gold in the purse, and 15 from Wend" is 30 found, and not the pay in it.
        && not (Text.sums told |> Set.exists (fun sum -> int64 sum = JobCoin.total moves.Gains))

    let isPay = isWritten (ended |> List.map _.Asker) written

    let shares =
        (if isWithin then [] else payable)
        |> List.collect (fun terms ->
            Payments.divide
                (max 0 (terms.Sum - terms.Given))
                (World.heroes world
                 // Who asked has joined the party: they pay the others.
                 |> List.filter (fun hero -> hero.Life <> Dead && hero.Id <> terms.Asker)
                 |> List.map (fun hero -> { Member = hero.Id; Amount = 0 })))
        |> List.map (fun share -> ChangeGold(share.Member, share.Amount))

    let written = written |> List.sumBy JobCoin.total

    // Before the first coin that a hero parts with, for it may be of this pay.
    let earlier, later =
        let left = ops |> List.indexed |> List.filter (isPay >> not) |> List.map snd

        match left |> List.tryFindIndex (Op.payer >> Option.exists (fun who -> List.contains who world.Party)) with
        | Some first -> List.splitAt first left
        | None -> left, []

    { Ops = earlier @ shares @ later
      Paid = (if isWithin then [] else payable |> List.map _.Quest), shares
      IsChanged = written <> 0L && written <> int64 owed }
