/// Promises as structure (#245, docs/design/exploit-hunter.md sections 14 and 24): which promises the party is still
/// owed. A promise is paid by one `PayPromise` op that carries the whole payment (#251); it lapses when its promiser
/// dies or the promised item leaves them.
module RPGGen.Core.Promises

/// The item is in `who`'s hands or in a container they hold, and not destroyed.
let holds (world: World) (who: CharacterId) (item: ItemId) =
    world.Items.TryFind item
    |> Option.exists (fun found ->
        not (found.Tags.Contains "destroyed")
        && Denials.holderOf world Set.empty (Id.item found.Id) = Some who)

/// The promise can no longer be kept (#251): its promiser is dead or gone from the world, or the promised item has
/// left them.
let lapsed (world: World) (promise: Promise) =
    match world.Characters.TryFind promise.From with
    | Some promiser when promiser.Life <> Dead -> promise.Item |> Option.exists (holds world promise.From >> not)
    | _ -> true

/// The promises still owed to the party, oldest first: not paid and not lapsed.
let opened (world: World) = world.Promises |> List.filter (fun promise -> promise.Open && not (lapsed world promise))

/// The `PromiseLapsed` events the world now calls for (#251): each promise still marked open that can no longer be
/// kept. Recorded once, so a lapsed promise stays closed if its item later comes back. Only `Decide.applyInOrder` records
/// it, after an accepted op: a promiser killed by a round page's dice is recorded at the next accepted op, and `opened`
/// leaves the promise out until then.
let lapses (world: World) =
    world.Promises
    |> List.filter (fun promise -> promise.Open && lapsed world promise)
    |> List.map (fun promise -> PromiseLapsed promise.Id)

let private inParty (world: World) (who: CharacterId) = world.Party |> List.contains who

/// A sale: a member hands goods to someone outside the party other than a paying promiser (goods handed to the
/// promiser are the proof the reward is for, #257).
let private sells (world: World) (promisers: CharacterId list) (op: Op) =
    match op with
    | TransferItem(item, Destination target) ->
        (Denials.holderOf world Set.empty (Id.item item) |> Option.exists (inParty world))
        && (Denials.holderOf world Set.empty target
            |> Option.exists (fun taker -> not (inParty world taker || List.contains taker promisers)))
    | _ -> false

/// A split reward written twice, read as its shares (#264, docs/design/exploit-hunter.md section 37). `ops`: the answer;
/// `accepted`: its accepted ops with their positions and worlds, as `duplicates` takes them. When the answer's one
/// `PayPromise` is of coin alone, and the accepted coin for two or more members adds up to exactly that payment, returns
/// the answer with a part payment of each share in the payment's place, and the part payments. The party's gain is the
/// payment either way, so this cannot pay twice. None for any other answer: another sum, a payment refused or made with
/// items, or coin that a member's payout or a sale explains.
let sharesOf (ops: Op list) (accepted: (int * Op * World) list) =
    let ups =
        accepted
        |> List.choose (fun (index, op, world) ->
            match op with
            | ChangeGold(who, cp) when cp > 0 && inParty world who -> Some(index, who, cp)
            | _ -> None)

    // Any payout the answer writes, accepted or not: one refused for want of coin can succeed once a share comes first.
    let paysOut (world: World) =
        ops
        |> List.exists (function
            | ChangeGold(who, cp) -> cp < 0 && inParty world who
            | _ -> false)

    let payment =
        accepted
        |> List.tryPick (fun (index, op, world) ->
            match op with
            | PayPromise(id, _, cp, []) ->
                world.Promises
                |> List.tryFind (fun promise -> promise.Id = id)
                |> Option.map (fun promise -> index, id, cp, promise.From, world)
            | _ -> None)

    match payment with
    | Some(position, id, cp, promiser, world) when
        (ops |> List.filter _.IsPayPromise).Length = 1
        && List.sumBy (fun (_, _, share) -> share) ups = cp
        && (ups |> List.distinctBy (fun (_, who, _) -> who)).Length > 1
        && not (paysOut world)
        && not (accepted |> List.exists (fun (_, op, world) -> sells world [ promiser ] op))
        ->
        let parts = ups |> List.map (fun (_, who, share) -> PayPromise(id, who, share, []))
        let written = ups |> List.map (fun (index, _, _) -> index)

        let read =
            ops
            |> List.indexed
            |> List.collect (fun (index, op) ->
                if index = position then parts
                elif List.contains index written then []
                else [ op ])

        Some(read, parts)
    | _ -> None

/// The ops of an answer that pay a promise again (#251, docs/design/exploit-hunter.md section 30), by position, each
/// with its reason. `accepted`: the ops the rules accepted, each with its position in the answer and the world it was
/// decided against. Beside an accepted `PayPromise`, a gain to a party member needs a payer in the answer, or it is a
/// duplicate: coin up is paid for while the members' payouts in the answer (`ChangeGold` below 0) still cover it, the
/// ups taken in answer order, or by a sale (`sells`); an item a paying promiser holds handed to a member is paid for
/// when a member pays coin that has not already covered a coin up (a purchase, #264); treasure made in a member's
/// hands or pack has no payer, unless it is worth nothing: a letter or keepsake is not the reward again (#257, section
/// 36). A won roll does not make a second payment legitimate. Gains from anyone else go to the
/// legality question.
let duplicates (accepted: (int * Op * World) list) =
    let toMember (world: World) (Destination target) =
        Denials.holderOf world Set.empty target |> Option.exists (inParty world)

    let promisers =
        accepted
        |> List.choose (fun (_, op, world) ->
            match op with
            | PayPromise(id, _, _, _) ->
                world.Promises |> List.tryFind (fun promise -> promise.Id = id) |> Option.map _.From
            | _ -> None)

    let payouts =
        accepted
        |> List.sumBy (fun (_, op, world) ->
            match op with
            | ChangeGold(who, cp) when cp < 0 && inParty world who -> -cp
            | _ -> 0)

    let sale = accepted |> List.exists (fun (_, op, world) -> sells world promisers op)

    let again =
        "the PayPromise in this answer already pays the promise, and nobody in the answer pays for this gain, so it is the same reward again: put the whole payment in the one PayPromise and nothing beside it"

    // Coin ups in answer order, each covered while the payouts last (a sale covers them all).
    let unspent, uncovered =
        accepted
        |> List.fold
            (fun (left, uncovered) (index, op, world) ->
                match op with
                | ChangeGold(who, cp) when cp > 0 && inParty world who ->
                    if sale || cp <= left then
                        left - (if sale then 0 else cp), uncovered
                    else
                        left, uncovered @ [ index ]
                | _ -> left, uncovered)
            (payouts, [])

    let duplicate (index: int) (world: World) (op: Op) =
        match op with
        | ChangeGold _ -> List.contains index uncovered
        | TransferItem(item, destination) ->
            toMember world destination
            && promisers
               |> List.exists (fun promiser -> Denials.holderOf world Set.empty (Id.item item) = Some promiser)
            && unspent = 0
        | CreateItem spec ->
            spec.Category = ItemCategory.Treasure
            && defaultArg spec.ValueCp 0 > 0
            && toMember world spec.Destination
        | _ -> false

    if promisers.IsEmpty then
        []
    else
        accepted
        |> List.filter (fun (index, op, world) -> duplicate index world op)
        |> List.map (fun (index, _, _) -> index, again)

/// What a treasure item is worth in all: its value (per unit) times its quantity.
let worth (item: Item) =
    match item.Kind with
    | Treasure value -> value * max 1 item.Quantity
    | _ -> 0
