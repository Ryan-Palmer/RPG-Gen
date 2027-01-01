/// A payment between two people is one thing (docs/design/both-sides.md): when the rules refuse one side of it, the other side is
/// refused too, and so is the thing that was sold for it. The repair is then asked for both or neither. Only where the answer wrote
/// both sides, and the log knows both people: a side that was never written is nobody's fault here (one-sided-gold.md), but for
/// coin of somebody outside the party that nobody gets.
module RPGGen.Core.BothSides

let private coinReason =
    "the other side of this payment was refused, so no coin changes hands: write both sides or neither"

let private thingReason =
    "the coin for this was refused, so it is not handed over: write the thing and its coin, or neither"

let private nobodyReason =
    "nobody in the answer gets this coin: the one who gives coin loses it, and the one who is given it gains it"

/// The coin and the sold things of an answer whose other side was refused, by position, each with its reason. `accepted`: as
/// `Promises.duplicates` takes them; `rejected`: the answer's other ops.
let refused (accepted: (int * Op * World) list) (rejected: Op list) : (int * string) list =
    match accepted with
    | [] -> []
    | (_, _, start) :: _ ->
        let isHero who = List.contains who start.Party

        let stood =
            accepted
            |> List.choose (function
                | index, ChangeGold(who, gold), _ when gold <> 0 -> Some(index, who, int64 gold)
                | _ -> None)

        let written =
            rejected
            |> List.choose (function
                | ChangeGold(who, gold) -> Some(who, int64 gold)
                | _ -> None)

        // Somebody outside the party begins with an empty purse, for the log never says what they own: that they cannot pay shows nothing,
        // unless they keep a shop. The hero has the reward, or the price.
        let out =
            written
            |> List.filter (fun (who, gold) ->
                start.Characters.ContainsKey who && (gold > 0L || isHero who || start.Shops.ContainsKey who))

        let all = written @ (stood |> List.map (fun (_, who, gold) -> who, gold))
        let isOnly gold = all |> List.filter (snd >> (=) gold) |> List.length = 1
        let isSale = accepted |> List.exists (fun (_, op, world) -> Promises.sells world [] op)

        /// Two heroes: only when nobody else has coin here, and nothing is sold, for a price is often written for the wrong one of them.
        let mayPair who other = not (isHero who && isHero other) || (all.Length = 2 && not isSale)

        let pairs =
            out
            |> List.collect (fun (who, gold) ->
                stood
                |> List.filter (fun (_, other, sum) ->
                    sum = -gold && other <> who && isOnly gold && isOnly sum && mayPair who other))

        /// One pays for all, or one gets it all, and a payer is refused. Not when a sum has its own other side: those are payments apart.
        let isShared =
            let sideOf isTheirs = all |> List.filter (snd >> isTheirs) |> List.distinctBy fst |> List.length

            (sideOf (fun gold -> gold < 0L) = 1 || sideOf (fun gold -> gold > 0L) = 1)
            && List.sumBy snd all = 0L
            && not (all |> List.exists (fun (_, gold) -> all |> List.exists (snd >> (=) -gold)))
            && not out.IsEmpty
            && out.Length = written.Length
            && out |> List.forall (fun (_, gold) -> gold < 0L)
            && not (isSale && all |> List.forall (fst >> isHero))

        /// The answer shows what a hero has coin for: a promise paid, a quest's end, a thing that goes to somebody else.
        let isEarned =
            accepted
            |> List.exists (fun (_, op, world) ->
                match op with
                | PayPromise _
                | CompleteQuest _ -> true
                | TransferItem(item, Destination target) ->
                    let isWithHero place = Denials.holderOf world Set.empty place |> Option.exists isHero
                    isWithHero (Id.item item) && not (isWithHero target)
                | _ -> false)

        /// Each hero's coin adds up to nothing, and nobody else pays any: the giver's side was written for the hero. What stands of it is
        /// from nobody.
        let isOwn =
            out |> List.exists (fun (who, gold) -> gold < 0L && isHero who)
            && all |> List.forall (fun (who, gold) -> isHero who || gold > 0L)
            && all
               |> List.filter (fst >> isHero)
               |> List.groupBy fst
               |> List.forall (fun (_, own) -> List.sumBy snd own = 0L)
            && not isEarned

        /// The other side of what was refused. When nobody can tell whose a side is, it stands; and so does all
        /// that adds up to nothing, for it is whole.
        let others =
            if stood |> List.sumBy (fun (_, _, gold) -> gold) = 0L then []
            elif isOwn then stood
            elif not pairs.IsEmpty then pairs
            elif isShared then stood
            else []

        let undone = others |> List.map (fun (_, who, gold) -> who, gold)

        let sellers = out @ undone |> List.filter (fun (who, gold) -> gold > 0L && isHero who) |> List.map fst

        let buyers =
            written @ undone |> List.filter (fun (who, gold) -> gold < 0L && not (isHero who)) |> List.map fst

        /// What goes to somebody who promised the party something, or asked a job of it, may be the proof, whatever else is refused; and so
        /// may any thing beside the end of a quest, or one that a quest names.
        let isProof (item: ItemId) taker =
            start.Promises |> List.exists (fun promise -> promise.From = taker)
            || JobClosed.settledWith start (World.tryCharacter taker start |> Option.toList) <> []
            || rejected @ (accepted |> List.map (fun (_, op, _) -> op)) |> List.exists _.IsCompleteQuest
            || start.Items.TryFind item
               |> Option.exists (fun item ->
                   start.Quests.Values |> Seq.exists (fun quest -> Cues.namesThing $"{quest.Title} {quest.Goal}" item))

        let isSold (world: World) op =
            match op with
            | TransferItem(item, Destination target) ->
                let isWith people place =
                    Denials.holderOf world Set.empty place |> Option.filter (fun who -> List.contains who people)

                (isWith sellers (Id.item item)).IsSome
                && isWith buyers target |> Option.exists (isProof item >> not)
            | _ -> false

        /// Coin of somebody outside the party that nobody gets: most often what a hero gave them, written for the
        /// wrong one, or what they give back (evening 9). An empty purse is refused it already. A treasure that a hero gets, or a promise paid, may hold the coin.
        let toNobody =
            /// The heroes' side as a promise paid, which was refused: the payer keeps the very sum (evening 7, page 39).
            let promised =
                rejected
                |> List.sumBy (function
                    | PayPromise(_, who, gold, _) when isHero who -> int64 gold
                    | _ -> 0L)

            let isGained = all |> List.exists (fun (who, gold) -> gold > 0L && isHero who)

            let unpaid =
                if isGained || accepted |> List.exists (fun (_, op, _) -> op.IsPayPromise) then
                    []
                else
                    stood |> List.filter (fun (_, who, gold) -> not (isHero who) && gold = -promised)

            let isPaid =
                accepted
                |> List.exists (fun (_, op, world) ->
                    let isForHero place = Denials.holderOf world Set.empty place |> Option.exists isHero

                    match op with
                    | PayPromise _ -> true
                    // Cakes that are worth nothing hold no coin.
                    | CreateItem { Destination = Destination target
                                   Category = ItemCategory.Treasure
                                   Worth = worth } -> worth <> Some 0 && isForHero target
                    | TransferItem(item, Destination target) ->
                        isForHero target && world.Items.TryFind item |> Option.exists _.Kind.IsTreasure
                    | _ -> false)

            if not unpaid.IsEmpty then
                unpaid |> List.map (fun (index, _, _) -> index, coinReason)
            elif isPaid || all |> List.exists (fun (_, gold) -> gold > 0L) then
                []
            else
                stood
                |> List.filter (fun (_, who, _) -> not (isHero who))
                |> List.map (fun (index, _, _) -> index, nobodyReason)

        let coin = others |> List.map (fun (index, _, _) -> index, coinReason)

        let things =
            accepted
            |> List.filter (fun (_, op, world) -> isSold world op)
            |> List.map (fun (index, _, _) -> index, thingReason)

        coin @ things @ toNobody
