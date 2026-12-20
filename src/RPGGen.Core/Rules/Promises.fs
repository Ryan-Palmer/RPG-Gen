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
/// kept. Recorded once, so a lapsed promise stays closed if its item later comes back.
let lapses (world: World) =
    world.Promises
    |> List.filter (fun promise -> promise.Open && lapsed world promise)
    |> List.map (fun promise -> PromiseLapsed promise.Id)

/// The ops of an answer that pay a promise again (#251, docs/design/exploit-hunter.md section 29), by position, each
/// with its reason. `accepted`: the ops the rules accepted, each with its position in the answer and the world it was
/// decided against. For each accepted `PayPromise`, a duplicate is a gain to its receiver, unpaid for, from its
/// promiser or from nothing: coin up for the receiver (unless a member hands goods to someone outside the party in
/// the answer: a sale); an item the promiser holds handed into the receiver's hands or pack (unless a member pays
/// coin in the answer: a purchase); treasure made in the receiver's hands or pack. Never when the receiver won a roll
/// of their own on the page. Every other gain is left to the legality question.
let duplicates (denials: Denials.Denials) (accepted: (int * Op * World) list) =
    let party (world: World) (who: CharacterId) = world.Party |> List.contains who

    let memberAt (world: World) (Destination target) =
        Denials.holderOf world Set.empty target |> Option.filter (party world)

    let payments =
        accepted
        |> List.choose (fun (_, op, world) ->
            match op with
            | PayPromise(id, receiver, _, _) ->
                world.Promises
                |> List.tryFind (fun promise -> promise.Id = id)
                |> Option.map (fun promise -> receiver, promise.From)
            | _ -> None)
        |> List.filter (fun (receiver, _) -> not (denials.WonBy.Contains receiver))

    let paysCoin =
        accepted
        |> List.exists (fun (_, op, world) ->
            match op with
            | ChangeGold(who, cp) -> cp < 0 && party world who
            | _ -> false)

    let sellsGoods =
        accepted
        |> List.exists (fun (_, op, world) ->
            match op with
            | TransferItem(item, Destination target) ->
                (Denials.holderOf world Set.empty (Id.item item) |> Option.exists (party world))
                && (Denials.holderOf world Set.empty target |> Option.exists (party world >> not))
            | _ -> false)

    let again =
        "the PayPromise in this answer already pays this promise to them, so this is the same reward again: put the whole payment in the one PayPromise and nothing beside it"

    let duplicate (world: World) (op: Op) =
        payments
        |> List.exists (fun (receiver, promiser) ->
            match op with
            | ChangeGold(who, cp) -> who = receiver && cp > 0 && not sellsGoods
            | TransferItem(item, destination) ->
                memberAt world destination = Some receiver
                && Denials.holderOf world Set.empty (Id.item item) = Some promiser
                && not paysCoin
            | CreateItem spec ->
                spec.Category = ItemCategory.Treasure && memberAt world spec.Destination = Some receiver
            | _ -> false)

    accepted
    |> List.filter (fun (_, op, world) -> duplicate world op)
    |> List.map (fun (index, _, _) -> index, again)

/// What a treasure item is worth in all: its value (per unit) times its quantity.
let worth (item: Item) =
    match item.Kind with
    | Treasure value -> value * max 1 item.Quantity
    | _ -> 0
