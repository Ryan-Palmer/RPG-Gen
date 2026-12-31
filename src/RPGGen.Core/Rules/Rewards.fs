/// A finished quest pays its reward once (#350, docs/design/quest-handin.md). On an answer that finishes a quest, a
/// promise of the very sum the answer pays is the same reward, and so is one already open for that sum. The payment goes
/// into Core as a promise made and kept, so the same promise is refused on the next page too (`Promises.justPaid`).
/// Where code cannot tell whose reward a sum is, every promise stands: a reward refused costs more than one paid twice.
module RPGGen.Core.Rewards

/// Why a promise that only repeats the payment goes. It is no fault to repair: a second answer may lose the pay.
let paidHere = "this answer already pays that reward"

let private inParty (world: World) who = List.contains who world.Party

/// The thing a member hands to somebody outside the party, with the one who takes it. `world`: before the op.
let handedIn (world: World) (op: Op) : (ItemId * CharacterId) option =
    match op with
    | TransferItem(item, Destination target) ->
        match Denials.holderOf world Set.empty (Id.item item), Denials.holderOf world Set.empty target with
        | Some giver, Some taker when inParty world giver && not (inParty world taker) -> Some(item, taker)
        | _ -> None
    | _ -> None

/// Each thing handed in, and each of them who takes something, once.
let private goods (accepted: (int * Op * World) list) =
    let handed = accepted |> List.choose (fun (_, op, world) -> handedIn world op)
    handed, handed |> List.map snd |> List.distinct

/// The quests the answer finishes that were there before it, unless it starts a new one: then a promise may be for that.
let private finished (start: World) (accepted: (int * Op * World) list) =
    if accepted |> List.exists (fun (_, op, _) -> op.IsStartQuest) then
        []
    else
        accepted
        |> List.choose (fun (_, op, _) ->
            match op with
            | CompleteQuest(quest, _) -> start.Quests.TryFind quest
            | _ -> None)
        |> List.distinctBy _.Id

/// The one quest whose reward the answer's payments are, with the one who takes its goods, if anybody does. None when two
/// quests end or goods go to two people: a payment may then be another quest's, or the price of something sold.
let private rewarded (start: World) (accepted: (int * Op * World) list) : (Quest * CharacterId option) option =
    match finished start accepted, snd (goods accepted) with
    | [ quest ], [] -> Some(quest, None)
    | [ quest ], [ taker ] -> Some(quest, Some taker)
    | _ -> None

/// What each payment of the answer brings a member, in gold, with the position of its op: coin, treasure made in their hands, or a purse somebody living
/// outside the party hands them. A promise paid by code (`PayPromise`) is judged by `Promises`.
let private payingWhom (accepted: (int * Op * World) list) =
    accepted
    |> List.choose (fun (index, op, world) ->
        let holder target = Denials.holderOf world Set.empty target
        let member' target = holder target |> Option.filter (inParty world)

        let isGiver who =
            not (inParty world who)
            && world.Characters.TryFind who |> Option.exists (fun person -> person.Life <> Dead)

        match op with
        | ChangeGold(who, gold) when gold > 0 && inParty world who -> Some(who, gold)
        | CreateItem({ Category = ItemCategory.Treasure
                       Worth = Some value
                       Destination = Destination target }) when value > 0 ->
            member' target |> Option.map (fun who -> who, value)
        | TransferItem(item, Destination target) when holder (Id.item item) |> Option.exists isGiver ->
            Option.map2 (fun who item -> who, Promises.worth item) (member' target) (world.Items.TryFind item)
            |> Option.filter (fun (_, gold) -> gold > 0)
        | _ -> None
        |> Option.map (fun (who, gold) -> index, who, gold))

let private paying accepted = payingWhom accepted |> List.map (fun (index, _, gold) -> index, gold)

/// What each payment brings a member, by position.
let gains (accepted: (int * Op * World) list) : JobCoin.Gain list =
    payingWhom accepted
    |> List.map (fun (index, who, gold) ->
        { At = index
          Who = who
          Gold = int64 gold })

let private payments accepted = paying accepted |> List.map snd

/// The sum is what the answer pays, in all or in one of its payments. Any other sum may be a part, with more to come.
let private isPaid (payments: int list) (gold: int) =
    gold > 0 && (List.contains gold payments || int64 gold = (payments |> List.sumBy int64))

/// The end of the reason `unfinished` gives.
let private onlyAtItsEnd = "its reward is paid only when it ends: leave this out unless the quest ends"

/// Why the reward of a quest that is still open is refused.
let notEnded (title: string) = $"'{title}' did not end here, and {onlyAtItsEnd}"

/// Is this a reward refused because its quest did not end?
let isUnfinished (refused: Rejection) = refused.Errors |> List.exists _.EndsWith(onlyAtItsEnd)

/// The reward of a quest whose ending the rules refused and that is still open (#503), by position, each with its reason:
/// the quest still owes it, and it would be paid twice. It is what the answer pays when that comes to a sum the quest's own
/// goal and notes name, and else each payment of such a sum (each hero given the whole). Any other gain is from elsewhere
/// and stands, and so does a sum the members themselves pay out in the answer. Goods handed over change nothing: they are
/// most often the quest's own. Nothing goes when another quest ends in the answer, for the pay may be that one's; and it is
/// judged once, for what is left of the gains may come to the sum by chance. `accepted`: as `Promises.duplicates` takes them; `rejected`: the answer's other ops; `after`:
/// the world after them all.
let unfinished (accepted: (int * Op * World) list) (rejected: Rejection list) (after: World) : (int * string) list =
    let isJudged =
        rejected |> List.exists isUnfinished
        || accepted |> List.exists (fun (_, op, _) -> op.IsCompleteQuest)

    let owed =
        rejected
        |> List.map _.Op
        |> List.choose (function
            | CompleteQuest(id, _) -> after.Quests.TryFind id |> Option.filter _.Status.IsActive
            | _ -> None)
        |> List.collect (fun quest ->
            quest.Goal :: quest.Notes
            |> List.collect (Text.sums >> Set.toList)
            |> List.map (fun sum -> quest, int64 sum))

    let paidOut =
        accepted
        |> List.sumBy (fun (_, op, world) ->
            match op with
            | ChangeGold(who, gold) when gold < 0 && inParty world who -> -(int64 gold)
            | _ -> 0L)

    let gains = if isJudged then [] else gains accepted

    let named gold =
        if gold <= paidOut then
            None
        else
            owed |> List.tryFind (fun (_, sum) -> sum = gold) |> Option.map fst

    let whole = named (JobCoin.total gains)

    gains
    |> List.choose (fun gain ->
        whole |> Option.orElse (named gain.Gold) |> Option.map (fun quest -> gain.At, notEnded quest.Title))

/// The promises of an answer that finishes a quest which are no reward of their own, by position, each with its reason: one
/// of the sum the answer pays, from the one who took the goods or, with no goods, from anybody (`paidHere`); and one of the
/// very thing the party has just handed that person, which goes the same way beside a payment and is refused when nothing
/// else is paid. `accepted`: as `Promises.duplicates` takes them.
let repeated (accepted: (int * Op * World) list) : (int * string) list =
    match accepted with
    | (_, _, start) :: _ when not (finished start accepted).IsEmpty ->
        let payments = payments accepted
        let handed, _ = goods accepted
        let rewarded = rewarded start accepted

        let isTheirs who = rewarded |> Option.exists (snd >> Option.forall (fun taker -> taker = who))

        accepted
        |> List.choose (fun (index, op, _) ->
            match op with
            | PromiseReward(who, gold, None, _) when isTheirs who && isPaid payments gold -> Some(index, paidHere)
            | PromiseReward(who, _, Some item, _) when List.contains (item, who) handed ->
                if payments.IsEmpty then
                    Some(
                        index,
                        "the party has just handed this over, so it is not their reward: promise or pay the reward of the quest"
                    )
                else
                    Some(index, paidHere)
            | _ -> None)
    | _ -> []

/// The answer ends a quest, the debt's words are about none that ends and about another: it is that other quest's debt.
let private isAnotherQuests (start: World) (accepted: (int * Op * World) list) (debt: Promise) =
    let words (text: string) = Cues.words text |> Seq.filter (fun word -> word.Length >= 4) |> Set.ofSeq

    let about (quest: Quest) = not (Set.intersect (words debt.For) (words $"{quest.Title} {quest.Goal}")).IsEmpty

    let ended = finished start accepted

    not ended.IsEmpty && not (List.exists about ended) && start.Quests.Values |> Seq.exists about

/// What the payer of a promise still owed has paid of it, in an answer that pays no promise by its own op: it comes off
/// the debt, or the promise paid whole later pays it again. It is the payer's own coin and treasure, less what they get on
/// the page; or, where they take the goods of a quest that ends and nothing leaves their purse, the gains up to the debt
/// (more than that, out of nobody's purse, is another reward). Never more than came to the heroes from nobody else, what
/// they passed among themselves aside. Nothing where the payer gets a thing of the heroes that no quest asks for (the
/// coin may be its price), or where the debt is plainly another quest's. `after`: the world the answer leaves.
let private partPaid (accepted: (int * Op * World) list) (after: World) : Event list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let coin =
            accepted
            |> List.choose (fun (_, op, _) ->
                match op with
                | ChangeGold(who, gold) -> Some(who, int64 gold)
                | _ -> None)

        let spent who = coin |> List.sumBy (fun (other, gold) -> if gold < 0L && who other then -gold else 0L)

        let received who = coin |> List.sumBy (fun (other, gold) -> if gold > 0L && who other then gold else 0L)

        let isHero = inParty start

        /// What a payer hands a hero in kind.
        let inKind from =
            accepted
            |> List.sumBy (fun (_, op, world) ->
                match op with
                | TransferItem(item, Destination target) when
                    Denials.holderOf world Set.empty (Id.item item) = Some from
                    && Denials.holderOf world Set.empty target |> Option.exists isHero
                    ->
                    world.Items.TryFind item |> Option.map (Promises.worth >> int64) |> Option.defaultValue 0L
                | _ -> 0L)

        /// What one hero gave another on the page: a gain of the very sum that another hero lost.
        let passed =
            let lost =
                coin |> List.choose (fun (who, gold) -> if gold < 0L && isHero who then Some(who, -gold) else None)

            coin
            |> List.filter (fun (who, gold) -> gold > 0L && isHero who)
            |> List.fold
                (fun (unmatched, total) (who, gold) ->
                    match unmatched |> List.tryFindIndex (fun (from, sum) -> sum = gold && from <> who) with
                    | Some index -> List.removeAt index unmatched, total + gold
                    | None -> unmatched, total)
                (lost, 0L)
            |> snd

        let taker = rewarded start accepted |> Option.bind snd

        let isAsked (item: ItemId) =
            start.Items.TryFind item
            |> Option.exists (fun item ->
                start.Quests.Values |> Seq.exists (fun quest -> Cues.namesThing $"{quest.Title} {quest.Goal}" item))

        let buys who = fst (goods accepted) |> List.exists (fun (item, taker) -> taker = who && not (isAsked item))

        let stillOpen = Promises.opened after |> List.map _.Id |> Set.ofList

        Promises.opened start
        |> List.filter (fun promise -> promise.Item.IsNone && not (isHero promise.From))
        |> List.groupBy _.From
        |> List.collect (fun (from, debts) ->
            match debts with
            | [ debt ] when stillOpen.Contains debt.Id && not (buys from || isAnotherQuests start accepted debt) ->
                let came =
                    (payments accepted |> List.sumBy int64)
                    - spent (fun who -> who <> from && not (isHero who))
                    - passed

                let gets = received ((=) from)
                let own = spent ((=) from) + inKind from - gets

                let paid =
                    if own > 0L then min own came
                    elif taker = Some from && gets = 0L && came <= int64 debt.Amount then came
                    else 0L

                if paid <= 0L then []
                elif paid >= int64 debt.Amount then [ PromiseKept debt.Id ]
                else [ PromisePaid(debt.Id, int paid) ]
            | _ -> [])

/// What Core keeps of a reward paid without a promise's own payment, as events that move no coin. The promise of that sum
/// that was open before the answer is kept, and the purse of the same worth used up: that of the one who took the goods or, with no goods, the only one owed by
/// somebody here. Else one is recorded as made and kept, by whoever wrote the dropped promise (`dropped`: the ops that
/// `repeated` took out as `paidHere`) or by the one who took the goods. Nothing when code cannot tell whose the reward is
/// (`rewarded`) or none is paid. A job's payer is its asker. `after`: the world the answer leaves.
let private whole (accepted: (int * Op * World) list) (dropped: Op list) (after: World) : Event list =
    let payments = payments accepted
    let paysPromise = accepted |> List.exists (fun (_, op, _) -> op.IsPayPromise)

    let start =
        match accepted with
        | (_, _, start) :: _ when not payments.IsEmpty && not paysPromise -> Some start
        | _ -> None

    match
        start
        |> Option.bind (fun start -> rewarded start accepted |> Option.map (fun found -> start, found))
    with
    | None -> []
    | Some(start, (quest, taker)) ->
        // A job is paid by the one who asked for it (#334), whoever took the goods; if they were not here or could not act, code
        // did not pay it (`JobPaid`), and they still owe it.
        let asker =
            start.Hooks
            |> List.tryPick (fun hook ->
                match hook.Holder, hook.Taken with
                | ContactPerson who, Some(taken, _) when taken = quest.Id && hook.Place.IsSome -> Some who
                | _ -> None)
            |> Option.filter (fun who ->
                not (inParty start who)
                && World.present after |> List.exists (fun person -> person.Id = who)
                && World.present start |> List.exists (fun person -> person.Id = who && Sheet.canAct person))

        let promised =
            dropped
            |> List.tryPick (function
                | PromiseReward(who, gold, None, _) -> Some(who, gold)
                | _ -> None)

        let from = asker |> Option.orElse (promised |> Option.map fst) |> Option.orElse taker
        let open' = Promises.opened after

        let isHere who =
            start.Characters.TryFind who |> Option.exists (fun person -> person.Location = start.PartyLocation)

        // One this answer made is still to be paid.
        let debts =
            Promises.opened start
            |> List.filter (fun promise ->
                asker.IsNone
                && open' |> List.exists (fun left -> left.Id = promise.Id)
                && isPaid payments promise.Amount
                && from |> Option.map (fun who -> promise.From = who) |> Option.defaultValue (isHere promise.From))

        match debts, from with
        | [ debt ], _ ->
            // The coin came out of the giver's purse (#354). What was handed over on this page is no purse.
            let purse =
                Promises.paidFrom after debt (List.sum payments)
                |> Option.filter (fun purse -> Promises.holds start debt.From purse.Id)

            [ yield!
                  purse
                  |> Option.map (fun purse ->
                      Lookup.spilled after purse @ [ ItemDestroyed(purse.Id, Promises.paidOut) ])
                  |> Option.defaultValue []
              PromiseKept debt.Id ]
        // A debt of another sum is still owed, and one person has one open promise at a time.
        | _, Some from when open' |> List.forall (fun promise -> promise.From <> from) ->
            let id = Promises.nextId after from

            // A sum brought down (`PageLimit.lowered`) is no longer the one promised: what was paid counts.
            let sum =
                promised
                |> Option.map snd
                |> Option.filter (isPaid payments)
                |> Option.defaultValue (int (min (payments |> List.sumBy int64) (int64 System.Int32.MaxValue)))

            [ PromiseMade
                  { Id = id
                    From = from
                    Amount = sum
                    Item = None
                    For = quest.Title
                    Made = after.Clock
                    Open = true }
              PromiseKept id ]
        | _ -> []

/// What Core keeps of an answer's plain payments of promises, as events that move no coin: a reward paid whole (`whole`),
/// and else what has been paid of a debt (`partPaid`).
let kept (accepted: (Op * World) list) (dropped: Op list) (after: World) : Event list =
    let accepted = accepted |> List.mapi (fun index (op, world) -> index, op, world)
    let found = whole accepted dropped after

    if not found.IsEmpty || accepted |> List.exists (fun (_, op, _) -> op.IsPayPromise) then
        found
    else
        partPaid accepted after
