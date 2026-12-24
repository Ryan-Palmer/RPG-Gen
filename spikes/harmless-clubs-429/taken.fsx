// #429, no model: how often a page moved the made club off a living harmless commoner (a search, a theft, a gift).
//   bash build.sh <build> taken.fsx <runs>
#load "people.fsx"

open System.IO
open RPGGen.Core

let runs = Array.last fsi.CommandLineArgs

let moved =
    [ for folder in Directory.GetDirectories runs do
          for story in People.readRun runs (Path.GetFileName folder) do
              let step (world: World, found) (page: Page) =
                  let clubs =
                      People.harmless world
                      |> List.collect (fun person -> World.itemsHeldBy person.Id world |> List.filter _.Kind.IsWeapon |> List.map _.Id)

                  let taken =
                      page.Events
                      |> List.choose (function
                          | ItemTransferred(id, _) when List.contains id clubs -> Some(Path.GetFileName folder, story.Scenario, story.Seed, page.Number)
                          | _ -> None)

                  Evolve.fold world (Evolve.pageEvents page), found @ taken

              yield! story.Pages |> List.fold step (Evolve.empty, []) |> snd ]

printfn "%d transfers" moved.Length
moved |> List.truncate 15 |> List.iter (printfn "%A")
