/// #432, no model: the facts, lore and quests that the players'-view prompts leave out for a name in them (PlayersView.namesHidden),
/// page by page, by the build whose DLLs refs.fsx names. Run once on each build and compare the two files.
///   dotnet fsi spikes/secret-names-432/lines.fsx <out.tsv>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let linesOf (world: World) =
    [ yield! world.Facts |> Map.toList |> List.map (fun (key, value) -> $"{key} {value}")
      yield! world.Lore
      for quest in world.Quests.Values do
          String.concat " " (quest.Title :: quest.Goal :: quest.Notes) ]

let out =
    [ for path in Directory.GetDirectories @"I:\Repos\RPGGen\evals\runs" |> Array.map (fun folder -> Path.Combine(folder, "pages.jsonl")) |> Array.filter File.Exists do
          match Images.readSet path with
          | Error _ -> ()
          | Ok stories ->
              for scenario, seed, pages in stories do
                  for count in 1 .. pages.Length do
                      let before = List.truncate count pages
                      match (try Some(Evolve.ofPages before) with _ -> None) with
                      | None -> ()
                      | Some world ->
                          let seen = PlayersView.seen before "" world
                          for line in linesOf world |> List.filter (PlayersView.namesHidden seen) do
                              let run = Path.GetFileName(Path.GetDirectoryName path)
                              let text = line.Replace("\n", " ").Replace("\t", " ")
                              $"{run}/{scenario}-s{seed}:{count - 1}\t{text}" ]

File.WriteAllLines(fsi.CommandLineArgs[1], out)
printfn "%d lines left out" out.Length
