// #337 offline (no model). Freezes the seen and the blind openings for the belief runs: page 0 of saved stories whose act 1
// is detailed and whose turning point has a place that is not where the story starts. None of #336's set. Every opening
// has another turning point; the blind ones come from other runs than the seen ones.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/belief-337/pick.fsx
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let folder = __SOURCE_DIRECTORY__

let events (file: string) =
    use read = JsonDocument.Parse(File.ReadAllText file)
    [ for one in read.RootElement.EnumerateArray() -> one.GetProperty("Event").GetString() ]

let used = events (Path.Combine(folder, "../events-336/set.json"))

let found =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let file = Path.Combine(run, "pages.jsonl")

          if File.Exists file && run.Contains "202612" then
              match Images.readSet file with
              | Error _ -> ()
              | Ok stories ->
                  for name, seed, pages in stories do
                      match Seq.tryHead pages with
                      | Some opening when opening.Number = 0 ->
                          let world = Evolve.fold Evolve.empty opening.Events

                          match world.Arc with
                          | Some arc when arc.Acts.Head.Detailed ->
                              match StoryArc.turnOf 1 arc |> Option.map (fun turn -> turn, StoryArc.placeOf arc turn) with
                              | Some(turn, Some place) when
                                  not (String.Equals(place.Name, world.Locations[world.PartyLocation].Name, StringComparison.OrdinalIgnoreCase))
                                  && not (turn.What.Contains "[" || place.Name.Contains "[")
                                  && not (List.contains turn.What used)
                                  ->
                                  {| Run = Path.GetFileName run
                                     Scenario = name
                                     Seed = seed
                                     Place = place.Name
                                     Event = turn.What |}
                              | _ -> ()
                          | _ -> ()
                      | _ -> () ]

let random = Random 337
let shuffled = found |> List.sortBy (fun _ -> random.Next()) |> List.distinctBy _.Event

// The worlds in turn, so that no one of them fills a set.
let turns =
    shuffled
    |> List.groupBy (fun one -> one.Scenario.Split('-')[0])
    |> List.collect (snd >> List.indexed)
    |> List.sortBy fst
    |> List.map snd

let seen = turns |> List.truncate 6
let runs = seen |> List.map _.Run |> Set.ofList
let blind = turns |> List.filter (fun one -> not (runs.Contains one.Run)) |> List.truncate 10

for name, chosen in [ "seen", seen; "blind", blind ] do
    File.WriteAllText(
        Path.Combine(folder, $"{name}.json"),
        JsonSerializer.Serialize(chosen, JsonSerializerOptions(WriteIndented = true))
    )

printfn "%d saved, %d different; blind %d of %d worlds" found.Length shuffled.Length blind.Length (blind |> List.distinctBy (fun one -> one.Scenario.Split('-')[0]) |> List.length)
