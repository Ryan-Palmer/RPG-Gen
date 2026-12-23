// #336 offline (no model). If each act's events stood at places the arc already names (not the turning point's), how
// many would the party have come to? A floor: saved stories do not stand those places up, and their players were told
// nothing of them.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/arrival-335/places.fsx <fewest turn pages>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval

let fewest = int fsi.CommandLineArgs[1]

let counts =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file then
              match Images.readSet file with
              | Error _ -> ()
              | Ok found ->
                  for name, _, pages in found do
                      let pages = List.ofSeq pages
                      let turns = pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone) |> List.length
                      let world = Evolve.ofPages pages

                      match world.Arc with
                      | Some arc when turns >= fewest && not (name.StartsWith "foe-") ->
                          let turnPlace =
                              StoryArc.turnOf 1 arc |> Option.bind (StoryArc.placeOf arc) |> Option.map _.Key

                          let places =
                              arc.Cast
                              |> List.filter (fun entry -> entry.Kind.IsCastPlace && Some entry.Key <> turnPlace)

                          let prefixes = [ for count in 1 .. pages.Length -> List.truncate count pages ]

                          let came =
                              places
                              |> List.filter (fun place ->
                                  prefixes
                                  |> List.exists (fun seen -> StoryArc.cameTo seen (Evolve.ofPages seen) 0 (Some place)))

                          yield places.Length, came.Length
                      | _ -> () ]

printfn "%d stories of %d+ turn pages" counts.Length fewest
printfn "  places named besides the turning point's: %.1f a story" (counts |> List.averageBy (fst >> float))
for n in 0..3 do
    let found = counts |> List.filter (fun (_, came) -> if n = 3 then came >= 3 else came = n) |> List.length
    printfn "  came to %s of them: %d" (if n = 3 then "3 or more" else string n) found
