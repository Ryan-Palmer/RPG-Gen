/// A payment between two people is one thing (docs/design/both-sides.md): when the rules refuse one side of it, the other side is
/// refused too, and so is the thing that was sold for it. The repair is then asked for both or neither. Only where the answer wrote
/// both sides, and the log knows both people: a side that was never written is nobody's fault here (one-sided-gold.md).
module RPGGen.Core.BothSides

let private coinReason =
    "the other side of this payment was refused, so no coin changes hands: write both sides or neither"

let private thingReason =
    "the coin for this was refused, so it is not handed over: write the thing and its coin, or neither"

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
                | index, ChangeGold(who, gold), _ -> Some(index, who, int64 gold)
                | _ -> None)

        let out =
            rejected
            |> List.choose (function
                | ChangeGold(who, gold) when start.Characters.ContainsKey who -> Some(who, int64 gold)
                | _ -> None)

        /// The coin that stands without what stands whole: a payer and a taker of one sum.
        let single =
            (stood, stood)
            ||> List.fold (fun left (index, who, gold) ->
                let isLeft = left |> List.exists (fun (at, _, _) -> at = index)

                match left |> List.tryFind (fun (_, other, sum) -> other <> who && sum = -gold) with
                | Some(at, _, _) when isLeft -> left |> List.filter (fun (one, _, _) -> one <> at && one <> index)
                | _ -> left)

        /// The other side of each refused one; or, of a payment in shares, all of it. Two refused of one sum, or two that stand: nobody can
        /// tell whose the side is, so it stands.
        let others =
            let exact =
                out
                |> List.filter (fun (_, gold) -> out |> List.filter (snd >> (=) gold) |> List.length = 1)
                |> List.choose (fun (who, gold) ->
                    match
                        single
                        |> List.filter (fun (_, other, sum) ->
                            other <> who
                            && sum = -gold
                            // Bram's refused share of the pay is not what Mira spends beside it.
                            && (out.Length = 1 || not (isHero who && isHero other)))
                    with
                    | [ one ] -> Some one
                    | _ -> None)

            let stands = single |> List.sumBy (fun (_, _, gold) -> gold)

            // What stands comes to nothing: it is whole already.
            if stands = 0L then
                []
            elif not exact.IsEmpty then
                exact
            elif
                stands + (out |> List.sumBy snd) = 0L
                && not (single |> List.exists (fun (_, who, _) -> out |> List.exists (fst >> (=) who)))
            then
                single
            else
                []

        let undone = out @ (others |> List.map (fun (_, who, gold) -> who, gold))
        let sellers = undone |> List.filter (fun (who, gold) -> gold > 0L && isHero who) |> List.map fst
        let buyers = undone |> List.filter (fun (who, gold) -> gold < 0L && not (isHero who)) |> List.map fst

        /// A quest's or a promise's thing goes to its giver whatever is paid.
        let isAsked (item: ItemId) =
            start.Items.TryFind item
            |> Option.exists (fun item ->
                Seq.append
                    (start.Quests.Values |> Seq.map (fun quest -> $"{quest.Title} {quest.Goal}"))
                    (start.Promises |> Seq.map _.For)
                |> Seq.exists (fun text -> Cues.namesThing text item))

        let isSold (world: World) op =
            match op with
            | TransferItem(item, Destination target) ->
                let isWith people place =
                    Denials.holderOf world Set.empty place |> Option.exists (fun who -> List.contains who people)

                isWith sellers (Id.item item) && isWith buyers target && not (isAsked item)
            | _ -> false

        let coin = others |> List.map (fun (index, _, _) -> index, coinReason)

        let things =
            accepted
            |> List.filter (fun (_, op, world) -> isSold world op)
            |> List.map (fun (index, _, _) -> index, thingReason)

        List.distinct coin @ things
