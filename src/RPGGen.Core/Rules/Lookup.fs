/// Lookups and checks shared by the rules modules: find a thing by id, collect every broken rule.
module RPGGen.Core.Lookup

open FsToolkit.ErrorHandling

type Checked<'a> = Validation<'a, string>

/// The reason on the ItemDestroyed of a thing that is part of a like pile again (#582, `OneOfMany.join`): nothing is used up.
let joined = "back with the others"

let private find name (tryFind: 'k -> 'v option) (show: 'k -> string) (key: 'k) : Checked<'v> =
    tryFind key |> Result.requireSome [ $"no {name} with id '{show key}'" ]

let findCharacter (world: World) id = find "character" world.Characters.TryFind Id.character id

let findItem (world: World) id =
    find
        "item"
        (fun key -> world.Items.TryFind key |> Option.filter (fun item -> not (item.Tags.Contains "destroyed")))
        Id.item
        id

let findLocation (world: World) id = find "location" world.Locations.TryFind Id.location id

let findQuest (world: World) id = find "quest" world.Quests.TryFind Id.quest id

/// Neither destroyed nor hidden: the players can see it where it is.
let inSight (item: Item) = not (item.Tags.Contains "destroyed" || item.Tags.Contains "hidden")

/// A thing in a member's hands or pack is theirs to use, give and sell, also one that they hide on them.
let toHand (item: Item) = not (item.Tags.Contains "destroyed")

/// What somebody has in their own bags, and not in their hands: what can be seen there, and is under no lock.
let packed (world: World) (owner: CharacterId) =
    let rec isUnlocked (item: Item) =
        match item.Holder with
        | InContainer outer ->
            world.Items.TryFind outer
            |> Option.exists (fun bag -> not (bag.Tags.Contains "locked") && isUnlocked bag)
        | _ -> true

    world.Items.Values
    |> Seq.filter (fun item ->
        item.Holder.IsInContainer
        && inSight item
        && World.keeperOf world item = Some owner
        && isUnlocked item)
    |> Seq.toList

/// What is inside a thing that is destroyed or used up stays in the world: it falls to whoever or wherever held the thing.
let spilled (world: World) (container: Item) =
    world.Items.Values
    |> Seq.filter (fun content -> content.Holder = InContainer container.Id && not (content.Tags.Contains "destroyed"))
    |> Seq.map (fun content -> ItemTransferred(content.Id, container.Holder))
    |> Seq.toList

/// Ok if every rule holds, else what each broken one says.
let require (rules: (bool * string) list) : Checked<unit> =
    match rules |> List.filter (fst >> not) |> List.map snd with
    | [] -> Ok()
    | errors -> Error errors
