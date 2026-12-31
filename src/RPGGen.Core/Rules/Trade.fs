/// A trader's counter (#328, docs/design/trade-screen.md): what is for sale and for how much, what an offer brings, and
/// the events of a deal. Pure. The page only shows what these say. All sums are gold.
module RPGGen.Core.Trade

open System
open System.Text.RegularExpressions
open FsToolkit.ErrorHandling

let private day (world: World) = World.minutes world.Clock / 1440

/// How the trader feels today: a cool one is civil again the next day.
let mood (world: World) (shop: Shop) =
    match shop.Mood with
    | Cool since when since < day world -> Plain
    | mood -> mood

let private warmer (world: World) (shop: Shop) =
    match mood world shop with
    | Cool _ -> Plain
    | Plain
    | Warm -> Warm

let private colder (world: World) (shop: Shop) =
    match mood world shop with
    | Warm -> Plain
    | Plain
    | Cool _ -> Cool(day world)

// ---------- What is on each side ----------

/// Something that may change hands, by the lot.
type Good =
    {
        Item: Item
        /// How many pieces go together.
        Lot: int
        /// How many lots there are.
        Lots: int
        /// What the party pays for a lot, and what the trader gives for one.
        Asked: int
        Given: int
        /// Gear that costs more than 1 gold: only its price can be bargained over (or nothing bought is safe to sell).
        Dear: bool
        /// Why it cannot be laid on the counter.
        Barred: string option
    }

let private listing (item: Item) =
    match item.Kind with
    | Weapon key
    | Armor key -> Srd.listedKey key
    | Gear -> Srd.listed item.Name
    | Treasure _ -> None

let private good (item: Item) =
    let whole worth =
        { Item = item
          Lot = item.Quantity
          Lots = 1
          Asked = worth
          Given = worth
          Dear = false
          Barred = None }

    match item.Kind, listing item with
    // One worth for the stack, however many pieces.
    | Treasure worth, _ -> whole (max 1 worth)
    | _, Some price ->
        { Item = item
          Lot = price.Lot
          Lots = item.Quantity / price.Lot
          Asked = Srd.buyPrice price.Lot price
          Given = Srd.salePrice price.Lot price
          Dear = price.Gold > 1
          Barred = if item.Quantity < price.Lot then Some $"sold only {price.Lot} at a time" else None }
    // Nobody knows what it is worth: 1 gold for all of it.
    | _, None -> whole 1

/// `lots` of a plain thing as the item it becomes when bought.
let private stocked (name: string) (lots: int) =
    let titled =
        name.Split ' '
        |> Array.map (fun word ->
            if word = "of" || word = "and" then
                word
            else
                word.Substring(0, 1).ToUpperInvariant() + word.Substring 1)
        |> String.concat " "

    let kind =
        let called (listed: string) = listed.Equals(name, StringComparison.OrdinalIgnoreCase)

        match Srd.weapons |> List.tryFind (_.Name >> called), Srd.armor |> List.tryFind (_.Name >> called) with
        | Some weapon, _ -> Weapon weapon.Key
        | None, Some armor -> Armor armor.Key
        | None, None -> Gear

    { Id = ItemId(Slug.ofName name)
      Name = titled
      Kind = kind
      Description = ""
      Holder = InLocation(LocationId "")
      Quantity = lots * (Srd.listed name |> Option.map _.Lot |> Option.defaultValue 1)
      Tags = Set.empty }

/// The plain goods on the shelf, each with its name in the stock.
let stock (shop: Shop) = shop.Stock |> Map.toList |> List.map (fun (name, lots) -> name, good (stocked name lots))

let private emptyFirst (why: string) (world: World) (good: Good) =
    let full =
        world.Items.Values
        |> Seq.exists (fun inside -> inside.Holder = InContainer good.Item.Id && Lookup.inSight inside)

    if full then { good with Barred = Some why } else good

/// The things of the trader's own that are for sale. What has left their hands in the story is not.
let shelf (world: World) (trader: CharacterId) (shop: Shop) =
    shop.Goods
    |> List.choose world.Items.TryFind
    |> List.filter (fun item -> item.Holder = HeldBy trader && Lookup.inSight item)
    |> List.map (good >> emptyFirst "not empty, so not for sale" world)

/// The companion whose own thing it is, also when they have lent it to somebody else of the party. The dead never leave, so
/// nothing is kept for them.
let private owner (world: World) (item: ItemId) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.tryFind (fun one -> one.Life <> Dead && one.Brought |> Option.exists (Set.contains item))

let private ofSomebody =
    Regex(
        @"^(?:the\s+)?(?:[\w-]+\s+){0,2}[\w-]+(?:['’]s|s['’])\s+",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// The names a quest may call the thing by: its own, and that without whose it is ("Marta's Silver Locket" is "the silver
/// locket"), unless any shop has that.
let private calledBy (item: Item) =
    let short = ofSomebody.Replace(item.Name, "").Trim()

    [ item.Name
      if short <> "" && short <> item.Name && (Srd.listed short).IsNone then
          short ]

/// What a member of the party carries, packs and pouches included.
let pack (world: World) (member': Character) =
    /// An open quest names it, and it is no plain thing that any shop has.
    let wanted (item: Item) =
        let named = Cues.wholeWords (calledBy item |> List.map Regex.Escape)

        (Srd.listed item.Name).IsNone
        && world.Quests.Values
           |> Seq.exists (fun quest -> quest.Status = Active && named.IsMatch $"{quest.Title} {quest.Goal}")

    world.Items.Values
    |> Seq.filter (fun item -> Lookup.inSight item && World.keeperOf world item = Some member'.Id)
    |> Seq.map (fun item ->
        let good = good item |> emptyFirst "empty it first" world

        { good with
            Barred =
                match owner world item.Id with
                | Some companion -> Some $"it is {companion.Name}'s own"
                | None when wanted item -> Some "a quest needs it"
                | None -> good.Barred })
    |> Seq.toList

let party (world: World) = world.Party |> List.choose world.Characters.TryFind

/// Whether what the party gets can go to them.
let mayCarry (member': Character) = member'.Life <> Dead

// ---------- The offer ----------

/// Goods laid on the counter, by the lot, and the gold beside them: from the party, or below 0 from the till.
type Deal =
    {
        /// Who carries what is bought, and pays first.
        Receiver: CharacterId
        Stock: Map<string, int>
        Goods: Map<ItemId, int>
        Sold: Map<ItemId, int>
        Coin: int
    }

/// What an offer is to the trader.
type Offer =
    /// Their price, or a little over it: done.
    | Fair
    /// Well over it: done, and they think better of the party.
    | Generous
    /// Under it: a roll against this DC, and their price stands if it is lost.
    | Hopeful of dc: int
    /// The same, and they think less of the party if it is lost.
    | Cheeky of dc: int
    /// Too far under it: no roll, and they think less of the party.
    | Insult

/// What the trader makes of the goods on the counter, whatever the gold.
type Terms =
    {
        /// What each side is worth to the trader, without the gold.
        Gets: int
        Gives: int
        /// Off for a friend.
        Kindness: int
        /// The gold that makes it fair (as `Deal.Coin`), and what is asked for in fact: a till can run short.
        Price: int
        Fair: int
        Till: int
        Purse: int
        /// Why they will not bargain.
        Firm: string option
        /// The offers from the least the slider reaches to the most, each up to where the next begins.
        Offers: (int * Offer) list
    }

/// Whoever talks best does the talking.
let talker (world: World) =
    World.heroes world
    |> List.filter Sheet.canAct
    |> List.sortByDescending (fun member' -> Sheet.skillBonus member' Persuasion + Checks.exhaustionPenalty member')
    |> List.tryHead

/// Why nobody can trade with them now, or their shop.
let shopOf (world: World) (trader: CharacterId) : Result<Character * Shop, string> =
    let person = world.Characters.TryFind trader
    let name = person |> Option.map _.Name |> Option.defaultValue "That person"

    match person, world.Shops.TryFind trader with
    | Some person, Some shop when
        world.Combat.IsNone
        && person.Attitude <> Hostile
        && not (World.isBound world person || World.isNoKeeper world person)
        && List.contains person (Asked.company world)
        && (talker world).IsSome
        ->
        Ok(person, shop)
    | _, None -> Error $"{name} keeps no shop."
    | _ -> Error $"{name} cannot trade with you now."

/// The goods the deal names, each with its count of lots, or why one of them cannot be had.
let private laid (goods: ('key * Good) list) (wanted: Map<'key, int>) =
    wanted
    |> Map.toList
    |> List.traverseResultM (fun (key, lots) ->
        match goods |> List.tryFind (fun (known, _) -> known = key) with
        | Some(_, { Barred = Some why; Item = item }) -> Error $"{item.Name}: {why}."
        | Some(_, good) when lots >= 1 && lots <= good.Lots -> Ok(key, good, lots)
        | _ -> Error "Something on the counter is not there any more.")

let private byItem goods = goods |> List.map (fun good -> good.Item.Id, good)

let private laidDeal (world: World) (trader: CharacterId) (shop: Shop) (deal: Deal) =
    result {
        let! stock = laid (stock shop) deal.Stock
        let! goods = laid (byItem (shelf world trader shop)) deal.Goods
        let! sold = laid (party world |> List.collect (pack world) |> byItem) deal.Sold
        return stock, goods, sold
    }

let private worth price goods = goods |> List.sumBy (fun (_, good, lots) -> lots * price good)

/// The least gear, in gold, that is bargained over.
let private worthTalk = 5

let private termsOf (world: World) (shop: Shop) (stock, goods, sold) =
    let dear price good = if good.Dear then price good else 0
    let got = worth _.Asked stock + worth _.Asked goods
    let given = worth _.Given sold
    let gear = worth (dear _.Asked) stock + worth (dear _.Asked) goods + worth (dear _.Given) sold
    let kindness = if mood world shop = Warm then gear / 10 else 0
    let price = got - given - kindness
    let fair = max -shop.Till price
    let purse = party world |> List.sumBy _.Purse

    let firm =
        if (mood world shop).IsCool then Some "marked prices only today"
        elif shop.Haggled = Some(day world) then Some "no more bargaining today"
        elif gear < worthTalk then Some "too little gear here to bargain over"
        else None

    let much = max 5 ((max got given + 4) / 5)

    { Gets = got
      Gives = given
      Kindness = kindness
      Price = price
      Fair = fair
      Till = shop.Till
      Purse = purse
      Firm = firm
      Offers =
        [ if firm.IsNone then
              fair - gear / 5, Cheeky 20
              fair - gear / 10, Hopeful 15
              fair - gear / 20, Hopeful 10
          fair, Fair
          // No thanks for gold that only fills a short till.
          if fair = price then
              fair + much, Generous ]
        // The till holds no more than this, and an offer that no gold falls in is not one.
        |> List.map (fun (from, offer) -> max -shop.Till from, offer)
        |> List.rev
        |> List.distinctBy fst
        |> List.rev }

/// Gear can come into a story for next to nothing, and the page limits count only coin and treasure.
let private noGearForTreasure coin goods sold =
    let treasure goods = goods |> List.filter (fun (_, good, _) -> good.Item.Kind.IsTreasure) |> worth _.Asked

    (treasure goods <= max 0 coin + treasure sold)
    |> Result.requireTrue "Treasure is sold for gold or for treasure, not for gear."

/// The trader's terms for the goods, or why the counter cannot take them.
let terms (world: World) (trader: CharacterId) (deal: Deal) =
    result {
        let! _, shop = shopOf world trader
        let! stock, goods, sold = laidDeal world trader shop deal
        let terms = termsOf world shop (stock, goods, sold)
        do! noGearForTreasure terms.Price goods sold
        return terms
    }

/// What `coin` is to the trader; None when it is under a price they do not bargain over.
let weigh (terms: Terms) (coin: int) =
    match terms.Offers |> List.tryFindBack (fun (from, _) -> coin >= from), terms.Firm with
    | Some(_, offer), _ -> Some offer
    | None, None -> Some Insult
    | None, Some _ -> None

// ---------- The deal ----------

/// Words with no plural and no "a".
let private uncounted =
    set
        [ "acid"
          "alchemist's fire"
          "holy water"
          "ink"
          "oil"
          "paper"
          "parchment"
          "perfume"
          "basic poison"
          "rope"
          "string"
          "ale"
          "bread"
          "cheese"
          "wine" ]

/// "a rope", "10 candles", "a suit of chain mail", "Fenn's Quarterstaff".
let private counted (item: Item) (count: int) =
    let name = item.Name.ToLowerInvariant()
    let plain = item.Kind.IsTreasure |> not && (Srd.listed item.Name).IsSome

    let plural (noun: string) =
        if noun.EndsWith 's' then noun
        elif noun.EndsWith 'x' || noun.EndsWith "ch" then noun + "es"
        else noun + "s"

    // A kit's "Handaxes" are a stack named in the plural.
    let name =
        match item.Kind with
        | Weapon key ->
            Srd.tryWeapon key
            |> Option.map _.Name.ToLowerInvariant()
            |> Option.filter (fun one -> plural one = name)
            |> Option.defaultValue name
        | _ -> name

    let a (noun: string) = if "aeiou".Contains noun[0] then $"an {noun}" else $"a {noun}"

    match item.Kind with
    | _ when not plain -> if count > 1 then $"{count} × {item.Name}" else item.Name
    | Armor key when key <> "shield" -> if count > 1 then $"{count} suits of {name}" else $"a suit of {name}"
    | _ when uncounted.Contains name -> if count > 1 then $"{count} measures of {name}" else $"some {name}"
    | _ when count = 1 -> if name.EndsWith 's' then $"some {name}" else a name
    | _ ->
        match name.Split(" of ", 2) with
        | [| head; rest |] -> $"{count} {plural head} of {rest}"
        | _ -> $"{count} {plural name}"

/// Who takes the trader's gold: an animal that carries the goods has no purse (#319), so the talker is paid.
let private payee (world: World) (receiver: CharacterId) =
    talker world
    |> Option.filter (fun _ -> World.isAnimal world.Characters[receiver])
    |> Option.map _.Id
    |> Option.defaultValue receiver

let private ledger (world: World) (receiver: Character) (deal: Deal) got given =
    let words goods = goods |> List.map (fun (good: Good, lots) -> counted good.Item (lots * good.Lot))

    let gave =
        [ if not (List.isEmpty given) then
              "gave " + Names.joinAnd (words given)
          if deal.Coin > 0 then
              $"paid {deal.Coin} gold" ]

    let took =
        [ if not (List.isEmpty got) then
              receiver.Id, words got
          if deal.Coin < 0 then
              payee world receiver.Id, [ $"{-deal.Coin} gold" ] ]
        |> List.groupBy fst
        |> List.map (fun (who, things) ->
            $"{world.Characters[who].Name} came away with {things |> List.collect snd |> Names.joinAnd}")

    let first = if gave.IsEmpty then "You gave nothing" else "You " + Names.joinAnd gave

    if took.IsEmpty then $"{first}." else $"{first}, and {Names.joinAnd took}."

/// `pieces` of a thing for `toward`: more of the same thing there (one that it `joins`), or a stack of its own.
let private add (world: World) (toward: CharacterId) (joins: ItemId -> bool) (item: Item) (pieces: int) =
    World.itemsHeldBy toward world
    |> List.tryFind (fun other ->
        Lookup.inSight other && other.Name = item.Name && other.Kind = item.Kind && joins other.Id)
    |> Option.map (fun other -> QuantitySet(other.Id, other.Quantity + pieces))
    |> Option.defaultWith (fun () ->
        ItemCreated
            { item with
                Id = ItemId(Slug.unique (World.idTaken world) (Slug.ofName item.Name))
                Holder = HeldBy toward
                Quantity = pieces })

/// Moves `pieces` of an item to `toward`: the whole of it, or a part.
let private hand (pieces: int) (toward: CharacterId) (joins: ItemId -> bool) (world: World) (id: ItemId) =
    let item = world.Items[id]

    if pieces = item.Quantity then
        let wearers = world.Characters.Values |> Seq.filter _.Equipped.Contains(id) |> Seq.toList

        wearers
        |> List.fold
            (fun events wearer -> Decide.acAfter world wearer events)
            ((wearers |> List.map (fun wearer -> Unequipped(wearer.Id, id)))
             @ [ ItemTransferred(id, HeldBy toward) ])
    else
        [ QuantitySet(id, item.Quantity - pieces); add world toward joins item pieces ]

/// The receiver's purse first, then the others'.
let private pay (world: World) (receiver: CharacterId) (coin: int) =
    if coin < 0 then
        [ GoldChanged(payee world receiver, -coin) ]
    else
        party world
        |> List.sortBy (fun member' -> member'.Id <> receiver)
        |> List.mapFold
            (fun due member' ->
                let part = min due (member'.Purse)
                (member'.Id, part), due - part)
            coin
        |> fst
        |> List.filter (fun (_, part) -> part > 0)
        |> List.map (fun (who, part) -> GoldChanged(who, -part))

let private close (world: World) (trader: CharacterId) (shop: Shop) (deal: Deal) goods sold =
    let step change (world: World, events: Event list) =
        let made: Event list = change world
        Evolve.fold world made, events @ made

    // Nothing bought joins what is a companion's own, and nothing sold what the trader keeps.
    let joins (id: ItemId) = (owner world id).IsNone

    let onShelf (id: ItemId) = List.contains id shop.Goods

    let after, events =
        [ for KeyValue(name, lots) in deal.Stock do
              fun world ->
                  let item = stocked name lots
                  [ add world deal.Receiver joins item item.Quantity ]
          for id, good: Good, lots in goods do
              fun world -> hand (lots * good.Lot) deal.Receiver joins world id
          for id, good: Good, lots in sold do
              fun world -> hand (lots * good.Lot) trader onShelf world id
          fun world -> pay world deal.Receiver deal.Coin ]
        |> List.fold (fun soFar change -> step change soFar) (world, [])

    let before = World.itemsHeldBy trader world |> List.map _.Id |> Set.ofList
    let now = World.itemsHeldBy trader after |> List.map _.Id

    let stocked =
        deal.Stock
        |> Map.fold
            (fun (left: Map<string, int>) name lots ->
                if left[name] = lots then left.Remove name else left.Add(name, left[name] - lots))
            shop.Stock

    events,
    { shop with
        Stock = stocked
        Goods = now |> List.filter (fun id -> List.contains id shop.Goods || not (before.Contains id))
        Till = shop.Till + deal.Coin }

/// How the trader takes an offer, for the words they say.
type Answer =
    | Agreed
    | Delighted
    | GaveWay
    | Unmoved
    | Soured
    | Insulted

/// The party's offer: what it brings, or why the counter cannot take it. A refused offer changes nothing.
let offer (rng: Rng) (world: World) (trader: CharacterId) (deal: Deal) : Result<Answer * CounterEntry, string> =
    result {
        let! person, shop = shopOf world trader
        let! stock, goods, sold = laidDeal world trader shop deal
        let terms = termsOf world shop (stock, goods, sold)

        do!
            (deal.Stock.IsEmpty && deal.Goods.IsEmpty && deal.Sold.IsEmpty)
            |> Result.requireFalse "Nothing is on the counter."

        let! receiver =
            party world
            |> List.tryFind (fun member' -> member'.Id = deal.Receiver && mayCarry member')
            |> Result.requireSome "Nobody is there to carry it."

        do! (deal.Coin <= terms.Purse) |> Result.requireTrue $"You have only {terms.Purse} gold."
        do! (deal.Coin >= -shop.Till) |> Result.requireTrue $"{person.Name} has only {shop.Till} gold."

        do! noGearForTreasure deal.Coin goods sold

        let! weighed =
            weigh terms deal.Coin
            |> Result.requireSome $"""{person.Name} will not bargain: {terms.Firm |> Option.defaultValue ""}."""

        let entry line roll events (shop: Shop) =
            { Trader = trader
              Line = line
              Roll = roll
              TakesBack = false
              Events = events @ [ ShopSet(trader, shop) ] }

        let goodsOf laid = laid |> List.map (fun (_, good, lots) -> good, lots)

        let closed roll change =
            let events, after = close world trader shop deal goods sold

            let line = ledger world receiver deal (goodsOf stock @ goodsOf goods) (goodsOf sold)

            entry (Some line) roll events (change after)

        let soured (shop: Shop) = { shop with Mood = colder world shop }
        let haggled (shop: Shop) = { shop with Haggled = Some(day world) }

        let talk dc cheeky =
            let roll = Checks.checkDc rng world (talker world).Value (SkillCheck Persuasion) dc Normal

            match roll with
            | Checked(_, _, _, _, true) -> GaveWay, closed (Some roll) haggled
            | _ when cheeky -> Soured, entry None (Some roll) [] (shop |> haggled |> soured)
            | _ -> Unmoved, entry None (Some roll) [] (haggled shop)

        return
            match weighed with
            | Fair -> Agreed, closed None id
            | Generous -> Delighted, closed None (fun (after: Shop) -> { after with Mood = warmer world shop })
            | Hopeful dc -> talk dc false
            | Cheeky dc -> talk dc true
            | Insult -> Insulted, entry None None [] (soured shop)
    }

/// The page's last deal, if it was with this trader and nothing else has happened at a counter since: it can be taken back.
let lastDeal (trader: CharacterId) (page: Page) =
    page.Counter
    |> Option.defaultValue []
    |> CounterEntry.lastDeal
    |> Option.filter (fun last -> last.Deal.Trader = trader)

/// Takes the last deal back: goods, gold and mood are as they were before it, but a roll that was made stays made.
/// `before`: the world without that deal and what stays of later ones.
let takeBack (before: World) (last: LastDeal) : CounterEntry =
    let bargained =
        [ if last.Deal.Roll.IsSome then
              last.Deal.Trader
          for event in last.Remains |> List.collect _.Events do
              match event with
              | ShopSet(trader, _) -> trader
              | _ -> () ]
        |> List.distinct

    { Trader = last.Deal.Trader
      Line = None
      Roll = None
      TakesBack = true
      Events =
        [ for trader in bargained do
              match before.Shops.TryFind trader with
              | Some shop -> ShopSet(trader, { shop with Haggled = Some(day before) })
              | None -> () ] }

// ---------- A sale in words ----------

/// Whether the counter takes the thing at all: not a companion's own, a quest's, or too few of what goes by the lot.
let buys (world: World) (item: Item) =
    party world
    |> List.collect (pack world)
    |> List.exists (fun good -> good.Item.Id = item.Id && good.Barred.IsNone)

/// What all of the item costs the party, and what a trader gives for it: None when nobody knows what it is worth.
let priceOf (item: Item) =
    match item.Kind with
    | Treasure worth -> Some(max 1 worth)
    | _ -> listing item |> Option.map (Srd.buyPrice item.Quantity)

let givenFor (item: Item) =
    match item.Kind with
    | Treasure worth -> Some(max 1 worth)
    | _ -> listing item |> Option.map (Srd.salePrice item.Quantity)

/// May the price be talked down now: not of a trader who is cool, and once a day, at the counter or in words?
let mayBargain (world: World) (shop: Shop) = not (mood world shop).IsCool && shop.Haggled <> Some(day world)

/// The shop after a purchase in words: `left`, pieces of the stock that went, `sold`, what it took in, and the gold.
/// `won`: the price was the day's bargain.
let afterDeal
    (world: World)
    (trader: CharacterId)
    (shop: Shop)
    (left: (string * int) list)
    (sold: ItemId list)
    (coin: int)
    (won: bool)
    =
    let stock =
        left
        |> List.fold
            (fun (stock: Map<string, int>) (name, pieces) ->
                let lot = Srd.listed name |> Option.map _.Lot |> Option.defaultValue 1

                match stock.TryFind name with
                | Some lots when lots * lot > pieces -> stock.Add(name, lots - (pieces + lot - 1) / lot)
                | _ -> stock.Remove name)
            shop.Stock

    { shop with
        Stock = stock |> Map.filter (fun _ lots -> lots > 0)
        Goods =
            shop.Goods @ sold
            |> List.distinct
            |> List.filter (fun id -> world.Items.TryFind id |> Option.exists (fun item -> item.Holder = HeldBy trader))
        Till = max 0 (shop.Till + coin)
        Haggled = if won then Some(day world) else shop.Haggled }

/// The most the trader gives for these things when they are sold in the player's words: what the counter gives, and at a
/// `won` bargaining roll what the best offer there brings. A thing that no list prices brings what the story says, but
/// never more than the till holds.
let mostInWords (world: World) (shop: Shop) (won: bool) (items: Item list) =
    if items |> List.exists (fun item -> not item.Kind.IsTreasure && (listing item).IsNone) then
        shop.Till
    else
        let sold =
            items
            |> List.map (fun item ->
                let good = good item
                item.Id, good, good.Lots)

        let terms = termsOf world shop ([], [], sold)
        -(if won then terms.Offers |> List.head |> fst else terms.Fair)

/// The shop after a sale in words that brought `gold`: the till is lighter, the things stand on the shelf and a `won` roll
/// was the day's bargaining. A thing that no list prices stays off the shelf: it would be sold back for 1 gold.
let afterWords (world: World) (shop: Shop) (won: bool) (items: Item list) (gold: int) =
    { shop with
        Till = max 0 (shop.Till - gold)
        Goods =
            shop.Goods
            @ (items |> List.filter (fun item -> item.Kind.IsTreasure || (listing item).IsSome) |> List.map _.Id)
            |> List.distinct
        Haggled = if won then Some(day world) else shop.Haggled }

// ---------- A new shop ----------

/// What a kind of shop always has and may have, with the lots of each, and its finer things, of which it has one each.
type private Range =
    { Always: (string * int) list
      Sometimes: (string * int) list
      Finer: string list }

let private range (wares: Wares) =
    match wares with
    | General ->
        { Always = [ "rope", 3; "torch", 2; "rations", 5; "oil", 2; "tinderbox", 2; "waterskin", 2; "backpack", 2 ]
          Sometimes =
            [ "candle", 2
              "hooded lantern", 1
              "crowbar", 1
              "grappling hook", 1
              "blanket", 3
              "bedroll", 2
              "iron spikes", 2
              "sack", 1
              "shovel", 1
              "tent", 1
              "lock", 1
              "hunting trap", 1
              "chain", 1
              "map case", 1
              "healer's kit", 1 ]
          Finer =
            [ "potion of healing"
              "mirror"
              "magnifying glass"
              "climber's kit"
              "bullseye lantern"
              "perfume" ] }
    | Smith ->
        { Always = [ "dagger", 3; "handaxe", 2; "spear", 2; "mace", 1; "javelin", 4; "shield", 1; "leather armor", 1 ]
          Sometimes =
            [ "longsword", 1
              "shortsword", 1
              "battleaxe", 1
              "warhammer", 1
              "flail", 1
              "light hammer", 2
              "shortbow", 1
              "arrow", 2
              "light crossbow", 1
              "crossbow bolt", 2
              "hide armor", 1
              "studded leather armor", 1
              "iron spikes", 2
              "chain", 1
              "manacles", 1 ]
          Finer = [ "chain mail"; "chain shirt"; "scale mail"; "greatsword"; "longbow"; "hand crossbow"; "rapier" ] }
    | Apothecary ->
        { Always =
            [ "healer's kit", 2
              "potion of healing", 2
              "herbalism kit", 1
              "vial", 3
              "glass bottle", 2
              "antitoxin", 1 ]
          Sometimes =
            [ "holy water", 1
              "acid", 1
              "oil", 2
              "candle", 2
              "perfume", 1
              "pouch", 2
              "basket", 1
              "paper", 2
              "ink", 1
              "jug", 1
              "sprig of mistletoe", 1 ]
          Finer = [ "alchemist's fire"; "basic poison"; "component pouch"; "magnifying glass"; "book" ] }
    | Inn ->
        { Always = [ "rations", 6; "bread", 2; "cheese", 2; "ale", 3; "wine", 1; "waterskin", 2; "blanket", 2 ]
          Sometimes =
            [ "candle", 2
              "torch", 1
              "bedroll", 2
              "basket", 1
              "lamp", 1
              "jug", 2
              "sack", 1
              "oil", 1
              "tinderbox", 1
              "barrel", 1
              "bucket", 1 ]
          Finer = [ "lute"; "flute"; "fine clothes"; "map"; "mirror" ] }

/// `count` of `choices`, drawn without putting back.
let private draw (rng: Rng) (count: int) (choices: 'a list) =
    choices
    |> List.map (fun choice -> rng.Next 1000, choice)
    |> List.sortBy fst
    |> List.truncate count
    |> List.map snd

/// The least and the most a new shop has in its till, for the party's level.
let tills (world: World) =
    let level = party world |> List.map _.Level |> List.fold max 1

    if level <= 4 then 50, 100
    elif level <= 10 then 250, 500
    elif level <= 16 then 2500, 5000
    else 10000, 20000

/// A shop of these wares, with a till for the party's level. Someone who is already a friend starts warm.
let openShop (rng: Rng) (world: World) (wares: Wares) (trader: Character) : Shop =
    let range = range wares
    let least, most = tills world

    { Stock =
        range.Always
        @ draw rng 4 range.Sometimes
        @ (draw rng 2 range.Finer |> List.map (fun name -> name, 1))
        |> Map.ofList
      Goods = []
      Till = least - 1 + rng.Next(most - least + 1)
      Mood = (if trader.Attitude = Friendly then Warm else Plain)
      Haggled = None }

/// At most this many people are asked about after one page (a crowd is asked about over the next pages).
let private askedAtOnce = 3

/// The people here whom the party can see and deal with, and of whom nobody knows yet whether they keep a shop, as the
/// players may know them: a button beside somebody must not tell the secret role the DM's arc gave them. Someone the arc
/// made waits until their look is written, for until then there is nothing to tell a trader by.
let unasked (pages: Page list) (world: World) =
    let known = PlayersView.roleless pages world
    let plain = PlayersView.plain pages world

    Asked.company (PlayersView.world pages world)
    |> List.map (fun person -> known.Characters[person.Id])
    |> List.filter (fun person ->
        person.Attitude <> Hostile
        && not (World.isBound world person || World.isNoKeeper world world.Characters[person.Id])
        && not (List.contains (EntityRef.Character person.Id) plain)
        && not (world.Shops.ContainsKey person.Id || world.Shopless.Contains person.Id))
    |> List.truncate askedAtOnce

/// The answers to what a person sells. None: nothing the counter deals in.
let waresWords =
    [ "GENERAL", Some General
      "SMITH", Some Smith
      "APOTHECARY", Some Apothecary
      "INN", Some Inn
      "NOTHING", None ]

/// What a person sells, from the odds in each option order: a kind that is likelier than not in every order.
let wares (odds: Map<string, float> option list) =
    waresWords
    |> List.tryPick (fun (word, wares) ->
        if
            not odds.IsEmpty
            && odds |> List.forall (Option.exists (Map.tryFind word >> Option.exists ((<) 0.5)))
        then
            wares
        else
            None)

/// What the answer about a person comes to. Without a clear kind they sell nothing, and are not asked about again.
let answered (rng: Rng) (world: World) (trader: Character) (wares: Wares option) =
    match wares with
    | Some wares -> ShopSet(trader.Id, openShop rng world wares trader)
    | None -> SellsNothing trader.Id

// ---------- What the next page is told ----------

/// The deals made since the last page was written, each under its trader, for whoever writes the next one.
let settledSince (pages: Page list) =
    pages
    |> List.tryLast
    |> Option.bind _.Counter
    |> Option.defaultValue []
    |> CounterEntry.standing
    |> List.choose (fun entry -> entry.Line |> Option.map (fun line -> entry.Trader, line))
