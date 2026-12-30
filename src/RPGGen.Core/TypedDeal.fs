/// A purchase in the player's words (#586, docs/design/typed-deal.md): the Resolver writes the goods and the coin as orders that
/// nothing ties together, so goods come below their price, for coin nobody has, or a thing traded in counts for nothing. Code
/// reads from the orders who sells, what goes each way and who pays, and settles the whole as the counter does (`Trade`): all of
/// it moves, or none. An answer that it cannot read whole stays as written.
module RPGGen.Core.TypedDeal

open System.Text.RegularExpressions
open FsToolkit.ErrorHandling

/// A thing that comes to a member, the price of it, and what the seller has less.
type private Bought =
    {
        Op: Op
        Taker: CharacterId
        Count: int
        Price: int
        /// The seller's own thing, and how many of it.
        From: (Item * int) option
        /// The name in the shop's stock.
        Stock: string option
    }

/// The answer with its deal settled.
type Settled =
    {
        Ops: Op list
        /// The ops that are not as the Resolver wrote them.
        Changed: Op list
        /// What to tell of it; "" when the sum stands.
        Told: string
        IsRefused: bool
        Seller: CharacterId
        /// What the seller has less that no op says: stock by its name, and part of a stack.
        Left: (string * int) list
        Parts: (ItemId * int) list
        /// What the seller got.
        Sold: ItemId list
        Coin: int
    }

/// The words of a thing's name, without a character's name as its owner: "Mira's New Dagger" is a dagger. A name on the price
/// list is whole ("Healer's Kit"), whoever is here.
let private words (world: World) (name: string) =
    let name = Text.straighten name

    let owners =
        world.Characters.Values
        |> Seq.collect (fun one -> one.Name :: (one.Name.Split ' ' |> Array.toList))
        |> Seq.collect (fun owner -> [ $"{owner}'s "; $"{owner}' " ])

    let bare =
        if (Srd.listed name).IsSome then
            name
        else
            owners
            |> Seq.tryFind (fun owner -> name.StartsWith(owner, System.StringComparison.OrdinalIgnoreCase))
            |> Option.map (fun owner -> name[owner.Length ..])
            |> Option.defaultValue name

    Regex.Matches(bare.ToLowerInvariant(), "[a-z]+")
    |> Seq.map _.Value
    |> Seq.except [ "a"; "an"; "the"; "of"; "and"; "new"; "coil"; "bundle" ]
    |> Seq.map (fun word -> if word.EndsWith "s" && word.Length > 3 then word.TrimEnd 's' else word)
    |> Set.ofSeq

let private keyOf (item: Item) =
    match item.Kind with
    | Weapon key
    | Armor key -> Some key
    | _ -> None

/// Of the things on offer, the one that a made thing is: by its name, or by a shorter one ("potion") that no price list knows,
/// when just one thing fits it. A longer name ("Silvered Dagger") is another thing.
let private pick (world: World) (spec: NewItem) (itemOf: 'a -> Item) (things: 'a list) =
    let name = words world spec.Name
    let key = Srd.chosen spec.SrdKey
    let nameOf thing = words world (itemOf thing).Name

    let byShortName () =
        match things |> List.filter (fun thing -> Set.isSubset name (nameOf thing)) with
        | [ one ] when (Srd.listed spec.Name).IsNone && (key.IsNone || keyOf (itemOf one) = key) -> Some one
        | _ -> None

    if name.IsEmpty then
        None
    else
        things |> List.tryFind (fun thing -> nameOf thing = name) |> Option.orElseWith byShortName

let private inParty (world: World) who = List.contains who world.Party

let private memberAt (world: World) (Destination target) =
    Denials.holderOf world Set.empty target |> Option.filter (inParty world)

/// What the person has for sale: a shopkeeper's shelf, or whatever somebody else holds.
let private wares (world: World) (seller: Character) =
    match world.Shops.TryFind seller.Id with
    | Some shop -> Trade.shelf world seller.Id shop |> List.map _.Item
    | None -> World.itemsHeldBy seller.Id world |> List.filter Lookup.inSight

/// The made thing with the name and the kind of the one it comes from.
let private alike (item: Item) (spec: NewItem) =
    let category, key, worth =
        match item.Kind with
        | Weapon key -> ItemCategory.Weapon, Some key, None
        | Armor key -> ItemCategory.Armor, Some key, None
        | Treasure worth -> ItemCategory.Treasure, None, Some worth
        | Gear -> ItemCategory.Gear, None, None

    { spec with
        Name = item.Name
        Category = category
        SrdKey = key
        Worth = worth }

/// A made thing as the seller's own, from the stock, or (in a shop) as plain gear with a list price.
let private made (world: World) (seller: Character) (taker: CharacterId) (spec: NewItem) =
    let count = max 1 spec.Quantity
    let shop = world.Shops.TryFind seller.Id
    // "10 Torches", one of it: how many there are is in doubt (#360).
    let isUncounted = count = 1 && spec.Name.Trim() <> "" && System.Char.IsDigit(spec.Name.Trim()[0])

    let bought op price from stock =
        { Op = op
          Taker = taker
          Count = count
          Price = price
          From = from
          Stock = stock }

    let owned =
        wares world seller
        |> List.filter (fun item -> item.Quantity >= count)
        |> List.map (fun item -> item, None)

    let stocked =
        shop
        |> Option.map (Trade.stock >> List.map (fun (name, good) -> good.Item, Some name))
        |> Option.defaultValue []

    if isUncounted then
        None
    else
        match owned @ stocked |> pick world spec fst with
        | Some(item, stock) ->
            Trade.priceOf { item with Quantity = count }
            |> Option.map (fun price ->
                match stock with
                | None when item.Quantity = count ->
                    bought (TransferItem(item.Id, spec.Destination)) price (Some(item, count)) None
                | None -> bought (CreateItem(alike item spec)) price (Some(item, count)) None
                | name -> bought (CreateItem(alike item spec)) price None name)
        | None when shop.IsSome ->
            Srd.listed spec.Name
            |> Option.map (fun price -> bought (CreateItem spec) (Srd.buyPrice count price) None None)
        | None -> None

/// The payers' shares of the price. One pays it all. Several pay what is written when it comes to the price; when each was
/// charged the whole price they pay it once, in like parts, and who has less pays what they have. Else None: nobody can say
/// whose part is wrong, or what else one of them pays for.
let private shares (world: World) (price: int) (charges: (CharacterId * int) list) =
    match charges with
    | [ payer, _ ] -> Some [ payer, price ]
    | _ when charges |> List.sumBy snd = price -> Some charges
    | _ when charges |> List.forall (fun (_, gold) -> gold = price) ->
        charges
        |> List.sortBy (fun (who, _) -> world.Characters[who].Purse)
        |> List.mapFold
            (fun (left, payers) (who, _) ->
                let part = min (left / payers) world.Characters[who].Purse
                (who, part), (left - part, payers - 1))
            (price, charges.Length)
        |> fst
        |> Some
    | _ -> None

let private tooDear (payer: Character) (sum: int) =
    $"{payer.Name} has only {payer.Purse} gold, too little to pay {Gold.words sum}. No deal is made: no thing and no gold changes hands."

/// Nobody is named as the one who pays, and their purse is short: the party pays together, as at the counter, that one first.
let private pooled (world: World) (input: string) (paid: (CharacterId * int) list) =
    match paid with
    | [ payer, sum ] when
        sum > world.Characters[payer].Purse
        && not (Cues.namesSomeone world.Characters[payer].Name (Id.character payer) input)
        && sum <= (Trade.party world |> List.sumBy _.Purse)
        ->
        Trade.party world
        |> List.sortBy (fun member' -> member'.Id <> payer)
        |> List.mapFold
            (fun due member' ->
                let part = min due member'.Purse
                (member'.Id, part), due - part)
            sum
        |> fst
        |> List.filter (fun (_, part) -> part > 0)
    | _ -> paid

/// No deal: the coin is more than the payer has.
let private refused (world: World) (ops: Op list) (rest: Op list) (seller: Character) who sum =
    { Ops = rest
      Changed = ops |> List.filter (fun op -> not (List.contains op rest))
      Told = tooDear world.Characters[who] sum
      IsRefused = true
      Seller = seller.Id
      Left = []
      Parts = []
      Sold = []
      Coin = 0 }

/// Some of a stack.
let private someOf (item: Item) count toward =
    alike
        item
        { Name = item.Name
          Description = item.Description
          Category = ItemCategory.Gear
          SrdKey = None
          Worth = None
          Destination = toward
          Quantity = count }

/// A thing sold and also made for the buyer is one thing.
let once (world: World) (input: string) (ops: Op list) =
    let sold = ops |> List.choose (Sales.handedOver world input)

    ops
    |> List.filter (function
        | CreateItem spec ->
            sold
            |> List.exists (fun sale ->
                Denials.holderOf world Set.empty (let (Destination target) = spec.Destination in target) =
                    Some sale.Buyer.Id
                && words world spec.Name = words world sale.Item.Name)
            |> not
        | _ -> true)

/// Whether the coin pays for just some of the goods: the others may be a gift, or found.
let private paysForSome (written: int) (bought: Bought list) =
    bought
    |> List.fold (fun sums one -> sums |> Set.map ((+) one.Price) |> Set.union sums) (set [ 0 ])
    |> Set.contains written

/// `told`: the words of the last pages, where a price may have been agreed. `won`: a bargaining roll was won on this page.
/// `traded`: the hero's thing that goes towards the goods, when the sale question said so. When code is not sure, None: the
/// Resolver's answer stands.
let settle
    (world: World)
    (told: string list)
    (won: bool)
    (traded: ItemId option)
    (input: string)
    (ops: Op list)
    : Settled option =
    let isDone =
        ops
        |> List.exists (fun op ->
            op.IsKeepPromise || op.IsPayPromise || op.IsPromiseReward || op.IsCompleteQuest || op.IsTendWound)

    let gold =
        ops
        |> List.choose (function
            | ChangeGold(who, gold) -> Some(who, gold)
            | _ -> None)

    let ours, theirs = gold |> List.partition (fst >> inParty world)
    let charges, gains = ours |> List.partition (fun (_, gold) -> gold < 0)
    let charges = charges |> List.map (fun (who, gold) -> who, -gold)
    let payers = charges |> List.map fst
    let written = (charges |> List.sumBy snd) - (gains |> List.sumBy snd)

    /// The deal as one with this seller: what comes and what goes.
    let dealWith (seller: Character) =
        /// Treasure is for sale in a shop only: anybody else hands over a reward.
        let isForSale (item: Item) =
            item.Holder = HeldBy seller.Id && (world.Shops.ContainsKey seller.Id || not item.Kind.IsTreasure)

        /// The whole of it when the coin pays for that, else of a stack as many as it pays for.
        let handed op (item: Item) taker toward =
            let price count = Trade.priceOf { item with Quantity = count }

            let some =
                [ item.Quantity - 1 .. -1 .. 1 ]
                |> List.tryFind (fun count -> written > 0 && price count = Some written)

            match price item.Quantity, some with
            | Some whole, _ when item.Quantity = 1 || whole = written ->
                Some
                    { Op = op
                      Taker = taker
                      Count = item.Quantity
                      Price = whole
                      From = Some(item, item.Quantity)
                      Stock = None }
            // "Both his potions for fifty gold": a sum that the words name may be for all of it.
            | Some _, Some count when not (Rulings.namesSum input) ->
                Some
                    { Op = CreateItem(someOf item count toward)
                      Taker = taker
                      Count = count
                      Price = written
                      From = Some(item, count)
                      Stock = None }
            | _ -> None

        let comes op =
            match op with
            | CreateItem spec ->
                memberAt world spec.Destination |> Option.map (fun taker -> made world seller taker spec)
            | TransferItem(id, toward) ->
                match memberAt world toward, world.Items.TryFind id with
                | Some taker, Some item when not (Rulings.isHeldByParty world item) ->
                    Some(if isForSale item then handed op item taker toward else None)
                | _ -> None
            | _ -> None

        // One thing by its id is handed over once.
        (ops
         |> List.filter _.IsTransferItem
         |> List.distinctBy (function
             | TransferItem(id, _) -> Some id
             | _ -> None))
        @ (ops |> List.filter (_.IsTransferItem >> not))
        |> List.choose comes
        |> List.sequenceOptionM
        |> Option.filter (List.isEmpty >> not)
        // One thing of theirs for two heroes: whose it is, is in doubt.
        |> Option.filter (fun bought ->
            bought
            |> List.choose (fun one ->
                match one.Op with
                | TransferItem(id, _) -> Some(id, one.Taker)
                | _ -> None)
            |> List.distinct
            |> List.countBy fst
            |> List.forall (snd >> (=) 1))
        |> Option.map (fun bought ->
            let nameOf one =
                match one.Op, one.From with
                | CreateItem spec, _ -> words world spec.Name
                | _, Some(item, _) -> words world item.Name
                | _ -> Set.empty

            // Handed over and made as well.
            let once = bought |> List.sortBy _.Op.IsCreateItem |> List.distinctBy (fun one -> one.Taker, nameOf one)

            let isHandedAndMade =
                bought
                |> List.exists (fun one ->
                    one.Op.IsTransferItem
                    && (bought |> List.filter (fun other -> other.Taker = one.Taker && nameOf other = nameOf one))
                        .Length
                        >
                        1)

            // What is handed over whole cannot be made again.
            let bought = if isHandedAndMade then once else bought

            let given =
                ops
                |> List.choose (Sales.handedOver world input)
                |> List.filter (fun sale -> sale.Buyer.Id = seller.Id)
                |> List.distinctBy _.Item.Id

            seller, bought, given)

    let isPlain = not isDone && world.Combat.IsNone && (List.distinct payers).Length = payers.Length

    let deals = if isPlain then Asked.company world |> List.choose dealWith else []

    let deals =
        match deals with
        | []
        | [ _ ] -> deals
        // The one whose own things or stock they are, not every shop that could have such a thing.
        | several ->
            let own =
                several
                |> List.filter (fun (_, bought, _) ->
                    bought |> List.forall (fun one -> one.From.IsSome || one.Stock.IsSome))

            // Two have it: the one who gets the coin, or whom the words name.
            own
            |> List.filter (fun (seller, _, _) ->
                own.Length = 1
                || (if theirs.IsEmpty then
                        Cues.namesSomeone seller.Name (Id.character seller.Id) input
                    else
                        List.contains seller.Id (theirs |> List.map fst)))

    /// It is this person who sells: they get the coin, the words name them, or they keep a shop and the words name nobody else here.
    let isSeller (seller: Character) =
        let named =
            Asked.company world
            |> List.filter (fun one -> Cues.namesSomeone one.Name (Id.character one.Id) input)
            |> List.map _.Id

        if not theirs.IsEmpty then
            theirs |> List.forall (fun (who, _) -> who = seller.Id)
        else
            List.contains seller.Id named || (named.IsEmpty && world.Shops.ContainsKey seller.Id)

    match deals with
    | [ seller, bought, given ] when
        isSeller seller
        && (match given with
            | [] ->
                let cost = bought |> List.sumBy _.Price
                not charges.IsEmpty && gains.IsEmpty && (written = cost || not (paysForSome written bought))
            // Handed over for the goods, not to be mended or as a gift, and it has a price.
            | [ sale ] ->
                traded = Some sale.Item.Id
                && world.Shops.ContainsKey seller.Id
                && Trade.buys world sale.Item
                && (Trade.givenFor sale.Item).IsSome
            | _ -> false)
        ->
        let shop = world.Shops.TryFind seller.Id
        let cost = bought |> List.sumBy _.Price

        // "A gold each" is a price only for things that cost the same.
        let count =
            match
                bought |> List.distinctBy (fun one -> one.Price * bought.Head.Count = bought.Head.Price * one.Count)
            with
            | [ _ ] -> bought |> List.sumBy _.Count
            | _ -> 1

        let traded = given |> List.sumBy (fun sale -> Trade.givenFor sale.Item |> Option.defaultValue 0)

        let stands =
            // A bargain won never raises the price.
            (won && written <= cost - traded)
            // The words name a sum: for the goods, or with something else in it. What was traded in may be left out of it.
            || (Rulings.namesSum input && (given.IsEmpty || written <> cost))
            || (written <> 0
                && (given.IsEmpty || written <> cost)
                && Rulings.agreed (told |> List.map Text.sums |> Set.unionMany) count written)

        let due = if stands then written else cost - traded
        let funds = shop |> Option.map _.Till |> Option.defaultValue seller.Purse

        let paid =
            if due > 0 then
                match charges, given |> List.map _.Seller.Id |> List.distinct with
                | [], [ trader ] -> Some [ trader, due ]
                | [], _ -> None
                | _ -> shares world due charges
            elif due = 0 then
                Some []
            // The things traded in are worth more: the rest comes back.
            else
                given |> List.tryHead |> Option.map (fun sale -> [ sale.Seller.Id, max -funds due ])

        paid
        |> Option.map (pooled world input)
        |> Option.map (fun paid ->
            /// An op of the deal: the goods on both sides, and the coin.
            let isOfDeal op =
                match op with
                | ChangeGold _ -> true
                | CreateItem spec -> (memberAt world spec.Destination).IsSome
                | TransferItem(id, _) ->
                    given |> List.exists (fun sale -> sale.Item.Id = id)
                    || bought |> List.exists (fun one -> one.From |> Option.exists (fun (item, _) -> item.Id = id))
                | _ -> false

            let rest = ops |> List.filter (isOfDeal >> not)

            match paid |> List.tryFind (fun (who, sum) -> sum > world.Characters[who].Purse) with
            | Some(who, sum) -> refused world ops rest seller who sum
            | None ->
                let coin =
                    paid
                    |> List.filter (fun (_, sum) -> sum <> 0)
                    |> List.map (fun (who, sum) -> ChangeGold(who, -sum))

                let sum = paid |> List.sumBy snd

                // A shop's gold is its till (`after`); anybody else's is their purse.
                let toSeller = if shop.IsNone && sum <> 0 then [ ChangeGold(seller.Id, sum) ] else []

                let now =
                    (given |> List.map (fun sale -> TransferItem(sale.Item.Id, Destination(Id.character seller.Id))))
                    @ (bought |> List.map _.Op)
                    @ coin
                    @ toSeller

                let pays =
                    paid
                    |> List.filter (fun (_, sum) -> sum <> 0)
                    |> List.map (fun (who, sum) ->
                        let name = world.Characters[who].Name
                        if sum > 0 then $"{name} pays {Gold.words sum}" else $"{name} gets {Gold.words -sum}")

                { Ops = rest @ now
                  Changed = ops |> List.filter (fun op -> not (List.contains op (rest @ now)))
                  Told =
                    if Set.ofList coin = Set.ofList (ours |> List.map ChangeGold) then ""
                    elif pays.IsEmpty then "It is an even trade: no gold changes hands."
                    else $"In all, {Names.joinAnd pays}, and no other sum."
                  IsRefused = false
                  Seller = seller.Id
                  Left = bought |> List.choose (fun one -> one.Stock |> Option.map (fun name -> name, one.Count))
                  Parts =
                    bought
                    |> List.choose (fun one ->
                        match one.From with
                        | Some(item, count) when count < item.Quantity -> Some(item.Id, count)
                        | _ -> None)
                    |> List.groupBy fst
                    |> List.map (fun (id, parts) -> id, world.Items[id].Quantity - List.sumBy snd parts)
                  Sold = given |> List.map _.Item.Id
                  Coin = sum })
    | _ ->
        // Not read whole, yet the coin for it is more than the payer has: the goods stay where they are, as the coin does.
        let isGoods op =
            match op with
            | CreateItem spec -> spec.Category <> ItemCategory.Treasure && (memberAt world spec.Destination).IsSome
            | TransferItem(id, toward) ->
                (memberAt world toward).IsSome
                && world.Items.TryFind id
                   |> Option.exists (fun item -> not item.Kind.IsTreasure && not (Rulings.isHeldByParty world item))
            | _ -> false

        let isOurCoin op =
            match op with
            | ChangeGold(who, gold) -> gold > 0 || inParty world who
            | _ -> false

        match charges |> List.tryFind (fun (who, sum) -> sum > world.Characters[who].Purse), Asked.company world with
        // Coin that comes to a hero on the same page may be what they pay with.
        | Some(who, sum), seller :: _ when isPlain && gains.IsEmpty && ops |> List.exists isGoods ->
            Some(refused world ops (ops |> List.filter (fun op -> not (isGoods op || isOurCoin op))) seller who sum)
        | _ -> None

/// The hero's own thing to ask about: does it go towards the goods, or is it handed over for another reason (to be mended, lent, a gift)?
let tradeToAsk (world: World) (input: string) (ops: Op list) : Sales.Sale option =
    match ops |> List.choose (Sales.handedOver world input) |> List.distinctBy _.Item.Id with
    | [ sale ] when
        (settle world [] false (Some sale.Item.Id) input ops
         |> Option.exists (fun deal -> List.contains sale.Item.Id deal.Sold || deal.IsRefused))
        ->
        Some sale
    | _ -> None

/// TRADE in every order.
let isTrade (odds: Map<string, float> option list) = Odds.allAtLeast Sales.threshold Sales.answers "TRADE" odds

/// What the seller has less once the ops are applied, and the shop's till: nothing when the rules refused the coin.
let after (world: World) (events: Event list) (deal: Settled) : Event list =
    let ours =
        events
        |> List.sumBy (function
            | GoldChanged(who, gold) when inParty world who -> gold
            | _ -> 0)

    if deal.IsRefused || ours <> -deal.Coin then
        []
    else
        let parts = deal.Parts |> List.map QuantitySet

        match world.Shops.TryFind deal.Seller with
        | None -> parts
        | Some shop ->
            parts
            @ [ ShopSet(deal.Seller, Trade.afterDeal world deal.Seller shop deal.Left deal.Sold deal.Coin) ]
