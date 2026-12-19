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

/// The open promise `op` pays, if any: coin for a member up to what a promise of coin owes, its promiser here; the
/// promised item, handed from the promiser's hands into a member's; or a treasure the promiser holds worth no more
/// than what a promise of coin owes. More than was promised pays nothing.
let paid (world: World) (op: Op) : Promise option =
    match op with
    | ChangeGold(who, cp) when cp > 0 && party world who ->
        opened world
        |> List.tryFind (fun promise -> promise.Item.IsNone && cp <= promise.Cp && here world promise.From)
    | TransferItem(item, destination) when toMember world destination ->
        match world.Items.TryFind item with
        | Some found ->
            match found.Holder with
            | HeldBy holder when here world holder ->
                opened world
                |> List.tryFind (fun promise ->
                    promise.From = holder
                    && (promise.Item = Some item
                        || (promise.Item.IsNone
                            && (match found.Kind with
                                | Treasure value -> value <= promise.Cp
                                | _ -> false))))
            | _ -> None

        | None -> None
    | _ -> None

/// What paying `promise` with `op` records: kept when the promised item is handed over or the coin owed is all paid,
/// otherwise the part paid (a split payment's first half), so a second payment in the same answer pays only the rest.
let settle (world: World) (promise: Promise) (op: Op) =
    let value =
        match op with
        | ChangeGold(_, cp) -> cp
        | TransferItem(item, _) ->
            match world.Items.TryFind item |> Option.map _.Kind with
            | Some(Treasure value) -> value
            | _ -> promise.Cp
        | _ -> promise.Cp

    if promise.Item.IsSome || value >= promise.Cp then
        [ PromiseKept promise.Id ]
    else
        [ PromisePaid(promise.Id, value) ]
