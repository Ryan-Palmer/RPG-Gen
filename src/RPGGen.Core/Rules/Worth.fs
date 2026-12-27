/// What a thing is worth in gold.
module RPGGen.Core.Worth

/// What a treasure is worth, the whole stack of it.
let treasure (item: Item) =
    match item.Kind with
    | Treasure worth -> worth
    | _ -> 0

/// What a thing costs to buy, all its pieces together; None for anything the table does not list.
let toBuy (item: Item) =
    match item.Kind with
    | Weapon key
    | Armor key -> Srd.listedKey key
    | _ -> Srd.listed item.Name
    |> Option.map (Srd.buyPrice item.Quantity)
