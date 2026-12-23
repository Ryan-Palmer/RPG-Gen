/// A member's own goods sold (#274, docs/design/sale-direction.md): the Resolver often writes a sale backwards (the
/// seller's `ChangeGold` below 0, the buyer's above). Its ops alone look the same as an honest payment beside a
/// handover, so a side question (QuestionPrompts.saleQuestion: SELL, PAY, TRADE or UNCLEAR, from the player's words, two option
/// orders) asks which it is, only when an answer has that shape, and a clear SELL turns the coin round.
module RPGGen.Core.Sales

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
    | [ handover ], [ ChangeGold(one, oneCp); ChangeGold(other, otherCp) ] when oneCp = -otherCp && oneCp <> 0 ->
        let payer, payee = if oneCp < 0 then one, other else other, one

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

/// Coin for an animal of the party's goes to a hero (#319): what a mule carried is sold, and the mule has no purse.
let toHeroes (world: World) (ops: Op list) : Op list =
    let isMule who = List.contains who world.Party && world.Characters.TryFind who |> Option.exists World.isAnimal

    match World.heroes world |> List.tryFind Sheet.canAct with
    | None -> ops
    | Some hero ->
        ops
        |> List.map (function
            | ChangeGold(who, cp) when cp > 0 && isMule who -> ChangeGold(hero.Id, cp)
            | op -> op)

/// The sale the right way round: the buyer pays the seller. Only for an answer `asked` found, whose two sums are the
/// sale's.
let turn (ops: Op list) : Op list =
    ops
    |> List.map (function
        | ChangeGold(who, cp) -> ChangeGold(who, -cp)
        | op -> op)
