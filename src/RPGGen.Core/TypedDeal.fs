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
        /// The answer's name for it says more than the ware's: "Fine Dagger".
        IsLonger: bool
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
        /// A member talked the price down, and it was not agreed before.
        IsBargain: bool
    }

/// The words of a thing's name, without a character's name as its owner: "Mira's New Dagger" is a dagger. A name on the price
/// list is whole ("Healer's Kit"), whoever is here.
let words (world: World) (name: string) =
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
/// when just one thing fits it. A longer name ("Fine Dagger" for "dagger") is that thing where the shop has only one of the kind and the player's
/// words say nothing of what is added, at just the ware's price (`settle`): at another it may be a better one; "the silvered dagger" in the words is another thing, and "Three Daggers" is more than one.
let private pick (world: World) (input: string) (spec: NewItem) (itemOf: 'a -> Item) (things: 'a list) =
    let name = words world spec.Name
    let key = Srd.chosen spec.SrdKey
    let nameOf thing = words world (itemOf thing).Name

    let byShortName () =
        match things |> List.filter (fun thing -> Set.isSubset name (nameOf thing)) with
        | [ one ] when (Srd.listed spec.Name).IsNone && (key.IsNone || keyOf (itemOf one) = key) -> Some one
        | _ -> None

    let byLongName () =
        let added thing = Set.difference name (nameOf thing)
        let said = Text.words input |> Set.ofSeq

        let isCounted word =
            (Text.numberOf word).IsSome
            || List.contains word [ "pair"; "set"; "case"; "crate"; "box"; "bag"; "dozen" ]

        let last (name: string) =
            Regex.Matches(name.ToLowerInvariant(), "[a-z]+")
            |> Seq.map (fun word -> word.Value.TrimEnd 's')
            |> Seq.tryLast

        match things |> List.filter (fun thing -> last (itemOf thing).Name = last spec.Name) with
        | [ one ] when
            (Srd.listed spec.Name).IsNone
            && not (nameOf one).IsEmpty
            && Set.isProperSubset (nameOf one) name
            && (key.IsNone || keyOf (itemOf one) = key)
            && added one |> Set.forall (fun word -> not (isCounted word || said.Contains word))
            ->
            Some one
        | _ -> None

    if name.IsEmpty then
        None
    else
        things
        |> List.tryFind (fun thing -> nameOf thing = name)
        |> Option.orElseWith byShortName
        |> Option.orElseWith byLongName

let private inParty (world: World) who = List.contains who world.Party

let memberAt (world: World) (Destination target) =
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

/// A new thing like this one, so many of it.
let asMade (count: int) (toward: Destination) (item: Item) =
    alike
        item
        { Name = item.Name
          Description = item.Description
          Category = ItemCategory.Gear
          SrdKey = None
          Worth = None
          Destination = toward
          Quantity = count }

/// A made thing as the seller's own, from the stock, or (in a shop) as plain gear with a list price.
let private made (world: World) (input: string) (seller: Character) (taker: CharacterId) (spec: NewItem) =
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
          Stock = stock
          IsLonger =
            stock
            |> Option.orElse (from |> Option.map (fun (item, _) -> item.Name))
            |> Option.exists (fun name -> not (Set.isSubset (words world spec.Name) (words world name))) }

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
        match owned @ stocked |> pick world input spec fst with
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

/// Whether the coin pays for just some of the goods: the others may be a gift, or found.
let private paysForSome (written: int) (bought: Bought list) =
    bought
    |> List.fold (fun sums one -> sums |> Set.map ((+) one.Price) |> Set.union sums) (set [ 0 ])
    |> Set.contains written

/// The heroes' own things that go to somebody who is not in the party.
let handedOut (world: World) (ops: Op list) =
    ops
    |> List.choose (function
        | TransferItem(id, Destination target) ->
            match world.Items.TryFind id, Denials.holderOf world Set.empty target with
            | Some item, Some taker when Rulings.isHeldByParty world item && not (inParty world taker) ->
                Some(id, taker)
            | _ -> None
        | _ -> None)
    |> List.distinct

/// One of them may be part of a price that the answer charges: not what a quest has them bring to the very person who gets it, if that
/// person sells nothing here.
let mayBePrice (world: World) (ops: Op list) =
    let sells who =
        world.Shops.ContainsKey who
        || ops
           |> List.exists (function
               | ChangeGold(payee, gold) -> payee = who && gold > 0
               | TransferItem(id, _) -> world.Items.TryFind id |> Option.exists (fun item -> item.Holder = HeldBy who)
               | _ -> false)

    handedOut world ops
    |> List.exists (fun (id, taker) -> sells taker || not (QuestPaid.isFor world taker world.Items[id]))

/// "For Bram": the words say who gets it. They do not say that he pays.
let isReceiver (world: World) (who: CharacterId) (input: string) =
    let name = Regex.Escape((world.Characters[who].Name.Split ' ')[0])
    Regex.IsMatch(input, $@"\b(?:for|to)\s+{name}\b", RegexOptions.IgnoreCase)

/// Nothing of theirs is sold twice: one thing for two heroes, or a stack in parts that leave none of it.
let private hasEnough (bought: Bought list) =
    bought
    |> List.choose _.From
    |> List.groupBy (fun (item, _) -> item.Id)
    |> List.forall (fun (_, parts) -> parts.Length = 1 || List.sumBy snd parts < (fst parts.Head).Quantity)

/// The sums told on the last pages that may be a price of these goods. Not one in a sentence about somebody else here ("Brother Anselm asks a
/// gold piece for his trouble"), unless it speaks of the seller or the goods too.
let private toldFor (world: World) (seller: Character) (goods: Item list) (told: string list) : Set<int> =
    let others = Asked.company world |> List.filter (fun one -> one.Id <> seller.Id)
    let names (one: Character) = Cues.namesSomeone one.Name (Id.character one.Id)

    told
    |> List.collect (fun text -> Regex.Split(text, @"(?<=[.!?;][”""’']?)\s+") |> Array.toList)
    |> List.filter (fun sentence ->
        not (others |> List.exists (fun one -> names one sentence))
        || names seller sentence
        || goods |> List.exists (Cues.namesThing sentence))
    |> List.map Text.sums
    |> Set.unionMany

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

        /// The whole of it. Of a stack at another sum: how many are bought is in doubt.
        let handed op (item: Item) taker =
            Trade.priceOf item
            |> Option.filter (fun price -> item.Quantity = 1 || price = written)
            |> Option.map (fun price ->
                { Op = op
                  Taker = taker
                  Count = item.Quantity
                  Price = price
                  From = Some(item, item.Quantity)
                  Stock = None
                  IsLonger = false })

        let comes op =
            match op with
            | CreateItem spec ->
                memberAt world spec.Destination |> Option.map (fun taker -> made world input seller taker spec)
            | TransferItem(id, toward) ->
                match memberAt world toward, world.Items.TryFind id with
                | Some taker, Some item when not (Rulings.isHeldByParty world item) ->
                    Some(if isForSale item then handed op item taker else None)
                | _ -> None
            | _ -> None

        (ops |> List.filter _.IsTransferItem |> List.distinct)
        @ (ops |> List.filter (_.IsTransferItem >> not))
        |> List.choose comes
        |> List.sequenceOptionM
        |> Option.filter (List.isEmpty >> not)
        |> Option.map (fun bought ->
            let nameOf one =
                match one.Op, one.From with
                | CreateItem spec, _ -> words world spec.Name
                | _, Some(item, _) -> words world item.Name
                | _ -> Set.empty

            // What is handed over whole cannot be made again.
            let whole, others =
                bought |> List.partition (fun one -> List.contains one.Op ops && one.Op.IsTransferItem)

            let nameIn one = one.Taker, nameOf one

            let whole = whole |> List.distinctBy _.Op

            let bought =
                whole
                @ (others |> List.filter (fun one -> not (List.contains (nameIn one) (List.map nameIn whole))))

            let given =
                ops
                |> List.choose (Sales.handedOver world input)
                |> List.filter (fun sale -> sale.Buyer.Id = seller.Id)
                |> List.distinctBy _.Item.Id

            seller, bought, given)
        |> Option.filter (fun (_, bought, _) -> hasEnough bought)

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

    /// It is this person who sells: they get the coin, the words name them, or the words name nobody here and they keep a shop or
    /// hand over the very things that they hold.
    let isSeller (seller: Character) (bought: Bought list) =
        let named =
            Asked.company world
            |> List.filter (fun one -> Cues.namesSomeone one.Name (Id.character one.Id) input)
            |> List.map _.Id

        if not theirs.IsEmpty then
            theirs |> List.forall (fun (who, _) -> who = seller.Id)
        else
            List.contains seller.Id named
            || (named.IsEmpty
                && (world.Shops.ContainsKey seller.Id || bought |> List.forall (fun one -> List.contains one.Op ops)))

    match deals with
    | [ seller, bought, given ] when
        isSeller seller bought
        && (bought |> List.forall (_.IsLonger >> not)
            || (given.IsEmpty && written = (bought |> List.sumBy _.Price)))
        // Something else of a hero's goes to them too, under a name that the words do not know.
        && (handedOut world ops |> List.filter (fun (_, who) -> who = seller.Id)).Length = given.Length
        && (match given with
            | [] ->
                let cost = bought |> List.sumBy _.Price
                not charges.IsEmpty && gains.IsEmpty && (written = cost || not (paysForSome written bought))
            // Handed over for the goods, not to be mended or as a gift, and it has a price.
            | [ sale ] ->
                // With no coin written the two may be even, by what was said before.
                not gold.IsEmpty
                && traded = Some sale.Item.Id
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

        let toldSums =
            toldFor
                world
                seller
                (bought
                 |> List.choose (fun one ->
                     match one.From, one.Stock with
                     | Some(item, _), _ -> Some item
                     | None, Some name ->
                         shop
                         |> Option.bind (Trade.stock >> List.tryFind (fst >> (=) name))
                         |> Option.map (fun (_, good) -> good.Item)
                     | _ -> None))
                told

        // The last pages told the price of another thing on the shelf, not of these.
        let isOfAnother =
            written > cost
            && not ((Text.sums input).Contains written)
            && shop |> Option.exists (Trade.stock >> List.exists (fun (_, good) -> good.Asked = written))

        // A sum below the price that only the answer names is no price: when the purse is short, the deal is not made and the page says
        // what it costs.
        let isAgreed =
            // The words name a sum: for the goods, or with something else in it. What was traded in may be left out of it.
            (Rulings.namesSum input && (given.IsEmpty || written <> cost))
            || (written <> 0
                && (given.IsEmpty || written <> cost)
                && not isOfAnother
                && Rulings.agreed (Set.union (Text.sums input) toldSums) count written)

        // A bargain won never raises the price.
        let isTalkedDown = won && written < cost - traded && shop |> Option.forall (Trade.mayBargain world)

        /// It is the day's bargain, unless the sum was agreed on an earlier page.
        let isBargain = isTalkedDown && not (Rulings.agreed toldSums count written)

        let due = if isAgreed || isTalkedDown then written else cost - traded
        let funds = shop |> Option.map _.Till |> Option.defaultValue seller.Purse

        let paid =
            if due > 0 then
                match charges with
                | [ payer, _ ] -> Some [ payer, due ]
                | _ when not charges.IsEmpty && charges |> List.sumBy snd = due -> Some charges
                // Nobody can say whose part is wrong, or what else one of them pays for.
                | _ -> None
            elif due = 0 then
                Some []
            // The things traded in are worth more: the rest comes back.
            else
                given |> List.tryHead |> Option.map (fun sale -> [ Sales.payee world sale.Seller, max -funds due ])

        paid
        |> Option.map (pooled world input)
        |> Option.filter (
            List.forall (fun (who, sum) -> sum <= world.Characters[who].Purse || not (isReceiver world who input))
        )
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
            // The deal stands where it began: what is bought can be put on after it, and the seller can leave.
            let before = ops |> List.takeWhile (isOfDeal >> not)
            let later = rest |> List.skip before.Length

            match paid |> List.tryFind (fun (who, sum) -> sum > world.Characters[who].Purse) with
            | Some(who, sum) ->
                { Ops = rest
                  Changed = ops |> List.filter (fun op -> not (List.contains op rest))
                  Told = tooDear world.Characters[who] sum
                  IsRefused = true
                  Seller = seller.Id
                  Left = []
                  Parts = []
                  Sold = []
                  Coin = 0
                  IsBargain = false }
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

                { Ops = before @ now @ later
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
                  Coin = sum
                  IsBargain = isBargain })
    | _ -> None

/// The hero's own thing to ask about: does it go towards the goods, or is it handed over for another reason (to be mended, lent, a gift)?
let tradeToAsk (world: World) (input: string) (ops: Op list) : Sales.Sale option =
    match ops |> List.choose (Sales.handedOver world input) |> List.distinctBy _.Item.Id with
    | [ sale ] when
        not (Sales.awaited world sale)
        && (settle world [] false (Some sale.Item.Id) input ops
            |> Option.exists (fun deal -> List.contains sale.Item.Id deal.Sold || deal.IsRefused))
        ->
        Some sale
    | _ -> None

let tradeAnswers = [ "TRADE"; "OTHER"; "UNCLEAR" ]

/// TRADE in every order.
let isTrade (odds: Map<string, float> option list) = Odds.allAtLeast Sales.threshold tradeAnswers "TRADE" odds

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
            @ [ ShopSet(
                    deal.Seller,
                    Trade.afterDeal world deal.Seller shop deal.Left deal.Sold deal.Coin deal.IsBargain
                ) ]
