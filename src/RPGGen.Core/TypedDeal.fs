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
                    bought (CreateItem(alike item spec)) price (Some(item, count)) None)
        | _ ->
            shop
            |> Option.bind (fun shop ->
                match Trade.stock shop |> pick spec.Name fst with
                | Some(name, good) ->
                    Trade.priceOf { good.Item with Quantity = count }
                    |> Option.map (fun price -> bought (CreateItem(alike good.Item spec)) price None (Some name))
                | None ->
                    key
                    |> Option.bind Srd.listedKey
                    |> Option.orElse (Srd.listed spec.Name)
                    |> Option.map (fun price -> bought (CreateItem spec) (Srd.buyPrice count price) None None))

let private numbers = Regex(@"\b" + Text.number + @"\b", RegexOptions.IgnoreCase)

/// The split that the words name: as many numbers as payers, in the order they are named, and the price in all ("three from
/// Ysolde and two from Fenn").
let private named (world: World) (input: string) (price: int) (payers: CharacterId list) =
    let places =
        payers
        |> List.map (fun who ->
            who, input.IndexOf((world.Characters[who].Name.Split ' ')[0], System.StringComparison.OrdinalIgnoreCase))

    let sums = numbers.Matches input |> Seq.choose (_.Value >> Text.numberOf) |> Seq.toList

    if
        sums.Length = payers.Length
        && List.sum sums = price
        && places |> List.forall (fun (_, at) -> at >= 0)
    then
        Some(List.zip (places |> List.sortBy snd |> List.map fst) sums)
    else
        None

/// The payers' shares of the price. One pays it all. Of several, each pays what the words say; or the others pay what is written
/// and one pays the rest, the only one who can; or, when each was charged the whole price, all pay alike. None when nobody
/// can say whose part is wrong.
let private shares (world: World) (input: string) (price: int) (charges: (CharacterId * int) list) =
    let total = charges |> List.sumBy snd

    match charges with
    | [ payer, _ ] -> Some [ payer, price ]
    | _ when total = price -> Some charges
    | _ ->
        named world input price (charges |> List.map fst)
        |> Option.orElseWith (fun () ->
            match charges |> List.filter (fun (_, gold) -> price - (total - gold) > 0) with
            | [ payer, gold ] ->
                charges
                |> List.map (fun (who, sum) -> who, (if who = payer then price - (total - gold) else sum))
                |> Some
            | _ when charges |> List.forall (fun (_, gold) -> gold = price) ->
                let each, over = price / charges.Length, price % charges.Length

                charges
                |> List.mapi (fun index (who, _) -> who, (if index < over then each + 1 else each))
                |> List.filter (fun (_, sum) -> sum > 0)
                |> Some
            | _ -> None)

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

let private buys =
    Regex(@"\b(?:buy|buys|buying|bought|purchas(?:e|es|ing)|pays? for)\b", RegexOptions.IgnoreCase)

/// The coin of a purchase as it must go, when the answer charges nobody: the buyer gets it ("Ysolde buys the rope", 2 gold to
/// her), or only the seller's side is written. The one who pays is the first hero whom the words name, else who gets the goods.
let private righted (world: World) (input: string) (ops: Op list) =
    let takers =
        ops
        |> List.choose (function
            | CreateItem spec -> memberAt world spec.Destination
            | TransferItem(id, toward) when world.Items.TryFind id |> Option.exists (Rulings.isHeldByParty world >> not) ->
                memberAt world toward
            | _ -> None)

    let handsOver = ops |> List.exists (Sales.handedOver world input >> Option.isSome)

    match takers, ops |> List.filter _.IsChangeGold with
    | taker :: _, [ ChangeGold(who, gold) as coin ] when gold > 0 && not handsOver ->
        if not (inParty world who) then
            let payer =
                Trade.party world
                |> List.choose (fun member' ->
                    match input.IndexOf((member'.Name.Split ' ')[0], System.StringComparison.OrdinalIgnoreCase) with
                    | -1 -> None
                    | at -> Some(at, member'.Id))
                |> List.sort
                |> List.tryHead
                |> Option.map snd
                |> Option.defaultValue taker

            ops @ [ ChangeGold(payer, -gold) ]
        elif buys.IsMatch input then
            ops |> List.map (fun op -> if op = coin then ChangeGold(who, -gold) else op)
        else
            ops
    | _ -> ops

let private stockOf (world: World) (seller: Character) =
    world.Shops.TryFind seller.Id
    |> Option.map (Trade.stock >> List.map (fun (_, good) -> good.Item))
    |> Option.defaultValue []

let private priceOfOne (item: Item) = Trade.priceOf { item with Quantity = 1 }

/// Coin alone, for a thing in a shop here that the words name and that costs more than the payer has: nothing was bought with it.
let private forNothing (world: World) (input: string) (ops: Op list) =
    let costs (seller: Character) =
        wares world seller @ stockOf world seller
        |> List.filter (Cues.namesThing input)
        |> List.choose (priceOfOne >> Option.map (fun price -> seller, price))

    match ops |> List.filter (fun op -> op.IsChangeGold || op.IsCreateItem || op.IsTransferItem) with
    | [ ChangeGold(who, gold) as coin ] when gold < 0 && inParty world who && (Text.sums input).IsEmpty ->
        let payer = world.Characters[who]

        Asked.company world
        |> List.filter (fun seller -> world.Shops.ContainsKey seller.Id)
        |> List.collect costs
        |> List.tryFind (fun (_, price) -> price > -gold && price > payer.Purse)
        |> Option.map (fun (seller, price) ->
            { Ops = ops |> List.filter ((<>) coin)
              Changed = [ coin ]
              Told = tooDear payer price
              IsRefused = true
              Seller = seller.Id
              Left = []
              Parts = []
              Sold = []
              Coin = 0 })
    | _ -> None

/// The words sell a thing that is the buyer's already ("sells Osric the longsword off his own wall"), and the answer hands over
/// a thing of the hero's that they do not name (#586, fault 40): no sale.
let private notTheirs (world: World) (input: string) (ops: Op list) =
    let coin =
        ops
        |> List.choose (function
            | ChangeGold(who, gold) when gold > 0 && inParty world who -> Some who
            | _ -> None)

    let toBuyer op =
        match op with
        | TransferItem(id, Destination target) ->
            match
                world.Items.TryFind id, Denials.holderOf world Set.empty target |> Option.bind world.Characters.TryFind
            with
            | Some item, Some buyer when
                Rulings.isHeldByParty world item && not (inParty world buyer.Id) && not (Cues.namesThing input item)
                ->
                wares world buyer @ stockOf world buyer
                |> List.tryFind (Cues.namesThing input)
                |> Option.map (fun own -> op, buyer, own)
            | _ -> None
        | _ -> None

    let names (thing: Item) = Cues.namesThing input thing

    // The hero who hands it over: another one may well have such a thing.
    let holdsNamed = coin |> List.exists (fun who -> World.itemsHeldBy who world |> List.exists names)

    match ops |> List.choose toBuyer, ops |> List.filter (fun op -> op.IsTransferItem || op.IsCreateItem) with
    | [ op, buyer, own ], [ _ ] when not coin.IsEmpty && not holdsNamed ->
        let rest = ops |> List.filter (fun other -> other <> op && not other.IsChangeGold)

        Some
            { Ops = rest
              Changed = ops |> List.filter (fun other -> not (List.contains other rest))
              Told = $"The {own.Name} is {buyer.Name}'s already. No deal is made: no thing and no gold changes hands."
              IsRefused = true
              Seller = buyer.Id
              Left = []
              Parts = []
              Sold = []
              Coin = 0 }
    | _ -> None

/// The sums that the last pages told, without the price of another thing of the seller's.
let private toldFor (world: World) (seller: Character) (bought: Bought list) (told: string list) =
    let isBought (item: Item) =
        bought
        |> List.exists (fun one ->
            one.Stock |> Option.exists (isSame item.Name)
            || one.From |> Option.exists (fun (from, _) -> from.Id = item.Id))

    let others =
        wares world seller @ stockOf world seller
        |> List.filter (isBought >> not)
        |> List.choose priceOfOne
        |> Set.ofList

    let own = bought |> List.map (fun one -> one.Price / max 1 one.Count) |> Set.ofList
    Set.unionMany (told |> List.map Text.sums) - (others - own)

let private wants =
    Regex(
        @"\b(?:buy|buys|buying|purchas(?:e|es|ing)|pays? for|takes?|taking|wants?|(?:i.d|we.d|would) like (?:the|a|an|that|this|one)|have|swaps?|trades?|(?:walks?|leaves?) (?:out|off|away)? ?with)\b",
        RegexOptions.IgnoreCase
    )

/// The one thing of the seller's that the words ask for: not "his longsword", which is there to be sharpened.
let private wanted (world: World) (input: string) (seller: Character) =
    let isTheirs (item: Item) =
        let last = item.Name.Split ' ' |> Array.last

        Regex.IsMatch(
            input,
            $@"\b(?:his|her|my|our|their|\w+['’]s)\s+(?:\w+\s+)?{Regex.Escape last}",
            RegexOptions.IgnoreCase
        )

    match
        wares world seller @ stockOf world seller
        |> List.filter (Cues.namesThing input)
        |> List.distinctBy _.Name
    with
    | [ one ] when wants.IsMatch input && not (isTheirs one) -> Some one
    | _ -> None

/// Another word for a thing on the shelf: "that red bottle" is a potion.
let private looks (item: Item) =
    let name = item.Name.ToLowerInvariant()

    match item.Kind with
    | Weapon key when Regex.IsMatch(key, "sword|dagger|scimitar|rapier") -> "blade|sword|steel|knife|weapon"
    | Weapon key when key.Contains "bow" -> "bow|weapon"
    | Weapon _ -> "weapon"
    | Armor key when key <> "shield" -> "armou?r|mail|coat|suit"
    | _ when name.Contains "potion" -> "bottle|vial|phial|flask|draught|brew"
    | _ when name.Contains "rope" -> "coil|line"
    | _ when name.Contains "lantern" -> "lamp|light"
    | _ -> "(?!)"

/// Work on a thing, not the thing.
let private ofWork =
    Regex(
        @"\b(?:sharpen|mend|repair|fix|fill|polish|clean|hone|straighten|look(?:ed)? at|identif|rent|hire|borrow)\w*",
        RegexOptions.IgnoreCase
    )

let private asksFor = Regex(@"\bfor (?:that|this|the)\b", RegexOptions.IgnoreCase)

/// The one thing in a shop here that costs just what was paid and that the words tell by its look: "that red bottle", never
/// "her blade" or "a bottle of wine".
let private byLook (world: World) (input: string) (sum: int) =
    let isTold (item: Item) =
        Regex.IsMatch(
            input,
            $@"\b(?:that|this|the|an?|one)\s+(?:[\w-]+\s+){{0,3}}?(?:{looks item})s?\b(?!\s+of\b)",
            RegexOptions.IgnoreCase
        )

    if (wants.IsMatch input || asksFor.IsMatch input) && not (ofWork.IsMatch input) then
        Asked.company world
        |> List.filter (fun seller -> world.Shops.ContainsKey seller.Id)
        |> List.collect (fun seller -> wares world seller @ stockOf world seller |> List.distinctBy _.Name)
        |> List.filter (fun item -> priceOfOne item = Some sum && isTold item)
    else
        []

/// "The longsword goes to Mira", written with the id of her own shortsword, or its price paid and no thing at all: the thing
/// that the words ask for is meant.
let private meant (world: World) (input: string) (ops: Op list) =
    let toSelf op =
        match op with
        | TransferItem(id, toward) ->
            match world.Items.TryFind id, memberAt world toward with
            | Some item, Some taker when item.Holder = HeldBy taker -> Some(op, toward)
            | _ -> None
        | _ -> None

    let comes op =
        match op with
        | CreateItem spec -> (memberAt world spec.Destination).IsSome
        | TransferItem(id, toward) ->
            (memberAt world toward).IsSome
            && world.Items.TryFind id |> Option.exists (Rulings.isHeldByParty world >> not)
        | _ -> false

    let own = ops |> List.choose toSelf

    let thing (item: Item) toward =
        CreateItem(
            alike
                item
                { Name = item.Name
                  Description = item.Description
                  Category = ItemCategory.Gear
                  SrdKey = None
                  Worth = None
                  Destination = toward
                  Quantity = 1 }
        )

    let paid =
        ops
        |> List.choose (function
            | ChangeGold(who, gold) when inParty world who -> Some(who, -gold)
            | _ -> None)

    if ops |> List.exists comes then
        ops
    else
        let asked =
            match Asked.company world |> List.choose (wanted world input), paid with
            | [], [ _, sum ] -> byLook world input sum
            | named, _ -> named

        match own, paid, asked with
        | (first, toward) :: _, _, [ item ] when ops |> List.exists _.IsChangeGold ->
            ops
            |> List.filter (fun op -> op = first || not (own |> List.exists (fun (other, _) -> other = op)))
            |> List.distinct
            |> List.map (fun op -> if op = first then thing item toward else op)
        // Its very price is paid, and nothing comes for it.
        | [], [ payer, sum ], [ item ] when
            priceOfOne item = Some sum
            && not (ops |> List.exists (Sales.handedOver world input >> Option.isSome))
            ->
            ops @ [ thing item (Destination(Id.character payer)) ]
        | _ -> ops

/// Paid for and put down "here", with nothing else coming to them: it is the first payer's.
let private putDown (world: World) (ops: Op list) =
    let payer =
        ops
        |> List.tryPick (function
            | ChangeGold(who, gold) when gold < 0 && inParty world who -> Some who
            | _ -> None)

    let isGiven op =
        match op with
        | CreateItem spec -> (memberAt world spec.Destination).IsSome
        | TransferItem(_, toward) -> (memberAt world toward).IsSome
        | _ -> false

    let isForSale (item: Item) =
        Asked.company world |> List.exists (fun seller -> item.Holder = HeldBy seller.Id)
        && not item.Kind.IsTreasure

    let isHere (Destination target) =
        target.Trim().ToLowerInvariant() = "here" || world.Locations.ContainsKey(LocationId target)

    match payer with
    | Some payer when not (ops |> List.exists isGiven) ->
        ops
        |> List.map (fun op ->
            match op with
            | TransferItem(id, toward) when isHere toward && world.Items.TryFind id |> Option.exists isForSale ->
                TransferItem(id, Destination(Id.character payer))
            | _ -> op)
    | _ -> ops

let private passesOn =
    Regex(@"\b(?:hands?|gives?|pass(?:es)?|toss(?:es)?)\s+(?:it|them)\s+(?:over\s+)?to\b", RegexOptions.IgnoreCase)

/// "Buys the potion and hands it to Bram", written with a thing of her own that the words do not name: the bought one goes on.
let private handedOn (world: World) (input: string) (ops: Op list) =
    let strays =
        ops
        |> List.choose (fun op ->
            match op with
            | TransferItem(id, toward) ->
                match world.Items.TryFind id, memberAt world toward with
                | Some item, Some taker when
                    Rulings.isHeldByParty world item && item.Holder <> HeldBy taker && not (Cues.namesThing input item)
                    ->
                    Some(op, toward)
                | _ -> None
            | _ -> None)

    let bought =
        ops
        |> List.filter (fun op ->
            match op with
            | CreateItem spec -> (memberAt world spec.Destination).IsSome
            | TransferItem(id, toward) ->
                (memberAt world toward).IsSome
                && world.Items.TryFind id |> Option.exists (Rulings.isHeldByParty world >> not)
            | _ -> false)

    match strays, bought with
    | (stray, toward) :: others, [ one ] when passesOn.IsMatch input && others |> List.forall (snd >> (=) toward) ->
        ops
        |> List.filter (fun op -> op <> stray && not (others |> List.exists (fst >> (=) op)))
        |> List.map (fun op ->
            match op with
            | CreateItem spec when op = one -> CreateItem { spec with Destination = toward }
            | TransferItem(id, _) when op = one -> TransferItem(id, toward)
            | _ -> op)
    | _ -> ops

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
                && isSame spec.Name sale.Item.Name)
            |> not
        | _ -> true)

let private settleRead (world: World) (told: string list) (won: bool) (input: string) (ops: Op list) : Settled option =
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

        /// Treasure is for sale in a shop only: anybody else hands over a reward.
        let isForSale (item: Item) = world.Shops.ContainsKey seller.Id || not item.Kind.IsTreasure

        let comes op =
            match op with
            | CreateItem spec ->
                memberAt world spec.Destination |> Option.map (fun taker -> made world seller taker spec)
            | TransferItem(id, toward) ->
                match memberAt world toward, world.Items.TryFind id with
                | Some taker, Some item when not (item.Holder = HeldBy taker) && not (Rulings.isHeldByParty world item) ->
                    own id
                    |> Option.filter isForSale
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
            // Handed over and made as well: one thing, however many were made.
            let handed =
                bought
                |> List.choose (fun one ->
                    if one.Op.IsTransferItem then one.From |> Option.map (fst >> _.Name) else None)

            let bought =
                bought
                |> List.filter (fun one ->
                    match one.Op with
                    | CreateItem spec -> not (handed |> List.exists (isSame spec.Name))
                    | _ -> true)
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

    match deals with
    | [ seller, bought, given ] when
        theirs |> List.forall (fun (who, _) -> who = seller.Id)
        && (gains.IsEmpty || not given.IsEmpty)
        && given |> List.forall (fun sale -> Trade.buys world sale.Item)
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

        let written = (charges |> List.sumBy snd) - (gains |> List.sumBy snd)

        let traded = given |> List.sumBy (fun sale -> Trade.givenFor sale.Item |> Option.defaultValue 0)

        // What was traded in is left out of a sum that is the whole price of the goods.
        let stands =
            // A bargain won never raises the price.
            (won && written <= cost - traded)
            || (not (not given.IsEmpty && written = cost)
                && Rulings.agreed (Set.union (Text.sums input) (toldFor world seller bought told)) count written)

        let due = if stands then written else cost - traded
        let funds = shop |> Option.map _.Till |> Option.defaultValue seller.Purse

        let paid =
            if due > 0 then
                shares world input due charges
            elif due = 0 then
                Some []
            // The things traded in are worth more: the rest comes back.
            else
                Some [ given.Head.Seller.Id, max -funds due ]

        paid
        |> Option.map (pooled world input)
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

            /// Another hero's own thing that comes along with the goods, though the words do not name it.
            let isStray op =
                match op with
                | TransferItem(id, toward) ->
                    match world.Items.TryFind id, memberAt world toward with
                    | Some item, Some taker ->
                        Rulings.isHeldByParty world item
                        && item.Holder <> HeldBy taker
                        && bought |> List.exists (fun one -> one.Taker = taker)
                        && not (Cues.namesThing input item)
                    | _ -> false
                | _ -> false

            let rest = ops |> List.filter (fun op -> not (isOfDeal op || isStray op))
            let was = ops |> List.filter (fun op -> isOfDeal op || isStray op)

            match short with
            | Some(who, sum) ->
                let payer = world.Characters[who]

                { Ops = rest
                  Changed = was
                  Told = tooDear payer sum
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

        let short = charges |> List.tryFind (fun (who, sum) -> sum > world.Characters[who].Purse)

        match short, Asked.company world with
        | Some(who, sum), seller :: _ when isPlain && ops |> List.exists isGoods ->
            let was, rest = ops |> List.partition (fun op -> isGoods op || isOurCoin op)

            Some
                { Ops = rest
                  Changed = was
                  Told = tooDear world.Characters[who] sum
                  IsRefused = true
                  Seller = seller.Id
                  Left = []
                  Parts = []
                  Sold = []
                  Coin = 0 }
        | _ -> None

/// `told`: the words of the last pages, where a price may have been agreed. `won`: a bargaining roll was won on this page.
let settle (world: World) (told: string list) (won: bool) (input: string) (ops: Op list) : Settled option =
    settleRead
        world
        told
        won
        input
        (ops |> putDown world |> meant world input |> handedOn world input |> righted world input)
    |> Option.map (fun deal ->
        { deal with
            Changed = ops |> List.filter (fun op -> not (List.contains op deal.Ops)) })
    |> Option.orElseWith (fun () ->
        if world.Combat.IsNone then
            forNothing world input ops |> Option.orElseWith (fun () -> notTheirs world input ops)
        else
            None)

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
