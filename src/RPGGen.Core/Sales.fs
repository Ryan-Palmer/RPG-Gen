/// A member's own goods sold (#274, docs/design/sale-direction.md): the Resolver often writes a sale backwards (the
/// seller's `ChangeGold` below 0, the buyer's above). Its ops alone look the same as an honest payment beside a
/// handover, so a side question (QuestionPrompts.saleQuestion: SELL, PAY, TRADE or UNCLEAR, from the player's words, two option
/// orders) asks which it is, only when an answer has that shape, and a clear SELL turns the coin round.
module RPGGen.Core.Sales

open FsToolkit.ErrorHandling

/// A thing a member holds, handed to someone outside the party.
type Sale =
    { Item: Item
      Seller: Character
      Buyer: Character }

let private holderOf (world: World) (target: string) =
    Denials.holderOf world Set.empty target |> Option.bind world.Characters.TryFind

/// Ops that move coin or goods, or promise to.
let exchanges (op: Op) =
    op.IsTransferItem || op.IsCreateItem || op.IsChangeGold || op.IsPromiseReward || op.IsPayPromise

/// The handover as a sale: a member's own thing, named by the words, to someone outside the party.
let handedOver (world: World) (input: string) (op: Op) : Sale option =
    let inParty (character: Character) = world.Party |> List.contains character.Id

    match op with
    | TransferItem(id, Destination target) ->
        match world.Items.TryFind id, holderOf world (Id.item id), holderOf world target with
        | Some item, Some seller, Some buyer when inParty seller && not (inParty buyer) && Cues.namesThing input item ->
            Some
                { Item = item
                  Seller = seller
                  Buyer = buyer }
        | _ -> None
    | _ -> None

/// The sale to ask about: the answer hands one thing the words name from the member who holds it to someone outside the
/// party, charges that member, gives the buyer the same sum, and moves nothing else. With any other coin, goods, payment
/// or promise code cannot tell which sum is whose, so nothing is asked and the answer stands as written.
let asked (world: World) (input: string) (ops: Op list) : Sale option =
    let goods, others = ops |> List.filter exchanges |> List.partition _.IsTransferItem

    match goods, others with
    | [ handover ], [ ChangeGold(one, oneGold); ChangeGold(other, otherGold) ] when oneGold = -otherGold && oneGold <> 0 ->
        let payer, payee = if oneGold < 0 then one, other else other, one

        handedOver world input handover
        |> Option.filter (fun sale -> sale.Seller.Id = payer && sale.Buyer.Id = payee)
    | _ -> None

/// TRADE (part exchange) and UNCLEAR leave the answer as written, as PAY does.
let answers = [ "SELL"; "PAY"; "TRADE"; "UNCLEAR" ]

/// Stricter than the rulings' 0.7: turning an honest payment costs more than missing a sale (chosen after the second
/// blind set, docs/design/sale-direction.md section 12).
let threshold = 0.9

/// SELL in every order, by at least the threshold. Missing odds are no answer.
let isSale (odds: Map<string, float> option list) = Odds.allAtLeast threshold answers "SELL" odds

/// The sale the right way round: the buyer pays the seller. Only for an answer `asked` found, whose two sums are the
/// sale's.
let turn (ops: Op list) : Op list =
    ops
    |> List.map (function
        | ChangeGold(who, gold) -> ChangeGold(who, -gold)
        | op -> op)

/// A sale brought down to the list price: the ops, the sums it changed as the Resolver wrote them, and what to tell.
type Capped =
    { Ops: Op list
      Changed: Op list
      Told: string }

/// Listed gear sold in words brings at most its list price (#329, docs/design/gold-only.md section 5), so buying a thing
/// and selling it again never makes a profit, whatever was said or rolled. A larger sum is brought down, never refused.
/// Only a plain sale: every thing the party hands over is one the words name, empty, and listed under its own name (a
/// special blade, a letter or a treasure has no list price), no coin leaves the party, and nothing is made, promised, paid
/// as promised or finished beside it. A thing owed to somebody, or that a quest asks for, is a delivery, not a sale.
let capped (world: World) (input: string) (ops: Op list) : Capped option =
    let inParty who = List.contains who world.Party
    let empty id = world.Items.Values |> Seq.forall (fun item -> item.Holder <> InContainer id)

    let awaited (sale: Sale) =
        Promises.opened world |> List.exists (fun promise -> promise.From = sale.Buyer.Id)
        || world.Quests.Values
           |> Seq.exists (fun quest -> quest.Status = Active && Cues.namesThing quest.Goal sale.Item)

    let price (op: Op) =
        handedOver world input op
        |> Option.filter (fun sale -> empty sale.Item.Id && not (awaited sale))
        |> Option.bind (fun sale -> Srd.listed sale.Item.Name |> Option.map (Srd.buyPrice sale.Item.Quantity))

    let coin, others =
        ops
        |> List.filter (fun op -> exchanges op || op.IsKeepPromise || op.IsCompleteQuest)
        |> List.partition _.IsChangeGold

    let gains, charges =
        coin
        |> List.choose (function
            | ChangeGold(who, gold) -> Some(who, gold)
            | _ -> None)
        |> List.partition (fun (who, _) -> inParty who)

    let plain =
        List.forall (fun (_, gold) -> gold > 0) gains && List.forall (fun (_, gold) -> gold < 0) charges

    match others |> List.traverseOptionM price with
    | Some(_ :: _ as prices) when plain && List.sumBy (snd >> int64) gains > int64 (List.sum prices) ->
        let most = List.sum prices

        // The first sums keep what fits, on each side of the counter.
        let bringDown (left: int) (gold: int) =
            let kept = min left (abs gold)
            kept * sign gold, left - kept

        let lowered, _ =
            ops
            |> List.mapFold
                (fun (gain, charge) op ->
                    match op with
                    | ChangeGold(who, gold) when gold > 0 ->
                        let kept, left = bringDown gain gold
                        ChangeGold(who, kept), (left, charge)
                    | ChangeGold(who, gold) ->
                        let kept, left = bringDown charge gold
                        ChangeGold(who, kept), (gain, left)
                    | _ -> op, (gain, charge))
                (most, most)

        let changed =
            List.zip ops lowered |> List.filter (fun (before, after) -> before <> after) |> List.map fst

        let nothing =
            function
            | ChangeGold(_, 0) -> true
            | _ -> false

        Some
            { Ops = lowered |> List.filter (nothing >> not)
              Changed = changed
              Told = $"The sale brings {Gold.words most} in all, and no more." }
    | _ -> None
