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

let private inParty (world: World) (character: Character) = world.Party |> List.contains character.Id

/// Do the words name the thing? The last of a kit's "Daggers" is "the dagger".
let private isNamed (input: string) (item: Item) =
    Cues.namesThing input item
    || Cues.namesThing
        input
        { item with
            Name = item.Name.TrimEnd 's' }

let private handedTo mayBuy (world: World) (input: string) (op: Op) : Sale option =
    match op with
    | TransferItem(id, Destination target) ->
        match world.Items.TryFind id, holderOf world (Id.item id), holderOf world target with
        | Some item, Some seller, Some buyer when inParty world seller && mayBuy buyer && isNamed input item ->
            Some
                { Item = item
                  Seller = seller
                  Buyer = buyer }
        | _ -> None
    | _ -> None

/// The handover as a sale: a member's own thing, named by the words, to someone outside the party.
let handedOver (world: World) (input: string) (op: Op) : Sale option = handedTo (inParty world >> not) world input op

/// A thing goes from one of the party to another.
let private isWithin (world: World) (op: Op) =
    match op with
    | TransferItem(id, Destination target) ->
        [ holderOf world (Id.item id); holderOf world target ]
        |> List.forall (Option.exists (inParty world))
    | _ -> false

/// The sale to ask about: the answer hands one thing the words name from the member who holds it to someone outside the
/// party, or to a companion, charges that member, gives the buyer the same sum, and moves nothing else but what the party passes among
/// themselves (docs/design/sale-direction.md section 17). With any other coin, goods, payment
/// or promise code cannot tell which sum is whose, so nothing is asked and the answer stands as written.
let asked (world: World) (input: string) (ops: Op list) : Sale option =
    let goods, others = ops |> List.filter exchanges |> List.partition _.IsTransferItem

    match others with
    | [ ChangeGold(one, oneGold); ChangeGold(other, otherGold) ] when oneGold = -otherGold && oneGold <> 0 ->
        let payer, payee = if oneGold < 0 then one, other else other, one

        let isForPayee =
            function
            | TransferItem(_, Destination target) -> holderOf world target |> Option.exists (_.Id >> (=) payee)
            | _ -> false

        let mayBuy (buyer: Character) =
            buyer.Id = payee
            && (not (inParty world buyer) || (buyer.Joined.IsSome && not (World.isAnimal buyer)))

        match goods |> List.filter (fun op -> isForPayee op || not (isWithin world op)) with
        | [ handover ] -> handedTo mayBuy world input handover |> Option.filter (fun sale -> sale.Seller.Id = payer)
        | _ -> None
    | _ -> None

/// TRADE (part exchange) and UNCLEAR leave the answer as written, as PAY does.
let answers = [ "SELL"; "PAY"; "TRADE"; "UNCLEAR" ]

/// Stricter than the rulings' 0.7: turning an honest payment costs more than missing a sale (chosen after the second
/// blind set, docs/design/sale-direction.md section 12).
let threshold = 0.9

/// SELL in every order, by at least the threshold. Missing odds are no answer.
let isSale (odds: Map<string, float> option list) = Odds.allAtLeast threshold answers "SELL" odds

/// Whose purse the coin for a thing goes to: whoever had the thing, or a hero when an animal of the party's carried it.
let payee (world: World) (seller: Character) : CharacterId =
    if World.isAnimal seller then
        World.heroes world |> List.tryFind Sheet.canAct |> Option.map _.Id |> Option.defaultValue seller.Id
    else
        seller.Id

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
        | ChangeGold(who, gold) -> ChangeGold(who, -gold)
        | op -> op)

/// A sale in words as it stands: the ops, those it changed as the Resolver wrote them, and what to tell of that ("" if
/// nothing changed). `ToShop`: the shopkeeper who bought, and what.
type Capped =
    { Ops: Op list
      Changed: Op list
      Told: string
      ToShop: (CharacterId * Item list) option }

let private isNothing =
    function
    | ChangeGold(_, 0) -> true
    | _ -> false

/// The gold of the ops, on each side, brought down to `most`: the first sums keep what fits.
let private bringDown (most: int) (ops: Op list) =
    let fit (left: int) (gold: int) =
        let kept = min left (abs gold)
        kept * sign gold, left - kept

    ops
    |> List.mapFold
        (fun (gain, charge) op ->
            match op with
            | ChangeGold(who, gold) when gold > 0 ->
                let kept, left = fit gain gold
                ChangeGold(who, kept), (left, charge)
            | ChangeGold(who, gold) ->
                let kept, left = fit charge gold
                ChangeGold(who, kept), (gain, left)
            | _ -> op, (gain, charge))
        (most, most)
    |> fst

/// A thing owed to somebody, or that a quest asks for: handing it over is a delivery, not a sale.
let awaited (world: World) (sale: Sale) =
    Promises.opened world |> List.exists (fun promise -> promise.From = sale.Buyer.Id)
    || QuestPaid.isAwaited world sale.Buyer.Id sale.Item

let private coinOf (ops: Op list) =
    ops
    |> List.choose (function
        | ChangeGold(who, gold) -> Some(who, gold)
        | _ -> None)

/// The sales that `asked` does not know (docs/design/sale-direction.md section 20), each to be asked about, and the answer when all of them
/// are sales. Several things go from one member to one buyer, and only that member pays; or a member sells to another member, and
/// the answer charges the seller, or, when a companion buys, has only one of the two sides. A stranger's own side is not filled in: nobody sees that purse.
let askedWider (world: World) (input: string) (ops: Op list) : (Sale list * Op list) option =
    let isBuyer (buyer: Character) = not (World.isAnimal buyer)

    let goods, others =
        ops
        |> List.filter (fun op -> exchanges op || op.IsKeepPromise || op.IsCompleteQuest)
        |> List.partition _.IsTransferItem

    let charges, gains = coinOf others |> List.partition (fun (_, gold) -> gold < 0)
    let sum coin = coin |> List.sumBy (snd >> int64 >> abs)

    let salesTo buyer goods =
        goods
        |> List.distinct
        |> List.traverseOptionM (handedTo (fun one -> one.Id = buyer && isBuyer one) world input)
        |> Option.filter (fun sales ->
            (sales |> List.distinctBy _.Seller.Id).Length = 1 && not (sales |> List.exists (awaited world)))

    /// What the party passes among themselves is no part of a sale to somebody else, nor is what another member than the one who is
    /// charged gives (section 22).
    let toBuyer seller buyer =
        let isAnothers id =
            holderOf world (Id.item id)
            |> Option.exists (fun holder -> inParty world holder && holder.Id <> seller && holder.Id <> buyer)

        goods
        |> List.filter (function
            | TransferItem(id, Destination target) as op ->
                not (isAnothers id)
                && (not (isWithin world op) || holderOf world target |> Option.exists (_.Id >> (=) buyer))
            | _ -> true)

    let one coin = coin |> List.map fst |> List.distinct

    if others |> List.exists (_.IsChangeGold >> not) then
        None
    else
        match one charges, one gains with
        | [ payer ], [ payee ] when sum charges = sum gains && payer <> payee ->
            toBuyer payer payee
            |> salesTo payee
            // More sums than things: one of them is for something else.
            |> Option.filter (fun sales ->
                sales.Head.Seller.Id = payer && max charges.Length gains.Length <= sales.Length)
            |> Option.map (fun sales ->
                sales,
                ops
                |> List.map (function
                    | ChangeGold(who, gold) -> ChangeGold(who, -gold)
                    | op -> op))
        | [ who ], []
        | [], [ who ] when others.Length = 1 && List.contains who world.Party ->
            // Whoever of the two it is written for.
            goods
            |> List.filter (isWithin world)
            |> List.choose (handedTo isBuyer world input)
            |> List.distinctBy _.Item.Id
            |> function
                | [ sale ] when
                    goods |> List.forall (isWithin world)
                    && sale.Seller.Id <> sale.Buyer.Id
                    && sale.Buyer.Joined.IsSome
                    && List.contains who [ sale.Seller.Id; sale.Buyer.Id ]
                    ->
                    let price = int (sum (charges @ gains))

                    Some(
                        [ sale ],
                        (ops |> List.filter (_.IsChangeGold >> not))
                        @ [ ChangeGold(sale.Seller.Id, price); ChangeGold(sale.Buyer.Id, -price) ]
                    )
                | _ -> None
        | _ -> None

/// Whether coin came to the party on one of the last two pages, not the opening's own: the sale may be paid already, and the
/// thing handed over now.
let paidLately (world: World) (pages: Page list) =
    pages
    |> List.skip (max 0 (pages.Length - 2))
    |> List.filter (fun page -> page.Number > 0)
    |> List.collect Evolve.pageEvents
    |> List.exists (function
        | GoldChanged(who, gold) -> gold > 0 && List.contains who world.Party
        | _ -> false)

/// A thing of a member's own, named by the words, that goes to a shopkeeper, or to somebody who has the coin for it, while the
/// party gets nothing for it (#586): the sale to ask about, the price, and the answer with the price paid. What the counter does
/// not take (a quest's thing) has the price 0: then it is not handed over. A promise by the buyer for that very thing, of no more
/// than the price, is the sale said another way, and goes with it (#582).
let unpaid (world: World) (input: string) (ops: Op list) : (Sale * int * Op list) option =
    let inParty who = List.contains who world.Party
    let empty id = world.Items.Values |> Seq.forall (fun item -> item.Holder <> InContainer id)

    // "-10" and "+10" for one hero is nothing.
    let gold =
        ops
        |> List.sumBy (function
            | ChangeGold(who, gold) when inParty who -> gold
            | _ -> 0)

    let getsSomething =
        gold > 0
        || ops
           |> List.exists (fun op ->
               match op with
               | CreateItem { Destination = Destination target } ->
                   holderOf world target |> Option.exists (_.Id >> inParty)
               | TransferItem(id, Destination target) ->
                   holderOf world target |> Option.exists (_.Id >> inParty)
                   && (holderOf world (Id.item id) |> Option.forall (_.Id >> inParty >> not))
               | KeepPromise _
               | PayPromise _
               | CompleteQuest _ -> true
               | _ -> false)

    match ops |> List.choose (handedOver world input) |> List.distinctBy _.Item.Id with
    | [ sale ] when
        world.Combat.IsNone
        && not getsSomething
        // Coin that goes to somebody else is for another thing.
        && ops
           |> List.forall (function
               | ChangeGold(who, gold) -> gold <= 0 || inParty who || who = sale.Buyer.Id
               | _ -> true)
        && empty sale.Item.Id
        && not (awaited world sale)
        && sale.Buyer.Attitude <> Hostile
        ->
        let price =
            match world.Shops.TryFind sale.Buyer.Id with
            | Some shop when shop.Till > 0 && Trade.buys world sale.Item && (Trade.givenFor sale.Item).IsSome ->
                Some(Trade.mostInWords world shop false [ sale.Item ])
            | Some _ when not (Trade.buys world sale.Item) -> Some 0
            | Some _ -> None
            | None -> Trade.givenFor sale.Item |> Option.filter (fun price -> price > 0 && price <= sale.Buyer.Purse)

        let payee = payee world sale.Seller

        let others =
            ops
            |> List.filter (function
                // Another member's charge too: a sale costs nobody of the party anything.
                | ChangeGold _ -> false
                | PromiseReward _ -> false
                | _ -> true)

        /// Any other promise may be for an errand or a favour: it stands, and nothing is asked.
        let isOfSale price =
            let promised =
                ops
                |> List.choose (function
                    | PromiseReward(who, gold, thing, reason) -> Some(who, gold, thing, reason)
                    | _ -> None)

            promised.IsEmpty
            || (not (ops |> List.exists _.IsStartQuest)
                && (promised |> List.sumBy (fun (_, gold, _, _) -> gold)) <= price
                && promised
                   |> List.forall (fun (who, gold, thing, reason) ->
                       who = sale.Buyer.Id
                       && (thing = Some sale.Item.Id || (thing.IsNone && gold > 0 && Cues.namesThing reason sale.Item))))

        match price |> Option.filter isOfSale with
        | None -> None
        | Some 0 -> Some(sale, 0, others |> List.filter (handedOver world input >> Option.isNone))
        | Some price -> Some(sale, price, others @ [ ChangeGold(payee, price); ChangeGold(sale.Buyer.Id, -price) ])
    | _ -> None

/// What the page is told of a sale that code has priced.
let soldFor (world: World) (sale: Sale) (price: int) =
    $"{sale.Buyer.Name} takes the {sale.Item.Name} and pays {world.Characters[payee world sale.Seller].Name} {Gold.words price} for it."

/// Listed gear sold in words brings at most its list price (#329, docs/design/gold-only.md section 5), so buying a thing
/// and selling it again never makes a profit, whatever was said or rolled. A larger sum is brought down, never refused.
/// Only a plain sale: every thing the party hands over (not to each other) is one the words name, empty, and listed under its own name (a
/// special blade, a letter or a treasure has no list price), no coin leaves the party, and nothing is made, promised, paid
/// as promised or finished beside it. A thing owed to somebody, or that a quest asks for, is a delivery, not a sale.
///
/// Somebody who keeps a shop pays what their counter pays (#328, `Trade.mostInWords`), for treasure and special things
/// too, and out of their till, not their purse. What the counter does not take is not sold. `won`: the party won a bargaining roll on the page.
let capped (world: World) (won: bool) (input: string) (ops: Op list) : Capped option =
    let inParty who = List.contains who world.Party
    let empty id = world.Items.Values |> Seq.forall (fun item -> item.Holder <> InContainer id)

    let sold (op: Op) =
        handedOver world input op
        |> Option.filter (fun sale -> empty sale.Item.Id && not (awaited world sale))

    let coin, others =
        ops
        |> List.filter (fun op -> (exchanges op || op.IsKeepPromise || op.IsCompleteQuest) && not (isWithin world op))
        |> List.partition _.IsChangeGold

    let gains, charges =
        coin
        |> List.choose (function
            | ChangeGold(who, gold) -> Some(who, gold)
            | _ -> None)
        |> List.partition (fun (who, _) -> inParty who)

    let plain =
        not gains.IsEmpty
        && List.forall (fun (_, gold) -> gold > 0) gains
        && List.forall (fun (_, gold) -> gold < 0) charges

    let brought = gains |> List.sumBy (snd >> int64)

    /// The answer's sums brought down to `most`, and those that were changed.
    let lower most ops =
        if brought <= int64 most then
            ops, []
        else
            let lowered = bringDown most ops

            lowered |> List.filter (isNothing >> not),
            List.zip ops lowered |> List.filter (fun (before, after) -> before <> after) |> List.map fst

    let told changed most =
        if List.isEmpty changed then "" else $"The sale brings {Gold.words most} in all, and no more."

    let toShop (trader: Character) (sales: Sale list) =
        let shop = world.Shops[trader.Id]

        let taken, refused =
            sales |> List.map _.Item |> List.partition (fun item -> shop.Till > 0 && Trade.buys world item)

        let stays =
            function
            | TransferItem(id, _) -> refused |> List.exists (fun item -> item.Id = id)
            | _ -> false

        if taken.IsEmpty then
            let stands op = isWithin world op || not (exchanges op)

            { Ops = ops |> List.filter stands
              Changed = ops |> List.filter (stands >> not)
              Told = $"{trader.Name} does not buy it: nothing is handed over, and no gold is paid."
              ToShop = None }
        else
            let most = Trade.mostInWords world shop won taken

            let left, changed =
                ops
                |> List.filter (function
                    | ChangeGold(who, _) -> who <> trader.Id
                    | op -> not (stays op))
                |> lower most

            let keeps =
                match refused with
                | [] -> ""
                | refused ->
                    $"{trader.Name} does not buy the {refused |> List.map _.Name |> Names.joinAnd}, which the party keeps."

            { Ops = left
              Changed = (ops |> List.filter stays) @ changed
              Told = $"{told changed most} {keeps}".Trim()
              ToShop = Some(trader.Id, taken) }

    match others |> List.traverseOptionM sold with
    | Some(first :: _ as sales) when plain ->
        let toOne = sales |> List.forall (fun sale -> sale.Buyer.Id = first.Buyer.Id)

        if toOne && world.Shops.ContainsKey first.Buyer.Id then
            Some(toShop first.Buyer sales)
        else
            sales
            |> List.traverseOptionM (fun sale ->
                Srd.listed sale.Item.Name |> Option.map (Srd.buyPrice sale.Item.Quantity))
            |> Option.bind (fun prices ->
                let most = List.sum prices

                match lower most ops with
                | _, [] -> None
                | left, changed ->
                    Some
                        { Ops = left
                          Changed = changed
                          Told = told changed most
                          ToShop = None })
    | _ -> None

/// What the shop keeps of a sale in words, once the ops are applied: `events` are theirs, and `after` is the world with
/// them. Nothing if the rules refused the handover.
let shopAfter (won: bool) (after: World) (events: Event list) (sale: Capped) : Event list =
    match sale.ToShop with
    | Some(trader, goods) ->
        let taken =
            goods
            |> List.filter (fun item ->
                after.Items.TryFind item.Id |> Option.exists (fun now -> now.Holder = HeldBy trader))

        let gold =
            events
            |> List.sumBy (function
                | GoldChanged(who, gold) when List.contains who after.Party -> max 0 gold
                | _ -> 0)

        if taken.IsEmpty then
            []
        else
            [ ShopSet(trader, Trade.afterWords after after.Shops[trader] won taken gold) ]
    | None -> []
