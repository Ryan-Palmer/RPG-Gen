// Every "no item made this page reaches their hands" on the saved pages of a set of folders, by the refusal it stands on
// and whether that hero won a roll (docs/design/only-magic.md). No model.
//   dotnet fsi spikes/only-magic/hands.fsx <folder of stories> ...
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let folders =
    [ for root in fsi.CommandLineArgs[1..] do
          for file in Directory.EnumerateFiles(root, "pages.jsonl", SearchOption.AllDirectories) do
              let folder = Path.GetDirectoryName file

              if File.Exists(Path.Combine(folder, "story.json")) then
                  yield folder ]

let found =
    [ for folder in folders do
          match Store.load (Store.StoriesRoot(Path.GetDirectoryName folder)) (Path.GetFileName folder) with
          | Ok story ->
              for page in story.Pages do
                  for rejection in page.Rejected do
                      for error in rejection.Errors do
                          let said =
                              Regex.Match(error, @"^(.*)'s act was refused on this page \((.*)\): no item made")

                          if said.Success then
                              let world = Evolve.ofPages (story.Pages |> List.takeWhile (fun other -> other.Number <= page.Number))

                              let hero =
                                  world.Characters
                                  |> Map.tryFindKey (fun _ character -> character.Name = said.Groups[1].Value)

                              let won =
                                  page.Rolls
                                  |> List.exists (function
                                      | Checked(who, _, _, _, success) -> Some who = hero && success
                                      | Attacked(who, _, _, _, _, hit, _, _) -> Some who = hero && hit
                                      | _ -> false)

                              yield (page.Input, page.Narration), (said.Groups[2].Value, won)
          | Error _ -> () ]
    |> List.distinctBy fst
    |> List.map snd

printfn "stories %d, items barred %d" folders.Length found.Length

for (reason, won), group in found |> List.countBy id |> List.map (fun (key, count) -> key, count) do
    printfn "%d | hero won %b | %s" group won reason
