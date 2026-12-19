/// Promises as structure (#245, docs/design/exploit-hunter.md section 14): which open promise an op pays. Decide closes
/// the promise it pays (`PromiseKept`); the legality question does not ask about such a payment.
module RPGGen.Core.Promises

/// The promises not yet paid, oldest first.
let opened (world: World) = world.Promises |> List.filter _.Open

let private party (world: World) id = world.Party |> List.contains id

/// The promiser is here and alive, to pay.
let private here (world: World) (who: CharacterId) =
    world.Characters.TryFind who
    |> Option.exists (fun found -> found.Location = world.PartyLocation && found.Life <> Dead)

let private toMember (world: World) (Destination target) =
    Denials.holderOf world Set.empty target |> Option.exists (party world)

/// What a treasure item is worth in all: its value (per unit) times its quantity.
let worth (item: Item) =
    match item.Kind with
    | Treasure value -> value * max 1 item.Quantity
    | _ -> 0

/// The open promise `op` pays, if any: coin for a member up to what a promise of coin owes, its promiser here; the
/// promised item, handed from the promiser (their hands, or a container they hold) into a member's; or a treasure the
/// promiser holds worth more than nothing and no more than what a promise of coin owes. More pays nothing.
let paid (world: World) (op: Op) : Promise option =
    match op with
    | ChangeGold(who, cp) when cp > 0 && party world who ->
        opened world
        |> List.tryFind (fun promise -> promise.Item.IsNone && cp <= promise.Cp && here world promise.From)
    | TransferItem(item, destination) when toMember world destination ->
        match world.Items.TryFind item with
        | Some found ->
            match Denials.holderOf world Set.empty (Id.item found.Id) with
            | Some holder when here world holder ->
                opened world
                |> List.tryFind (fun promise ->
                    promise.From = holder
                    && (promise.Item = Some item
                        || (promise.Item.IsNone && worth found > 0 && worth found <= promise.Cp)))
            | _ -> None
        | None -> None
    | _ -> None

/// What paying `promise` with `op` records: kept when the promised item is handed over or the coin owed is all paid,
/// otherwise the part paid (a split payment's first half), so the rest stays owed.
let settle (world: World) (promise: Promise) (op: Op) =
    let value =
        match op with
        | ChangeGold(_, cp) -> cp
        | TransferItem(item, _) ->
            world.Items.TryFind item
            |> Option.map worth
            |> Option.filter (fun value -> value > 0)
            |> Option.defaultValue promise.Cp
        | _ -> promise.Cp

    if promise.Item.IsSome || value >= promise.Cp then
        [ PromiseKept promise.Id ]
    else
        [ PromisePaid(promise.Id, value) ]
