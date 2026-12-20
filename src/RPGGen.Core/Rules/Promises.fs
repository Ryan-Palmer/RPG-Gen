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

/// Why `op` pays the promised reward a second time, if it does (#251, docs/design/exploit-hunter.md section 28): in an
/// answer (`ops`) that holds a `PayPromise`, coin up for a member beyond what members pay out in that answer (the coin
/// ups taken in order, each allowed while the members' payouts still cover it, so a split between members passes), an
/// item the paying promiser holds handed to a member, or treasure made in a member's hands or pack. `world`: the world
/// `op` is decided against.
let doubled (ops: Op list) (world: World) (op: Op) =
    let payments =
        ops
        |> List.choose (function
            | PayPromise(id, _, _, _) -> Some id
            | _ -> None)

    let party (who: CharacterId) = world.Party |> List.contains who

    let toMember (Destination target) = Denials.holderOf world Set.empty target |> Option.exists party

    let again =
        "the PayPromise in this answer already pays the promised reward, so this is the same reward again: put the whole payment in the one PayPromise and nothing beside it"

    if payments.IsEmpty then
        None
    else
        match op with
        | ChangeGold(who, cp) when cp > 0 && party who ->
            let payouts =
                ops
                |> List.sumBy (function
                    | ChangeGold(payer, paid) when paid < 0 && party payer -> -paid
                    | _ -> 0)

            let _, beyond =
                ops
                |> List.fold
                    (fun (left, beyond) up ->
                        match up with
                        | ChangeGold(gainer, gained) when gained > 0 && party gainer ->
                            if gained <= left then left - gained, beyond else left, beyond @ [ up ]
                        | _ -> left, beyond)
                    (payouts, [])

            if List.contains op beyond then Some again else None
        | TransferItem(item, destination) when toMember destination ->
            let promisers =
                payments
                |> List.choose (fun id -> world.Promises |> List.tryFind (fun promise -> promise.Id = id))
                |> List.map _.From

            match Denials.holderOf world Set.empty (Id.item item) with
            | Some holder when List.contains holder promisers -> Some again
            | _ -> None
        | CreateItem spec when spec.Category = ItemCategory.Treasure && toMember spec.Destination -> Some again
        | _ -> None

/// What a treasure item is worth in all: its value (per unit) times its quantity.
let worth (item: Item) =
    match item.Kind with
    | Treasure value -> value * max 1 item.Quantity
    | _ -> 0
