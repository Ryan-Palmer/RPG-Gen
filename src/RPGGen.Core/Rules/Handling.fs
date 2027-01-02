/// What the party does with its own things between pages (#652): put on or put away, hand over, lay down. By code and at once,
/// kept beside the last page like a deal at a counter (`CounterEntry`), so a torn-out page takes it along. Not in a fight,
/// where it costs a part of a turn.
module RPGGen.Core.Handling

open FsToolkit.ErrorHandling

type Handling =
    | Equip
    | PutAway
    | Give of toward: CharacterId
    | Drop

let private inFight = "Not in a fight: say it in the quill, as a part of somebody's turn."

/// What must be put away for this: no hand holds two things, save for two light weapons.
let private handsFull (world: World) (holder: Character) (item: Item) =
    let has (property: string) (key: string) =
        Srd.tryWeapon key |> Option.exists (_.Properties >> List.contains property)

    Sheet.equippedItems world holder
    |> List.filter (fun other ->
        match item.Kind, other.Kind with
        | Weapon key, Weapon old -> not (has "light" key && has "light" old)
        | Weapon key, Armor "shield" -> has "two-handed" key
        | Armor "shield", Weapon old -> has "two-handed" old
        | _ -> false)

let private ops (world: World) (holder: Character) (item: Item) handling : Result<Op list, string> =
    let isWorn = holder.Equipped.Contains item.Id

    let move toward = TransferItem(item.Id, Destination toward)

    match handling with
    | Equip ->
        // Out of its pack first.
        let out = if item.Holder = HeldBy holder.Id then [] else [ move (Id.character holder.Id) ]

        Ok(
            out
            @ (handsFull world holder item |> List.map (fun other -> Unequip(holder.Id, other.Id)))
            @ [ Op.Equip(holder.Id, item.Id) ]
        )
    | PutAway -> Ok [ Unequip(holder.Id, item.Id) ]
    | Give _ when isWorn -> Error $"{holder.Name} must put the {item.Name} away first."
    | Give toward when toward = holder.Id -> Error $"{holder.Name} has it already."
    | Give toward ->
        match Trade.party world |> List.tryFind (fun one -> one.Id = toward) with
        | None -> Error "Only somebody in the party can be given it here."
        | Some receiver when not receiver.Life.IsAlive -> Error $"{receiver.Name} can take nothing now."
        | Some receiver when World.isAnimal receiver ->
            Error $"{receiver.Name} is an animal, and carries nothing for you."
        | Some receiver -> Ok [ move (Id.character receiver.Id) ]
    | Drop ->
        match Trade.owner world item.Id with
        | Some companion -> Error $"It is {companion.Name}'s own."
        | None -> Ok [ move (Id.location holder.Location) ]

/// `pieces` of a stack move (#677): they join the same thing where they go, else they are a stack of their own there.
let private part (world: World) (item: Item) (pieces: int) (toward: Holder) =
    let isSame (other: Item) =
        other.Id <> item.Id
        && other.Holder = toward
        && (other.Name, other.Kind, other.Tags) = (item.Name, item.Kind, item.Tags)
        && Lookup.inSight other
        && (Trade.owner world other.Id).IsNone

    let there =
        match world.Items.Values |> Seq.tryFind isSame with
        | Some other -> QuantitySet(other.Id, other.Quantity + pieces)
        | None ->
            ItemCreated
                { item with
                    Id = ItemId(Slug.unique (World.idTaken world) (Slug.ofName item.Name))
                    Holder = toward
                    Quantity = pieces }

    [ QuantitySet(item.Id, item.Quantity - pieces); there ]

/// The entry for one handling of a thing that somebody in the party carries, or why it cannot be. `pieces`: how many of a stack
/// are given or dropped; the whole of it when None.
let handle (world: World) (itemId: ItemId) (pieces: int option) (handling: Handling) : Result<CounterEntry, string> =
    result {
        do! world.Combat.IsSome |> Result.requireFalse inFight

        let! item =
            world.Items.TryFind itemId
            |> Option.filter Lookup.inSight
            |> Result.requireSome "It is not there any more."

        let! holder =
            Trade.party world
            |> List.tryFind (fun one -> World.keeperOf world item = Some one.Id)
            |> Result.requireSome "Nobody in the party has it."

        do! holder.Life.IsAlive |> Result.requireTrue $"{holder.Name} can do nothing now."
        let! ops = ops world holder item handling
        let applied = Decide.applyInOrder (Decide.unchecked (Rng.seeded 0UL)) world ops

        do!
            match applied.Rejected with
            | [] -> Ok()
            | rejected -> rejected |> List.collect _.Errors |> String.concat " " |> Error

        do!
            pieces
            |> Option.forall (fun count -> count >= 1 && count <= item.Quantity)
            |> Result.requireTrue $"{holder.Name} has {item.Quantity} of them."

        let events =
            match handling, pieces with
            | Give toward, Some count when count < item.Quantity -> part world item count (HeldBy toward)
            | Drop, Some count when count < item.Quantity -> part world item count (InLocation holder.Location)
            | _ -> applied.Events

        return
            { Trader = holder.Id
              Line = None
              Roll = None
              TakesBack = false
              Events = events }
    }
