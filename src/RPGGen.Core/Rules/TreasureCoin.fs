/// A treasure the party gets and its worth in coin as well (#353, docs/design/treasure-coin.md): the same money twice.
/// Read from the whole answer, as `Promises.duplicates` is.
module RPGGen.Core.TreasureCoin

/// The accepted ops that give the party a treasure's worth again, by position, each with its reason. A treasure counts
/// when an op of the answer puts it in a member's hands or pack and a member still holds it at the end, so a purse
/// counted out and gone is no second payment. Coin to members of exactly its worth is refused, as one sum or as shares
/// that add up to it; any other sum stands (a ring and a few coins). Coin the members pay out in the answer covers as
/// much coin up. Someone else's payment of a refused sum goes with it, or they would lose coin that nobody gets.
/// In a sale the coin is the price, so the newly made treasure is what is refused.
/// A worth of 1 gold is left alone: it is what most small finds are worth, so a coin beside one is no sign (#329: 17 honest
/// finds in the saved runs).
/// `idle`: the answer's ops that change nothing, for a purse taken again is one; `accepted`: as `Promises.duplicates`
/// takes them; `after`: the world after them all.
let again (idle: Op list) (accepted: (int * Op * World) list) (after: World) : (int * string) list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let party who = List.contains who start.Party

        let toMember (world: World) (Destination target) =
            Denials.holderOf world Set.empty target |> Option.exists party

        /// The treasures the party has at the end, by id.
        let held =
            after.Items.Values
            |> Seq.filter (fun item ->
                Promises.worth item > 1
                && not (item.Tags.Contains "destroyed")
                && Denials.holderOf after Set.empty (Id.item item.Id) |> Option.exists party)
            |> Seq.map (fun item -> item.Id, item)
            |> Map.ofSeq

        let taken (world: World) (op: Op) =
            match op with
            | TransferItem(item, destination) when toMember world destination -> held.TryFind item
            | _ -> None

        /// The treasures the answer makes in a member's hands, each with the position of its op.
        let made =
            List.zip accepted ((accepted |> List.tail |> List.map (fun (_, _, world) -> world)) @ [ after ])
            |> List.collect (fun ((index, op, before), next) ->
                match op with
                | CreateItem spec when toMember before spec.Destination ->
                    held.Values
                    |> Seq.filter (fun item ->
                        next.Items.ContainsKey item.Id && not (before.Items.ContainsKey item.Id))
                    |> Seq.map (fun item -> index, item)
                    |> Seq.toList
                | _ -> [])

        let treasures =
            (accepted |> List.choose (fun (_, op, world) -> taken world op))
            @ (idle |> List.choose (taken start))
            @ List.map snd made

        let coin =
            accepted
            |> List.choose (fun (index, op, _) ->
                match op with
                | ChangeGold(who, gold) -> Some(index, who, gold)
                | _ -> None)

        let paidOut =
            coin |> List.sumBy (fun (_, who, gold) -> if party who && gold < 0 then -(int64 gold) else 0L)

        /// The coin ups the members' own payments do not cover: the smallest are covered first.
        let ups =
            coin
            |> List.filter (fun (_, who, gold) -> party who && gold > 0)
            |> List.sortBy (fun (_, _, gold) -> gold)
            |> List.fold
                (fun (left, uncovered) (index, _, gold) ->
                    if int64 gold <= left then left - int64 gold, uncovered else left, uncovered @ [ index, gold ])
                (paidOut, [])
            |> snd

        let total = ups |> List.sumBy (snd >> int64)

        /// Goods for coin; a thing handed in for a finished quest is its proof, not a sale.
        let sale =
            accepted |> List.exists (fun (_, op, world) -> Promises.sells world [] op)
            && not (accepted |> List.exists (fun (_, op, _) -> op.IsCompleteQuest))

        if sale then
            made
            |> List.filter (fun (_, item) ->
                let worth = Promises.worth item
                int64 worth = total || ups |> List.exists (snd >> (=) worth))
            |> List.map (fun (index, item) ->
                index,
                $"the coin in this answer already pays {Gold.words (Promises.worth item)}, so the {item.Name} is the same money again; leave the CreateItem out")
        else
            let worthOf (gold: int64) = treasures |> List.tryFind (Promises.worth >> int64 >> (=) gold)

            let same =
                match
                    ups
                    |> List.choose (fun (index, gold) ->
                        worthOf (int64 gold) |> Option.map (fun item -> index, gold, item))
                with
                | [] ->
                    worthOf total
                    |> Option.map (fun item -> ups |> List.map (fun (index, gold) -> index, gold, item))
                    |> Option.defaultValue []
                | same -> same

            let sum = same |> List.sumBy (fun (_, gold, _) -> int64 gold)

            /// Coin someone outside the party pays: a refused sum, or all of them together.
            let theirs =
                coin
                |> List.choose (fun (index, who, gold) ->
                    if party who || gold >= 0 then
                        None
                    else
                        same
                        |> List.tryFind (fun (_, up, _) -> -gold = up || -(int64 gold) = sum)
                        |> Option.map (fun (_, _, item) -> index, gold, item))

            same @ theirs
            |> List.map (fun (index, _, item) ->
                index,
                $"the {item.Name} is worth {Gold.words (Promises.worth item)} already, so this coin is the same money again; leave the ChangeGold out")
