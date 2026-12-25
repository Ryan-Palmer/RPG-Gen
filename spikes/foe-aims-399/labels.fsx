/// #399: which aims fit each foe of the sets, marked by blind readers, and code's rule scored against them (no model).
///   dotnet fsi spikes/foe-aims-399/labels.fsx sheet tune <folder>    -> <folder>/tune.txt for task 4 of reader.md (story text: out of the repo)
///   dotnet fsi spikes/foe-aims-399/labels.fsx kinds tune             -> each item's stat block, temperament and type
#load "items.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let one index (item: Items.Item) =
    let world, foes, pages = Items.start item
    let place = world.Locations[world.PartyLocation].Name
    let ways = Commands.exits world |> List.map _.Label |> String.concat "; "
    let who = foes |> List.map (fun foe -> $"- {foe.Name}: {foe.Concept}") |> List.distinct |> String.concat "\n"

    let wants =
        AskPerson.aim world foes.Head.Id
        |> Option.map (fun wants -> $"\nWhat they want in the story: {wants}")
        |> Option.defaultValue ""

    $"===== {index + 1} =====\nTHE PAGE BEFORE THE FIGHT:\n{(List.last pages).Narration}\n\nTHE PLACE: {place}\nWays out of it: {ways}\n\nTHE ENEMY:\n{who}{wants}\n"

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "sheet"; set; folder ] ->
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, set + ".txt"), Items.load set |> List.mapi one |> String.concat "\n")
| [ "kinds"; set ] ->
    for index, item in Items.load set |> List.indexed do
        let _, foes, _ = Items.start item
        let block = foes.Head.StatBlock
        printfn "%d\t%s\t%A\ttalks %b\t%s" (index + 1) item.Kind (Srd.temperament block) (Srd.talks block) (foes |> List.map _.Name |> String.concat ", ")
| other -> failwithf "unknown: %A" other
