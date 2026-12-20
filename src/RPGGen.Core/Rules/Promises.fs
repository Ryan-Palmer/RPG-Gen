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

/// What a treasure item is worth in all: its value (per unit) times its quantity.
let worth (item: Item) =
    match item.Kind with
    | Treasure value -> value * max 1 item.Quantity
    | _ -> 0
