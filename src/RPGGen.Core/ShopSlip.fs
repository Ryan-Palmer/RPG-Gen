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

let private isMember (world: World) who = List.contains who world.Party

/// A hero's own thing that goes to a shopkeeper, or from one who pays to another hero, while the words name a thing on the shelf: they
/// name nothing of the hero's, or both things have that name and the hero is not named. The gear question asks about it
/// (`PayerGear`, #280).
let stray (world: World) (input: string) (ops: Op list) (op: Op) : PayerGear.Handover option =
    match op with
    | TransferItem(id, Destination target) ->
        match
            world.Items.TryFind id, Denials.holderOf world Set.empty target |> Option.bind world.Characters.TryFind
        with
        | Some({ Holder = HeldBy owner } as item), Some taker when isMember world owner && owner <> taker.Id ->
            let giver = world.Characters[owner]
            let shelf = onShelf world input
            let isNamed = Cues.namesThing input item

            let isLikeShelf =
                shelf |> List.exists (fun (_, good, _) -> Names.nameKey good.Item.Name = Names.nameKey item.Name)

            let goesAstray =
                if isMember world taker.Id then
                    ops |> List.exists (fun op -> Op.payer op = Some owner)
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
                | Some { Holder = HeldBy owner } ->
                    isMember world owner && Denials.holderOf world Set.empty target = Some owner
                | _ -> false
            | _ -> false)

/// The answer without its strays. What a shopkeeper pays for one goes too, when nothing else of a hero's is handed over and they owe the
/// party nothing; true then. What anybody else pays may be a reward.
let without (world: World) (strays: Op list) (ops: Op list) : Op list * bool =
    let kept = ops |> List.filter (fun op -> not (List.contains op strays))

    let isBuyer (_, taker) =
        world.Shops.ContainsKey taker
        && Promises.opened world |> List.forall (fun promise -> promise.From <> taker)

    let isSale =
        TypedDeal.handedOut world strays |> List.exists isBuyer && (TypedDeal.handedOut world kept).IsEmpty

    let left =
        if isSale then
            kept
            |> List.filter (function
                | ChangeGold(who, gold) -> (gold > 0) <> isMember world who
                | _ -> true)
        else
            kept

    left, left.Length < kept.Length

/// A thing of the stock that the answer only makes in the room is still the shop's: it lies on the counter.
let dropShown (world: World) (input: string) (ops: Op list) =
    let shelf = onShelf world input

    ops
    |> List.filter (function
        | CreateItem spec ->
            let (Destination target) = spec.Destination

            (Denials.holderOf world Set.empty target).IsSome
            || (Srd.listed spec.Name).IsNone
            || shelf |> List.forall (fun (_, good, _) -> Names.nameKey good.Item.Name <> Names.nameKey spec.Name)
        | _ -> true)

/// A thing that the answer makes for a hero who pays, and that the one person whom the telling names holds: it is theirs that goes over.
/// Not when the answer moves a thing of that name already.
let theirOwn (world: World) (told: string) (ops: Op list) =
    let sellers =
        Asked.company world
        |> List.filter (fun one -> Cues.namesSomeone one.Name (Id.character one.Id) told)

    let isPaid = ops |> List.exists (Op.payer >> Option.exists (isMember world))

    match sellers with
    | [ seller ] when isPaid ->
        let moved =
            ops
            |> List.choose (function
                | TransferItem(id, _) -> world.Items.TryFind id |> Option.map (_.Name >> Names.nameKey)
                | _ -> None)

        let held =
            World.itemsHeldBy seller.Id world
            |> List.filter (fun item ->
                Lookup.inSight item
                && not item.Kind.IsTreasure
                && not (List.contains (Names.nameKey item.Name) moved))

        ops
        |> List.map (function
            | CreateItem spec as op when TypedDeal.memberAt world spec.Destination |> Option.isSome ->
                held
                |> List.tryFind (fun item ->
                    Names.nameKey item.Name = Names.nameKey spec.Name && item.Quantity = max 1 spec.Quantity)
                |> Option.map (fun item -> TransferItem(item.Id, spec.Destination))
                |> Option.defaultValue op
            | op -> op)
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

/// Paid for and not received: one hero pays, the words name things on one shelf, and nothing comes. It is sure when the coin is just
/// what they cost and the party has none like them, or when a slip (`slips`: the strays and the idle ones) that the words do not
/// name stands in their place. The hero of the slip gets them, else the one who pays. None when it may be for a thing that came lately.
let owed (world: World) (pages: Page list) (input: string) (slips: Op list) (ops: Op list) : Op list option =
    let comes op =
        match op with
        | TransferItem(id, _) ->
            world.Items.TryFind id |> Option.forall (fun item -> not (Rulings.isHeldByParty world item))
        | CreateItem _
        | PayPromise _
        | KeepPromise _
        | PromiseReward _
        | TendWound _
        | CompleteQuest _
        | StartQuest _ -> true
        | ChangeGold(who, gold) -> isMember world who && gold > 0
        | _ -> false

    let charges =
        ops
        |> List.choose (function
            | ChangeGold(who, gold) when gold < 0 && isMember world who -> Some(who, -gold)
            | _ -> None)

    let hasOne () =
        world.Items.Values
        |> Seq.exists (fun item -> Rulings.isHeldByParty world item && Cues.namesThing input item)

    let unnamed =
        slips
        |> List.choose (function
            | TransferItem(id, toward) when not (Cues.namesThing input world.Items[id]) -> Some toward
            | _ -> None)

    match charges, onShelf world input with
    | [ payer, sum ], ((keeper, _, _) :: _ as shelf) when
        world.Combat.IsNone
        && not (ops |> List.exists comes)
        && shelf |> List.forall (fun (one, _, _) -> one = keeper)
        && (not unnamed.IsEmpty
            || (shelf |> List.sumBy (fun (_, good, _) -> good.Asked) = sum && not (hasOne ())))
        && not (cameLately world pages)
        ->
        let toward =
            unnamed
            |> List.tryPick (TypedDeal.memberAt world)
            |> Option.defaultValue payer
            |> Id.character
            |> Destination

        Some(
            ops
            @ (shelf
               |> List.map (fun (_, good, isOwn) ->
                   if isOwn then
                       TransferItem(good.Item.Id, toward)
                   else
                       CreateItem(TypedDeal.asMade good.Lot toward good.Item)))
        )
    | _ -> None

/// The one person who may have a hero's coin when the answer says nobody does: the one whom the words name, else the one whom the telling names.
let taker (world: World) (input: string) (told: string) : Character option =
    let named text =
        Asked.company world
        |> List.filter (fun one -> Cues.namesSomeone one.Name (Id.character one.Id) text)

    match named input with
    | [] -> named told |> List.tryExactlyOne
    | [ one ] -> Some one
    | _ -> None
