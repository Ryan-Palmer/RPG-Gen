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
        |> List.map (fun (who, own) -> who, own |> List.sumBy (fun share -> int64 (max 0 share.Cp)))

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
    |> List.mapi (fun index (who, cp) ->
        { Member = who
          Cp = if index = 0 then cp + left else cp })
    |> List.filter (fun share -> share.Cp > 0)

/// The payment of one promise as Core's ops. One no longer owed, or with nobody of the party to take it, is left for the
/// rules to refuse with their reason.
let private pay (world: World) (id: PromiseId) (inFull: bool) (shares: PromiseShare list) : Op list =
    let taking =
        match shares |> List.filter (fun share -> List.contains share.Member world.Party) with
        | [] when shares.IsEmpty -> world.Party |> List.truncate 1 |> List.map (fun who -> { Member = who; Cp = 0 })
        | [] -> shares
        | members -> members

    match Promises.opened world |> List.tryFind (fun promise -> promise.Id = id), taking with
    | _, [] -> []
    | None, first :: _ -> [ PayPromise(id, first.Member, max 0 first.Cp, []) ]
    | Some { Item = Some item }, first :: _ -> [ PayPromise(id, first.Member, 0, [ item ]) ]
    | Some promise, _ ->
        let whole = inFull || shares.IsEmpty || List.sumBy _.Cp taking >= promise.Cp

        (if whole then divide promise.Cp taking else taking)
        |> List.map (fun share -> PayPromise(id, share.Member, share.Cp, []))

/// The answer with each promise's payment filled in, where the answer first pays it. A promise kept by two ops is one
/// payment, with the shares of both. With no shares, the party's first member takes it all.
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

    ops
    |> List.mapFold
        (fun (paid: Set<PromiseId>) op ->
            match op with
            | KeepPromise(id, _, _) when paid.Contains id -> [], paid
            | KeepPromise(id, _, _) -> kept[id], paid.Add id
            | _ -> [ op ], paid)
        Set.empty
    |> fst
    |> List.concat
