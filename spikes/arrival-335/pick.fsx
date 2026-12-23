// #335 offline (no model). Freezes the openings for the whole-story eval: page 0 of saved stories whose act 1 turning
// point has a place that is not where the story starts. Two or three a story opening, in an order fixed by the seed.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/arrival-335/pick.fsx spikes/arrival-335/set.json
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let found =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file && folder.Contains "202612" then
              match Images.readSet file with
              | Error _ -> ()
              | Ok stories ->
                  for name, seed, pages in stories do
                      let opening = Seq.head pages
                      let world = Evolve.fold Evolve.empty opening.Events

                      match world.Arc with
                      | Some arc when name.EndsWith "-long" || name.EndsWith "-cooperative" ->
                          let turn = arc.Beats |> List.tryFind (fun beat -> beat.Turn && beat.Act = 1)

                          match turn |> Option.bind (StoryArc.placeOf arc) with
                          | Some place when
                              opening.Number = 0
                              && not (String.Equals(place.Name, world.Locations[world.PartyLocation].Name, StringComparison.OrdinalIgnoreCase))
                              && not (turn.Value.What.Contains "[")
                              && not (place.Name.Contains "[")
                              ->
                              yield
                                  {| Run = Path.GetFileName folder
                                     Scenario = name
                                     Seed = seed
                                     Place = place.Name
                                     Event = turn.Value.What |}
                          | _ -> ()
                      | _ -> () ]

let random = Random 335

let chosen =
    found
    |> List.sortBy (fun _ -> random.Next())
    |> List.distinctBy _.Event
    |> List.groupBy (fun one -> one.Scenario.Split('-')[0])
    |> List.sortBy fst
    |> List.mapi (fun index (_, stories) -> stories |> List.truncate (if index = 0 then 3 else 2))
    |> List.concat

File.WriteAllText(fsi.CommandLineArgs[1], JsonSerializer.Serialize(chosen, JsonSerializerOptions(WriteIndented = true)))
printfn "%d of %d" chosen.Length found.Length
chosen |> List.iter (fun one -> printfn "%s %d | %s | %s" one.Scenario one.Seed one.Place one.Event)
