// docs/design/event-at-place.md section 7: fresh pages where the party is at the place that a waiting event needs. No model. From the repository root, after dotnet build RPGGen.slnx: dotnet fsi spikes/event-469/pick2.fsx
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

let private used =
    (JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "set.json")))).RootElement.EnumerateArray()
    |> Seq.map (fun card ->
        card.GetProperty("Run").GetString(), card.GetProperty("Scenario").GetString(), card.GetProperty("Seed").GetString())
    |> Set.ofSeq

let private found =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let name = Path.GetFileName folder
          let file = Path.Combine(folder, "pages.jsonl")

          if (name.StartsWith "20261224" || name.StartsWith "20261225") && File.Exists file then
              match Images.readSet file with
              | Error _ -> ()
              | Ok stories ->
                  for scenario, seed, pages in stories do
                      let pages = List.ofSeq pages

                      if not (used.Contains(name, scenario, string seed)) then
                          for page in pages do
                              if page.Number > 0 && page.Round.IsNone then
                                  let held = pages |> List.filter (fun one -> one.Number <= page.Number)
                                  let world = Evolve.ofPages held

                                  match world.Arc, world.Locations.TryFind world.PartyLocation with
                                  | Some arc, Some place when world.Combat.IsNone ->
                                      let needsHere (beat: Beat) =
                                          beat.Needs
                                          |> List.exists (fun key ->
                                              arc.Cast
                                              |> List.exists (fun entry ->
                                                  entry.Key = key
                                                  && match entry.Bound with
                                                     | Some(EntityRef.Location bound, _) -> bound = world.PartyLocation
                                                     | _ -> false))

                                      match
                                          arc.Beats
                                          |> List.tryFind (fun beat ->
                                              beat.Reached.IsNone && beat.Lost.IsNone && needsHere beat)
                                      with
                                      | Some beat ->
                                          {| Run = name
                                             Scenario = scenario
                                             Seed = string seed
                                             Page = page.Number
                                             Place = place.Name
                                             What = beat.What
                                             Others =
                                              [ for KeyValue(id, other) in world.Locations do
                                                    if id <> world.PartyLocation then
                                                        other.Name ] |}
                                      | None -> ()
                                  | _ -> () ]

printfn
    "%d pages; %d different events, %d scenarios"
    found.Length
    (found |> List.distinctBy _.What).Length
    (found |> List.distinctBy _.Scenario).Length

let private rng = Random 4692

// Drawn order: a page of each event first, then more. The run asks down this list until it has made 30 calls.
let private set =
    found
    |> List.map (fun case -> rng.Next(), case)
    |> List.sortBy fst
    |> List.map snd
    |> List.groupBy _.What
    |> List.collect (fun (_, group) -> group |> List.mapi (fun turn case -> turn, case))
    |> List.sortBy fst
    |> List.map snd
    |> List.truncate 300
    |> List.mapi (fun index case ->
        {| Card = index + 1
           Run = case.Run
           Scenario = case.Scenario
           Seed = case.Seed
           Page = case.Page
           Place = case.Place
           What = case.What
           Next =
            if index % 3 = 2 || case.Others.IsEmpty then
                null
            else
                case.Others[rng.Next case.Others.Length] |})

File.WriteAllText(
    Path.Combine(__SOURCE_DIRECTORY__, "set2.json"),
    JsonSerializer.Serialize(set, JsonSerializerOptions(WriteIndented = true))
)

printfn "%d in the drawn list" set.Length
