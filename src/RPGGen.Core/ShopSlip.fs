/// Slips at a shop (#586, docs/design/typed-deal.md section 7): the words name a thing on the shelf, and the answer writes the id of
/// a hero's own thing for it, takes the coin and gives nothing, or makes the thing on the counter. Code reads it from the shop,
/// the purses and who holds what.
module RPGGen.Core.ShopSlip

/// What the words name on the shelves of the people here: each with its shopkeeper, and whether it is a thing of their own (else stock).
let private onShelf (world: World) (input: string) : (CharacterId * Trade.Good * bool) list =
    Asked.company world
    |> List.collect (fun one ->
        match world.Shops.TryFind one.Id with
        | Some shop ->
            (Trade.shelf world one.Id shop |> List.map (fun good -> one.Id, good, true))
            @ (Trade.stock shop |> List.map (fun (_, good) -> one.Id, good, false))
        | None -> [])
    |> List.filter (fun (_, good, _) -> Cues.namesThing input good.Item)

/// The names of the things on the shelves here that the words name.
let shelved (world: World) (input: string) =
    onShelf world input |> List.map (fun (_, good, _) -> good.Item.Name) |> List.distinct

let private isMember (world: World) who = List.contains who world.Party

/// Who gets what goes to this target: whoever holds it, or, for a thing laid down here with no fight on, the one whose shelf the words
/// name (it is on their counter).
let private receiver (world: World) (input: string) (target: string) =
    Denials.holderOf world Set.empty target
    |> Option.orElse (
        match onShelf world input |> List.map (fun (keeper, _, _) -> keeper) |> List.distinct with
        | [ keeper ] when
            world.Combat.IsNone && (target = "here" || LocationId target = world.Characters[keeper].Location)
            ->
            Some keeper
        | _ -> None
    )

/// Something comes and nobody pays: the hero's thing may be the price.
let isSwap (world: World) (ops: Op list) =
    PayerGear.comes world ops && ops |> List.forall (Op.payer >> Option.forall (isMember world >> not))

/// A hero's own thing that goes to a shopkeeper or on their counter, or to another hero when one of them pays, while the words name a
/// thing on the shelf: they name nothing of the hero's, or both things have that name and the hero is not named. The gear question asks about it
/// (`PayerGear`, #280).
let stray (world: World) (input: string) (ops: Op list) (op: Op) : PayerGear.Handover option =
    match op with
    | TransferItem(id, Destination target) ->
        let shelf = onShelf world input
        let taker = receiver world input target |> Option.bind world.Characters.TryFind

        match world.Items.TryFind id, taker with
        | Some({ Holder = HeldBy owner } as item), Some taker when
            isMember world owner && owner <> taker.Id && not (QuestPaid.isAwaited world taker.Id item)
            ->
            let giver = world.Characters[owner]
            let isNamed = Cues.namesThing input item

            let isLikeShelf =
                shelf |> List.exists (fun (_, good, _) -> Names.nameKey good.Item.Name = Names.nameKey item.Name)

            let goesAstray =
                if isMember world taker.Id then
                    ops |> List.exists (Op.payer >> Option.exists (isMember world))
                else
                    shelf |> List.exists (fun (keeper, _, _) -> keeper = taker.Id)

            let isUnsaid =
                not isNamed || (isLikeShelf && not (Cues.namesSomeone giver.Name (Id.character owner) input))

            if goesAstray && isUnsaid && not shelf.IsEmpty then
                Some
                    { Item = item
                      Giver = giver
                      Taker = taker }
            else
                None
        | _ -> None
    | _ -> None

/// A hero's own thing handed to that same hero, while the words name a thing on the shelf: it moves nothing, and may stand for what
/// they buy (the stock has no ids for the Resolver to write).
let idle (world: World) (input: string) (ops: Op list) =
    if (onShelf world input).IsEmpty then
        []
    else
        ops
        |> List.filter (function
            | TransferItem(id, Destination target) ->
                match world.Items.TryFind id with
                | Some { Holder = HeldBy owner } -> isMember world owner && target = Id.character owner
                | _ -> false
            | _ -> false)

/// The answer without its strays. What the one who was to get them pays or promises goes too, when nothing else of the party's is handed
/// over, no quest ends or begins, and nobody else pays or owes anything; true then: nobody keeps a thing and its price (#601).
let without (world: World) (input: string) (strays: Op list) (ops: Op list) : Op list * bool =
    let kept = ops |> List.filter (fun op -> not (List.contains op strays))

    let soldTo op =
        match op with
        | TransferItem(ItemId id, Destination target) ->
            match Denials.holderOf world Set.empty id, receiver world input target with
            | Some giver, Some taker when isMember world giver && not (isMember world taker) -> Some taker
            | _ -> None
        | _ -> None

    let isPlain (buyer: CharacterId) =
        Promises.opened world |> List.forall (fun promise -> promise.From <> buyer)
        && kept
           |> List.forall (function
               | ChangeGold(who, gold) -> gold > 0 && isMember world who || gold < 0 && who = buyer
               | CompleteQuest _
               | StartQuest _
               | PayPromise _
               | KeepPromise _ -> false
               | PromiseReward(who, _, _, _) -> who = buyer
               | op -> (soldTo op).IsNone)

    let isPrice (op: Op) = op.IsChangeGold || op.IsPromiseReward

    match strays |> List.choose soldTo |> List.distinct with
    | [ buyer ] when isPlain buyer -> kept |> List.filter (isPrice >> not), kept |> List.exists isPrice
    | _ -> kept, false

/// A thing of the stock that the answer only makes in the room, and nobody pays for, is still the shop's: it lies on the counter.
let dropShown (world: World) (input: string) (ops: Op list) =
    let shelf = onShelf world input
    let isPaid = ops |> List.exists (Op.payer >> Option.exists (isMember world))

    ops
    |> List.filter (function
        | CreateItem spec when not isPaid ->
            let (Destination target) = spec.Destination

            (Denials.holderOf world Set.empty target).IsSome
            || (Srd.listed spec.Name).IsNone
            || shelf |> List.forall (fun (_, good, _) -> Names.nameKey good.Item.Name <> Names.nameKey spec.Name)
        | _ -> true)

/// A thing that the answer makes for a hero who pays, and that the one person whom the telling names holds: it is theirs that goes over,
/// once. Not when the answer moves a thing of that name already, a shop here has it in stock, or somebody else gets the coin.
let theirOwn (world: World) (told: string) (ops: Op list) =
    let company = Asked.company world

    let sellers = company |> List.filter (fun one -> Cues.namesSomeone one.Name (Id.character one.Id) told)

    let isPaid = ops |> List.exists (Op.payer >> Option.exists (isMember world))

    let isFor (seller: Character) =
        ops
        |> List.forall (function
            | ChangeGold(who, gold) when gold > 0 -> who = seller.Id
            | _ -> true)

    match sellers with
    | [ seller ] when isPaid && isFor seller ->
        let moved =
            ops
            |> List.choose (function
                | TransferItem(id, _) -> world.Items.TryFind id |> Option.map (_.Name >> Names.nameKey)
                | _ -> None)

        let stocked =
            company
            |> List.filter (fun one -> one.Id <> seller.Id)
            |> List.choose (fun one -> world.Shops.TryFind one.Id)
            |> List.collect Trade.stock
            |> List.map (fun (_, good) -> Names.nameKey good.Item.Name)

        let held =
            World.itemsHeldBy seller.Id world
            |> List.filter (fun item ->
                Lookup.inSight item
                && not item.Kind.IsTreasure
                && not (List.contains (Names.nameKey item.Name) (moved @ stocked)))

        ops
        |> List.mapFold
            (fun (held: Item list) op ->
                match op with
                | CreateItem spec when TypedDeal.memberAt world spec.Destination |> Option.isSome ->
                    match
                        held
                        |> List.tryFind (fun item ->
                            Names.nameKey item.Name = Names.nameKey spec.Name && item.Quantity = max 1 spec.Quantity)
                    with
                    | Some item ->
                        TransferItem(item.Id, spec.Destination), held |> List.filter (fun one -> one.Id <> item.Id)
                    | None -> op, held
                | op -> op, held)
            held
        |> fst
    | _ -> ops

/// Paid for, and the answer has the seller only put it down (#582): the one thing of theirs that the words name goes to the hero who has a
/// copy of it made, else to the first who pays. Only at its price, in all or from one hero, when nobody else gets coin and nothing else
/// comes to the party: else the coin may be for that, or for the putting down.
let takenUp (world: World) (input: string) (ops: Op list) =
    let payers =
        ops
        |> List.choose (function
            | ChangeGold(who, gold) when gold < 0 && isMember world who -> Some(who, -gold)
            | _ -> None)

    let isPaid (seller: CharacterId) price =
        List.contains price (List.sumBy snd payers :: List.map snd payers)
        && ops
           |> List.forall (function
               | ChangeGold(who, gold) when gold > 0 -> who = seller
               | _ -> true)

    let laid op =
        match op with
        | TransferItem(id, Destination target) when target = "here" || LocationId target = world.PartyLocation ->
            match world.Items.TryFind id with
            | Some({ Holder = HeldBy seller } as item) when
                Asked.company world |> List.exists (fun one -> one.Id = seller)
                && Cues.namesThing input item
                && world.Items.Values |> Seq.forall (fun inside -> inside.Holder <> InContainer id)
                && Trade.priceOf item |> Option.exists (isPaid seller)
                ->
                Some item
            | _ -> None
        | _ -> None

    /// What comes to a hero, and to whom.
    let comes op =
        match op with
        | CreateItem { Destination = toward }
        | TransferItem(_, toward) -> TypedDeal.memberAt world toward |> Option.map (fun who -> op, who)
        | _ -> None

    match payers, ops |> List.choose laid |> List.distinct with
    | (payer, _) :: _, [ item ] when world.Combat.IsNone ->
        let taker =
            match ops |> List.choose comes with
            | [] -> Some payer
            | [ CreateItem spec, who ] when
                TypedDeal.words world item.Name = TypedDeal.words world spec.Name
                && max 1 spec.Quantity = item.Quantity
                ->
                Some who
            | _ -> None

        match taker with
        | Some taker ->
            (ops |> List.filter (fun op -> (laid op).IsNone && (comes op).IsNone))
            @ [ TransferItem(item.Id, Destination(Id.character taker)) ]
        | None -> ops
    | _ -> ops

/// Did a thing come to the party on one of the last two pages? What is paid now may be for that.
let private cameLately (world: World) (pages: Page list) =
    let isOurs holder =
        match holder with
        | HeldBy who -> isMember world who
        | _ -> false

    pages
    |> List.skip (max 0 (pages.Length - 2))
    |> List.filter (fun page -> page.Number > 0)
    |> List.collect Evolve.pageEvents
    |> List.exists (function
        | ItemCreated item -> isOurs item.Holder
        | ItemTransferred(_, holder) -> isOurs holder
        | _ -> false)

/// Paid for and not received: one hero pays, the words name a thing or more on one shelf, and nothing comes. One such thing, and the op
/// that hands it over.
type Owed =
    { Payer: Character
      Gold: int
      Keeper: Character
      Item: Item
      Op: Op }

/// The things on the shelf that the words name in full, the longest name of those that share words ("studded leather", not "leather"); else
/// the one that they name with the most words. One of each name, from the stock if it is there too.
let private meant (world: World) (input: string) (shelf: (CharacterId * Trade.Good * bool) list) =
    let wordsIn text = TypedDeal.words world text |> Set.map (fun word -> if word = "armour" then "armor" else word)

    let said = wordsIn input
    let wordsOf (_, good: Trade.Good, _) = wordsIn good.Item.Name

    let shelf =
        shelf
        |> List.filter (fun (_, good, _) -> good.Barred.IsNone)
        |> List.sortBy (fun (_, _, isOwn) -> isOwn)
        |> List.distinctBy (fun (keeper, good, _) -> keeper, Names.nameKey good.Item.Name)

    // A name of one word is said in full ("torches").
    let isWhole one = (wordsOf one).Count = 1 || Set.isSubset (wordsOf one) said

    match shelf |> List.filter isWhole with
    | [] ->
        let shared one = (Set.intersect (wordsOf one) said).Count
        let most = shelf |> List.map shared |> List.fold max 0

        match shelf |> List.filter (fun one -> shared one = most) with
        | [ one ] -> [ one ]
        | _ -> []
    | full ->
        full
        |> List.filter (fun one ->
            full |> List.forall (fun other -> not (Set.isProperSubset (wordsOf one) (wordsOf other))))

/// The hero of an unnamed slip (`slips`: the strays and the idle ones) gets the things, else the one who pays. Nothing when the coin goes to
/// somebody else, or may be for a thing that came lately.
let owed (world: World) (pages: Page list) (input: string) (slips: Op list) (ops: Op list) : Owed list =
    let comes op =
        match op with
        | TransferItem(id, _) ->
            world.Items.TryFind id |> Option.forall (fun item -> not (Rulings.isHeldByParty world item))
        | CreateItem _
        | PayPromise _
        | KeepPromise _
        | PromiseReward _
        | TendWound _
        // The potion is bought and drunk on the page.
        | Heal _
        | CompleteQuest _
        | StartQuest _ -> true
        | ChangeGold(who, gold) -> isMember world who && gold > 0
        | _ -> false

    let charges =
        ops
        |> List.choose (function
            | ChangeGold(who, gold) when gold < 0 && isMember world who -> Some(who, -gold)
            | _ -> None)

    let isFor keeper =
        ops
        |> List.forall (function
            | ChangeGold(who, gold) when gold > 0 -> who = keeper
            | _ -> true)

    // What a hero hands over under that name is sold, not bought.
    let given =
        TypedDeal.handedOut world ops |> List.map (fun (id, _) -> Names.nameKey world.Items[id].Name)

    let shelf =
        onShelf world input
        |> List.filter (fun (_, good, _) -> not (List.contains (Names.nameKey good.Item.Name) given))

    match charges, meant world input shelf with
    | [ payer, sum ], ((keeper, _, _) :: _ as goods) when
        world.Combat.IsNone
        && isFor keeper
        && not (ops |> List.exists comes)
        && goods |> List.forall (fun (one, _, _) -> one = keeper)
        && not (cameLately world pages)
        ->
        let toward =
            slips
            |> List.tryPick (function
                | TransferItem(id, toward) when not (Cues.namesThing input world.Items[id]) ->
                    TypedDeal.memberAt world toward
                | _ -> None)
            |> Option.defaultValue payer
            |> Id.character
            |> Destination

        goods
        |> List.map (fun (_, good, isOwn) ->
            { Payer = world.Characters[payer]
              Gold = sum
              Keeper = world.Characters[keeper]
              Item = good.Item
              Op =
                if isOwn && good.Item.Quantity = 1 then
                    TransferItem(good.Item.Id, toward)
                else
                    CreateItem(TypedDeal.asMade good.Lot toward good.Item) })
    | _ -> []

/// The one person who may have a hero's coin when the answer says nobody does: the one whom the words name, else the one whom the telling names.
let taker (world: World) (input: string) (told: string) : Character option =
    let named text =
        Asked.company world
        |> List.filter (fun one -> Cues.namesSomeone one.Name (Id.character one.Id) text)

    match named input with
    | [] -> named told |> List.tryExactlyOne
    | [ one ] -> Some one
    | _ -> None
