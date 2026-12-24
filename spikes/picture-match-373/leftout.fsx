// Shot lines that name one hero and leave another out (#375), over saved runs. `leftout.fsx <pages.jsonl>...`. No model.
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let mutable total = 0

for file in fsi.CommandLineArgs |> Array.skip 1 do
    for scenario, seed, pages in Images.readSet file |> Result.defaultWith failwith do
        for page in pages do
            match page.Shot with
            | None -> ()
            | Some shot ->
                total <- total + 1
                let world = Illustrate.worldAt pages page.Number

                let party =
                    world.Party
                    |> List.choose (fun id -> World.tryCharacter id world)
                    |> List.filter (fun hero -> hero.Life = Alive)

                let named, left =
                    party
                    |> List.partition (fun hero ->
                        hero.Name.Split ' ' |> Array.exists (fun word -> shot.Shot.Contains word))

                if not named.IsEmpty && not left.IsEmpty then
                    let names (people: Character list) = people |> List.map _.Name |> String.concat ", "
                    printfn "%s-%d p%d [out: %s] %s" scenario seed page.Number (names left) shot.Shot

printfn "of %d shots" total
