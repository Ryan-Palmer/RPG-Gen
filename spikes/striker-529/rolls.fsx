// #529, no model: attack rolls by anybody but the party on pages that are no round of a fight, landed or not.
// Usage, after a build: dotnet fsi rolls.fsx <runs folder> <copy of stories>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs

let stories =
    [ for run in Directory.GetDirectories args[1] |> Array.sort do
          let path = Path.Combine(run, "pages.jsonl")

          if File.Exists path then
              match Images.readSet path with
              | Error _ -> ()
              | Ok stories ->
                  for story, seed, pages in stories do
                      string (Path.GetFileName run), $"{story}/{seed}", pages
      for story in Directory.GetDirectories args[2] do
          match Store.load (Store.StoriesRoot args[2]) (string (Path.GetFileName story)) with
          | Ok loaded -> "PLAY", "", loaded.Pages
          | Error _ -> () ]

let rolls =
    [ for run, story, pages in stories do
          let pages = List.toArray pages

          for index in 1 .. pages.Length - 1 do
              let page = pages[index]
              let strikers = page.Rolls |> List.choose (function Attacked(attacker, _, _, _, _, _, _, _) -> Some attacker | _ -> None)

              if page.Round.IsNone && not strikers.IsEmpty then
                  let world = Evolve.ofPages (Array.toList pages[.. index - 1])

                  if world.Combat.IsNone then
                      for striker in strikers do
                          run, story, page.Number, striker, List.contains striker world.Party ]

let others = rolls |> List.filter (fun (_, _, _, _, party) -> not party)
printfn "%d stories, %d attack rolls outside a fight, %d by somebody not in the party" stories.Length rolls.Length others.Length

for run, story, number, striker, _ in others do
    printfn "%s %s p%d %A" run (if run = "PLAY" then "" else story) number striker
