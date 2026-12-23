/// A finished quest pays its reward once (#350, docs/design/quest-handin.md). On an answer that finishes a quest, a
/// promise of the very sum the answer pays is the same reward, and so is one already open for that sum. The payment goes
/// into Core as a promise made and kept, so the same promise is refused on the next page too (`Promises.justPaid`).
module RPGGen.Core.Rewards

/// Why a promise that only repeats the payment goes. It is no fault to repair: a second answer may lose the pay.
let paidHere = "this answer already pays that reward"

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

/// What each payment of the answer brings a member, in cp: coin, or treasure made in their hands. A promise paid by code
/// (`PayPromise`) is judged by `Promises`.
let private payments (accepted: (int * Op * World) list) =
    accepted
    |> List.choose (fun (_, op, world) ->
        match op with
        | ChangeGold(who, cp) when cp > 0 && List.contains who world.Party -> Some cp
        | CreateItem({ Category = ItemCategory.Treasure
                       ValueCp = Some value
                       Destination = Destination target } as spec) when
            value > 0
            && Denials.holderOf world Set.empty target
               |> Option.exists (fun holder -> List.contains holder world.Party)
            ->
            Some(int (min (int64 value * int64 (max 1 spec.Quantity)) (int64 System.Int32.MaxValue)))
        | _ -> None)

/// The sum is what the answer pays, in all or in one of its payments. Any other sum may be a part, with more to come.
let private isPaid (payments: int list) (cp: int) =
    cp > 0 && (List.contains cp payments || int64 cp = (payments |> List.sumBy int64))

/// Each thing a member hands to somebody outside the party in the answer, with the one who takes it.
let private handedIn (accepted: (int * Op * World) list) =
    accepted
    |> List.choose (fun (_, op, world) ->
        match op with
        | TransferItem(item, Destination target) ->
            let inParty who = List.contains who world.Party

            match Denials.holderOf world Set.empty (Id.item item), Denials.holderOf world Set.empty target with
            | Some giver, Some taker when inParty giver && not (inParty taker) -> Some(item, taker)
            | _ -> None
        | _ -> None)

/// The promises of an answer that finishes a quest which are no reward of their own, by position, each with its reason: one
/// of the sum the answer pays (`paidHere`), and one of the very thing the party has just handed that person, which goes the
/// same way beside a payment and is refused when nothing else is paid. `accepted`: as `Promises.duplicates` takes them.
let repeated (accepted: (int * Op * World) list) : (int * string) list =
    match accepted with
    | (_, _, start) :: _ when not (finished start accepted).IsEmpty ->
        let payments = payments accepted
        let handedIn = handedIn accepted

        accepted
        |> List.choose (fun (index, op, _) ->
            match op with
            | PromiseReward(_, cp, None, _) when isPaid payments cp -> Some(index, paidHere)
            | PromiseReward(who, _, Some item, _) when List.contains (item, who) handedIn ->
                if payments.IsEmpty then
                    Some(
                        index,
                        "the party has just handed this over, so it is not their reward: promise or pay the reward of the quest"
                    )
                else
                    Some(index, paidHere)
            | _ -> None)
    | _ -> []

/// What Core keeps of a reward paid without a promise's own payment, as events that move no coin: the promise already open for
/// that sum is kept; else one is recorded as made and kept, by whoever wrote the dropped promise (`dropped`: the ops that
/// `repeated` took out as `paidHere`) or, with none, by the one person the party handed something to. Nothing when no quest is finished
/// or no coin is paid. `after`: the world the answer leaves.
let kept (accepted: (Op * World) list) (dropped: Op list) (after: World) : Event list =
    let accepted = accepted |> List.mapi (fun index (op, world) -> index, op, world)

    match accepted with
    | (_, _, start) :: _ ->
        let quests = finished start accepted
        let payments = payments accepted
        let paysPromise = accepted |> List.exists (fun (_, op, _) -> op.IsPayPromise)

        let promised =
            dropped
            |> List.tryPick (function
                | PromiseReward(who, cp, None, _) -> Some(who, cp)
                | _ -> None)

        let takers = handedIn accepted |> List.map snd |> List.distinct

        let from =
            match promised, takers with
            | Some(who, _), _ -> Some who
            | None, [ taker ] -> Some taker
            | None, _ -> None

        match quests, from with
        | quest :: _, Some from when not payments.IsEmpty && not paysPromise ->
            let owed = Promises.opened after |> List.filter (fun promise -> promise.From = from)

            match owed |> List.tryFind (fun promise -> isPaid payments promise.Cp) with
            | Some promise -> [ PromiseKept promise.Id ]
            // A debt of another sum is still owed, and one person has one open promise at a time.
            | None when not owed.IsEmpty -> []
            | None ->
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
                        Cp = sum
                        Item = None
                        For = quest.Title
                        Made = after.Clock
                        Open = true }
                  PromiseKept id ]
        | _ -> []
    | [] -> []
