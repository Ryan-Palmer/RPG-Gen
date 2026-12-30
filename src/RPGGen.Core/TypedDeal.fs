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

/// The words that tell one thing from another: "Mira's New Daggers" is a dagger.
let private words (name: string) =
    let bare = Regex.Replace(name.ToLowerInvariant().Replace('’', '\''), @"\b[a-z]+'s?\s", " ")

    Regex.Matches(bare, "[a-z]+")
    |> Seq.map _.Value
    |> Seq.except [ "a"; "an"; "the"; "of"; "and"; "new"; "old"; "coil"; "bundle"; "set"; "pair"; "small"; "simple" ]
    |> Seq.map (fun word -> if word.EndsWith "s" && word.Length > 3 then word.TrimEnd 's' else word)
    |> Set.ofSeq

let private isSame (one: string) (other: string) =
    let one, other = words one, words other
    not one.IsEmpty && not other.IsEmpty && (Set.isSubset one other || Set.isSubset other one)

/// Of several that match, the one with the same words, else the only one.
let private pick (name: string) (nameOf: 'a -> string) (things: 'a list) =
    match things |> List.filter (nameOf >> isSame name) with
    | [ one ] -> Some one
    | several -> several |> List.tryFind (fun thing -> words (nameOf thing) = words name)

let private inParty (world: World) who = List.contains who world.Party

let private memberAt (world: World) (Destination target) =
    Denials.holderOf world Set.empty target |> Option.filter (inParty world)

/// What the person has for sale: a shopkeeper's shelf, or whatever somebody else holds.
let private wares (world: World) (seller: Character) =
    match world.Shops.TryFind seller.Id with
    | Some shop -> Trade.shelf world seller.Id shop |> List.map _.Item
    | None -> World.itemsHeldBy seller.Id world |> List.filter Lookup.inSight

/// A made thing as the seller's own, from the stock, or (in a shop) as plain gear with a list price.
let private made (world: World) (seller: Character) (taker: CharacterId) (spec: NewItem) =
    let count = max 1 spec.Quantity
    let shop = world.Shops.TryFind seller.Id
    let key = Srd.chosen spec.SrdKey
    // "10 Torches", one of it: how many there are is in doubt (#360).
    let isUncounted = count = 1 && spec.Name.Trim() <> "" && System.Char.IsDigit(spec.Name.Trim()[0])

    let bought op price from stock =
        { Op = op
          Taker = taker
          Count = count
          Price = price
          From = from
          Stock = stock }

    if isUncounted then
        None
    else
        match wares world seller |> pick spec.Name _.Name with
        | Some item when item.Quantity >= count ->
            Trade.priceOf { item with Quantity = count }
            |> Option.map (fun price ->
                if item.Quantity = count then
                    bought (TransferItem(item.Id, spec.Destination)) price (Some(item, count)) None
                else
                    bought (CreateItem { spec with Name = item.Name }) price (Some(item, count)) None)
        | _ ->
            shop
            |> Option.bind (fun shop ->
                match Trade.stock shop |> pick spec.Name fst with
                | Some(name, good) ->
                    let plain =
                        match good.Item.Kind with
                        | Weapon key ->
                            { spec with
                                Category = ItemCategory.Weapon
                                SrdKey = Some key }
                        | Armor key ->
                            { spec with
                                Category = ItemCategory.Armor
                                SrdKey = Some key }
                        | Gear
                        | Treasure _ ->
                            { spec with
                                Name = good.Item.Name
                                Category = ItemCategory.Gear
                                Worth = None }

                    Trade.priceOf { good.Item with Quantity = count }
                    |> Option.map (fun price -> bought (CreateItem plain) price None (Some name))
                | None ->
                    key
                    |> Option.bind Srd.listedKey
                    |> Option.orElse (Srd.listed spec.Name)
                    |> Option.map (fun price -> bought (CreateItem spec) (Srd.buyPrice count price) None None))

/// The payers' shares of the price. One pays it all. Of several, who pays a sum that the words name pays that, and the
/// first of the others the rest.
let private shares (input: string) (price: int) (charges: (CharacterId * int) list) =
    let total = charges |> List.sumBy snd

    match charges with
    | [ payer, _ ] -> Some [ payer, price ]
    | _ when total = price -> Some charges
    | _ ->
        let named = Text.sums input

        charges
        |> List.tryPick (fun (payer, _) ->
            let others = charges |> List.filter (fun (other, _) -> other <> payer)
            let rest = price - List.sumBy snd others

            if rest > 0 && others |> List.forall (fun (_, gold) -> named.Contains gold) then
                Some(charges |> List.map (fun (who, gold) -> who, (if who = payer then rest else gold)))
            else
                None)

/// `told`: the words of the last pages, where a price may have been agreed. `won`: a bargaining roll was won on this page.
let settle (world: World) (told: string list) (won: bool) (input: string) (ops: Op list) : Settled option =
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

    /// The deal as one with this seller: what comes, what goes, and the ops that are neither.
    let dealWith (seller: Character) =
        let own (id: ItemId) = world.Items.TryFind id |> Option.filter (fun item -> item.Holder = HeldBy seller.Id)

        let comes op =
            match op with
            | CreateItem spec ->
                memberAt world spec.Destination |> Option.map (fun taker -> made world seller taker spec)
            | TransferItem(id, toward) ->
                match memberAt world toward, world.Items.TryFind id with
                | Some taker, Some item when not (item.Holder = HeldBy taker) && not (Rulings.isHeldByParty world item) ->
                    own id
                    |> Option.bind (fun item ->
                        Trade.priceOf item
                        |> Option.map (fun price ->
                            { Op = op
                              Taker = taker
                              Count = item.Quantity
                              Price = price
                              From = Some(item, item.Quantity)
                              Stock = None }))
                    |> Some
                | _ -> None
            | _ -> None

        ops
        |> List.distinct
        |> List.choose comes
        |> List.sequenceOptionM
        |> Option.filter (List.isEmpty >> not)
        |> Option.map (fun bought ->
            // Handed over and made as well: one thing.
            let handed =
                bought
                |> List.choose (fun one ->
                    if one.Op.IsTransferItem then one.From |> Option.map (fst >> _.Id) else None)

            let bought =
                bought
                |> List.filter (fun one ->
                    one.Op.IsTransferItem
                    || not (one.From |> Option.exists (fun (item, _) -> List.contains item.Id handed)))
                |> List.distinctBy (fun one ->
                    match one.Op with
                    | TransferItem(id, _) -> Choice1Of2 id
                    | op -> Choice2Of2 op)

            let given =
                ops
                |> List.choose (Sales.handedOver world input)
                |> List.filter (fun sale -> sale.Buyer.Id = seller.Id)
                |> List.distinctBy _.Item.Id

            seller, bought, given)

    let isPlain =
        not isDone
        && world.Combat.IsNone
        && not charges.IsEmpty
        && (List.distinct payers).Length = payers.Length

    let deals = if isPlain then Asked.company world |> List.choose dealWith else []

    let deals =
        match deals with
        | []
        | [ _ ] -> deals
        // The one whose own things or stock they are, not every shop that could have such a thing.
        | several ->
            several
            |> List.filter (fun (_, bought, _) ->
                bought |> List.forall (fun one -> one.From.IsSome || one.Stock.IsSome))

    match deals with
    | [ seller, bought, given ] when
        theirs |> List.forall (fun (who, _) -> who = seller.Id)
        && (gains.IsEmpty || not given.IsEmpty)
        && given |> List.forall (fun sale -> Trade.buys world sale.Item)
        ->
        let shop = world.Shops.TryFind seller.Id
        let cost = bought |> List.sumBy _.Price
        let count = bought |> List.sumBy _.Count
        let written = (charges |> List.sumBy snd) - (gains |> List.sumBy snd)

        let traded = given |> List.sumBy (fun sale -> Trade.givenFor sale.Item |> Option.defaultValue 0)

        // What was traded in is left out of a sum that is the whole price of the goods.
        let stands =
            won
            || (not (not given.IsEmpty && written = cost)
                && Rulings.agreed (input :: told |> List.map Text.sums |> Set.unionMany) count written)

        let due = if stands then written else cost - traded
        let funds = shop |> Option.map _.Till |> Option.defaultValue seller.Purse

        let paid =
            if due > 0 then
                shares input due charges
            elif due = 0 then
                Some []
            // The things traded in are worth more: the rest comes back.
            else
                Some [ given.Head.Seller.Id, max -funds due ]

        paid
        |> Option.map (fun paid ->
            let short = paid |> List.tryFind (fun (who, sum) -> sum > world.Characters[who].Purse)

            /// An op of the deal: the goods on both sides, and the coin.
            let isOfDeal op =
                match op with
                | ChangeGold _ -> true
                | CreateItem spec -> (memberAt world spec.Destination).IsSome
                | TransferItem(id, toward) ->
                    given |> List.exists (fun sale -> sale.Item.Id = id)
                    || bought |> List.exists (fun one -> one.From |> Option.exists (fun (item, _) -> item.Id = id))
                | _ -> false

            let rest = ops |> List.filter (isOfDeal >> not)
            let was = ops |> List.filter isOfDeal

            match short with
            | Some(who, sum) ->
                let payer = world.Characters[who]

                { Ops = rest
                  Changed = was
                  Told =
                    $"{seller.Name} asks {Gold.words sum} of {payer.Name}, who has only {payer.Purse}. No deal is made: no thing and no gold changes hands."
                  IsRefused = true
                  Seller = seller.Id
                  Left = []
                  Parts = []
                  Sold = []
                  Coin = 0 }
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

                let isSumChanged = Set.ofList (coin) <> Set.ofList (ours |> List.map ChangeGold)

                let pays =
                    paid
                    |> List.filter (fun (_, sum) -> sum <> 0)
                    |> List.map (fun (who, sum) ->
                        let name = world.Characters[who].Name
                        if sum > 0 then $"{name} pays {Gold.words sum}" else $"{name} gets {Gold.words -sum}")

                { Ops = rest @ now
                  Changed = was |> List.filter (fun op -> not (List.contains op now))
                  Told =
                    if not isSumChanged then ""
                    elif pays.IsEmpty then "It is an even trade: no gold changes hands."
                    else $"In all, {Names.joinAnd pays}, and no other sum."
                  IsRefused = false
                  Seller = seller.Id
                  Left = bought |> List.choose (fun one -> one.Stock |> Option.map (fun name -> name, one.Count))
                  Parts =
                    bought
                    |> List.choose (fun one ->
                        match one.From with
                        | Some(item, count) when count < item.Quantity -> Some(item.Id, item.Quantity - count)
                        | _ -> None)
                  Sold = given |> List.map _.Item.Id
                  Coin = sum })
    | _ -> None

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
