/// Lookups and checks shared by the rules modules: find a thing by id, collect every broken rule.
module RPGGen.Core.Lookup

open FsToolkit.ErrorHandling

type Checked<'a> = Validation<'a, string>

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

let require (rules: (bool * string) list) : Checked<unit> =
    match rules |> List.filter (fst >> not) |> List.map snd with
    | [] -> Ok()
    | errors -> Error errors
