/// A promised payment is filled in by code (#270, docs/design/promise-pay.md). The Resolver says which promise is kept,
/// whether in full, and how the members share it (`KeepPromise`); Core knows the amount and the item, so code writes the
/// `PayPromise` ops the rules judge.
module RPGGen.Core.Payments

/// The shares made to add up to `owed`, the first member taking what rounding leaves. A first share of the whole sum is
/// the coin collected, before the others are given theirs out of it; any other sums are kept in proportion.
let divide (owed: int) (shares: PromiseShare list) : PromiseShare list =
    let written =
        shares
        |> List.groupBy _.Member
        |> List.map (fun (who, own) -> who, own |> List.sumBy (fun share -> int64 (max 0 share.Amount)))

    let weights =
        match written with
        | [] -> []
        | (first, collected) :: others ->
            let given = others |> List.sumBy snd

            if collected = int64 owed && given < collected then (first, collected - given) :: others
            elif collected + given = 0L then written |> List.map (fun (who, _) -> who, 1L)
            else written

    let total = weights |> List.sumBy snd
    let shared = weights |> List.map (fun (who, weight) -> who, int (int64 owed * weight / total))
    let left = owed - List.sumBy snd shared

    shared
    |> List.mapi (fun index (who, gold) ->
        { Member = who
          Amount = if index = 0 then gold + left else gold })
    |> List.filter (fun share -> share.Amount > 0)

/// Of the party, but nobody to put coin into the hands of.
let private isNoTaker (world: World) (who: CharacterId) =
    let member' = world.Characters[who]
    World.isAnimal member' || member'.Life = Dead

/// The payment of one promise as Core's ops. One no longer owed, or with nobody of the party to take it, is left for the
/// rules to refuse with their reason. A promiser who has joined the party (#224) takes no share: it goes to the others. Nor
/// does an animal (#319) or a dead hero: a living one takes it.
let private pay (world: World) (id: PromiseId) (inFull: bool) (shares: PromiseShare list) : Op list =
    let promise = Promises.opened world |> List.tryFind (fun promise -> promise.Id = id)
    let inParty = shares |> List.filter (fun share -> List.contains share.Member world.Party)

    let takers =
        Harm.livingHeroes world
        |> List.map _.Id
        |> List.filter (fun who -> promise |> Option.forall (fun promise -> promise.From <> who))

    let ofOthers = inParty |> List.filter (fun share -> isNoTaker world share.Member)

    let taking =
        match inParty |> List.filter (fun share -> List.contains share.Member takers) with
        | [] when shares.IsEmpty || not ofOthers.IsEmpty ->
            takers
            |> List.truncate 1
            |> List.map (fun who ->
                { Member = who
                  Amount = ofOthers |> List.sumBy _.Amount })
        | [] -> shares
        | members -> members

    match promise, taking with
    | _, [] -> []
    | None, first :: _ -> [ PayPromise(id, first.Member, max 0 first.Amount, []) ]
    | Some { Item = Some item }, first :: _ -> [ PayPromise(id, first.Member, 0, [ item ]) ]
    | Some promise, _ ->
        let whole = inFull || shares.IsEmpty || List.sumBy _.Amount inParty >= promise.Amount

        // In part, what was meant for one who cannot take it is the first hero's.
        let inPart =
            match taking with
            | first :: others when List.contains first inParty ->
                { first with
                    Amount = first.Amount + List.sumBy _.Amount ofOthers }
                :: others
            | _ -> taking

        (if whole then divide promise.Amount taking else inPart)
        |> List.map (fun share -> PayPromise(id, share.Member, share.Amount, []))

/// The payment written a second time: the promiser's purse (their treasure worth exactly the sum paid, or that sum out
/// of their coin, whole or share by share), or a member's own share as loose coin. The share is no repeat when the coin may have another
/// source or use: the answer sells something, or members move other sums or get goods for what they pay. The rules judge those
/// (`Promises.duplicates`).
let private repeats (world: World) (payments: Op list) (ops: Op list) : Op list =
    let paid =
        payments
        |> List.choose (function
            | PayPromise(id, who, gold, []) when gold > 0 ->
                world.Promises
                |> List.tryFind (fun promise -> promise.Id = id)
                |> Option.map (fun promise -> promise.From, who, gold)
            | _ -> None)

    let sums =
        paid
        |> List.groupBy (fun (from, _, _) -> from)
        |> List.map (fun (from, own) -> from, own |> List.sumBy (fun (_, _, gold) -> gold))

    let isPurse op =
        match op with
        | ChangeGold(who, gold) ->
            sums |> List.contains (who, -gold)
            || paid |> List.exists (fun (from, _, share) -> from = who && share = -gold)
        | TransferItem(id, _) ->
            sums
            |> List.exists (fun (from, sum) -> Promises.holds world from id && Promises.worth world.Items[id] = sum)
        | _ -> false

    let isShare op =
        match op with
        | ChangeGold(who, gold) -> paid |> List.exists (fun (_, member', share) -> member' = who && share = abs gold)
        | _ -> false

    let sold = ops |> List.exists (Promises.sells world (List.map fst sums))

    let payouts =
        ops
        |> List.filter (fun op ->
            match op with
            | ChangeGold(who, gold) -> gold < 0 && List.contains who world.Party && not (isPurse op)
            | _ -> false)

    let onlyShares =
        ops
        |> List.forall (fun op ->
            match op with
            | ChangeGold(who, _) -> isShare op || isPurse op || not (List.contains who world.Party)
            | TransferItem _ -> isPurse op
            | CreateItem _ -> false
            | _ -> true)

    let sharesAgain = not sold && (payouts.IsEmpty || onlyShares)
    ops |> List.filter (fun op -> isPurse op || (sharesAgain && isShare op))

/// A purse handed to a member with no `KeepPromise`: treasure of a promiser's worth exactly the coin they owe is that
/// promise paid, so it is closed. The first handover only.
let private purses (world: World) (kept: Set<PromiseId>) (ops: Op list) : Op list =
    let owed =
        Promises.opened world
        |> List.filter (fun promise -> promise.Item.IsNone && not (kept.Contains promise.Id))

    ops
    |> List.mapFold
        (fun (paid: Set<PromiseId>) op ->
            match op with
            | TransferItem(id, Destination target) ->
                let promise =
                    owed
                    |> List.tryFind (fun promise ->
                        not (paid.Contains promise.Id)
                        && Promises.holds world promise.From id
                        && Promises.worth world.Items[id] = promise.Amount)

                let isOwing who = promise |> Option.exists (fun promise -> promise.From = who)

                // A purse hung on an animal of the party's, or given to a dead hero, is a living one's (#319).
                let taker =
                    world.Party
                    |> List.tryFind (fun who -> Id.character who = target && not (isOwing who))
                    |> Option.bind (fun who ->
                        if isNoTaker world who then
                            Harm.livingHeroes world |> List.map _.Id |> List.tryFind (isOwing >> not)
                        else
                            Some who)

                match promise, taker with
                | Some promise, Some taker -> PayPromise(promise.Id, taker, 0, [ id ]), paid.Add promise.Id
                | _ -> op, paid
            | _ -> op, paid)
        Set.empty
    |> fst

/// The answer with each promise's payment filled in, where the answer first pays it. A promise kept by two ops is one
/// payment, with the shares of both. With no shares, the party's first member takes it all.
/// Coin or a purse that only repeats the payment goes, and a purse alone is the payment.
let fill (world: World) (ops: Op list) : Op list =
    let kept =
        ops
        |> List.choose (function
            | KeepPromise(id, inFull, shares) -> Some(id, (inFull, shares))
            | _ -> None)
        |> List.groupBy fst
        |> List.map (fun (id, parts) ->
            let parts = List.map snd parts
            id, pay world id (parts |> List.exists fst) (parts |> List.collect snd))
        |> Map.ofList

    let repeated = repeats world (kept.Values |> List.concat) ops

    ops
    |> List.filter (fun op -> not (List.contains op repeated))
    |> List.mapFold
        (fun (paid: Set<PromiseId>) op ->
            match op with
            | KeepPromise(id, _, _) when paid.Contains id -> [], paid
            | KeepPromise(id, _, _) -> kept[id], paid.Add id
            | _ -> [ op ], paid)
        Set.empty
    |> fst
    |> List.concat
    |> purses world (kept |> Map.keys |> Set.ofSeq)
