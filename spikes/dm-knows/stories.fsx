// The frozen stories of `ask-labelled --set sheets`: copies of three of the ask set's stories in which the heroes have spent some
// of what they had, by events added to the last page. Run once; the stories are frozen since. No model.
#I "../../src/RPGGen.Eval/bin/Debug/net11.0"
#r "FSharp.SystemTextJson.dll"
#r "FsToolkit.ErrorHandling.dll"
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let hero (world: World) name =
    (World.heroes world |> List.find (fun hero -> hero.Name = name)).Id

let make (from: string) (id: string) (spent: World -> Event list) =
    let source, folder = $"evals/ask/{from}", $"evals/ask/{id}"

    let pages =
        File.ReadAllLines $"{source}/pages.jsonl"
        |> Array.filter ((<>) "")
        |> Array.map (Json.deserialize<Page> >> Result.defaultWith failwith)
        |> Array.toList

    let last = List.last pages
    let changed = { last with Events = last.Events @ spent (Evolve.ofPages pages) }
    let pages = List.truncate (pages.Length - 1) pages @ [ changed ]
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText($"{folder}/pages.jsonl", (pages |> List.map Json.serialize |> String.concat "\n") + "\n")
    File.WriteAllText($"{folder}/story.json", File.ReadAllText($"{source}/story.json").Replace($"\"{from}\"", $"\"{id}\""))
    let world = Evolve.ofPages pages
    printfn "%s: page %d, problems %A" id (pages.Length - 1) (Invariants.check world world)

make "bell-canals-s1" "sheet-bell" (fun world ->
    let ysolde, fenn = hero world "Ysolde", hero world "Fenn"

    [ ResourceSet(ysolde, "spell-slots-1", 1)
      HitDiceSet(ysolde, 0)
      ResourceSet(fenn, "spell-slots-1", 0)
      ResourceSet(fenn, "arcane-recovery", 0) ])

make "greyhollow-descent-s1" "sheet-greyhollow" (fun world ->
    let hilde, pip = hero world "Hilde", hero world "Pip"

    [ ResourceSet(hilde, "lay-on-hands", 2)
      ResourceSet(hilde, "spell-slots-1", 0)
      ResourceSet(pip, "favored-enemy", 1)
      ResourceSet(pip, "spell-slots-1", 1)
      ExhaustionSet(pip, 2) ])

make "salt-and-shadow" "sheet-salt" (fun world ->
    [ ResourceSet(hero world "Kaelen", "spell-slots-1", 1)
      ResourceSet(hero world "Thorne", "rage", 1)
      HitDiceSet(hero world "Thorne", 0) ])
