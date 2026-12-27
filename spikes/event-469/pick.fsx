// docs/design/event-at-place.md, the probe: 30 saved move pages, each with a planned event that names the place the
// party came to. No model. From the repository root, after dotnet build RPGGen.slnx: dotnet fsi spikes/event-469/pick.fsx
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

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

                      for page in pages do
                          let moved =
                              page.Events
                              |> List.tryPick (fun event ->
                                  match event with
                                  | PartyMoved(destination, _) -> Some destination
                                  | _ -> None)

                          match moved with
                          | Some destination when page.Number > 0 && page.Round.IsNone ->
                              let world = Evolve.ofPages (pages |> List.filter (fun held -> held.Number <= page.Number))

                              match world.Arc, world.Locations.TryFind destination with
                              | Some arc, Some place when world.Combat.IsNone ->
                                  let event =
                                      arc.Beats
                                      |> List.tryFind (fun beat ->
                                          beat.Reached.IsNone
                                          && beat.Lost.IsNone
                                          && beat.What.Contains(place.Name, StringComparison.OrdinalIgnoreCase))

                                  match event with
                                  | Some beat ->
                                      {| Run = name
                                         Scenario = scenario
                                         Seed = string seed
                                         Page = page.Number
                                         Place = place.Name
                                         What = beat.What
                                         Others =
                                          [ for KeyValue(id, other) in world.Locations do
                                                if id <> destination then
                                                    other.Name ] |}
                                  | None -> ()
                              | _ -> ()
                          | _ -> () ]

printfn
    "%d move pages with an event that names the place; %d different events, %d scenarios"
    found.Length
    (found |> List.distinctBy _.What).Length
    (found |> List.distinctBy _.Scenario).Length

let private rng = Random 4691

// One page for each event first, then more.
let private spread =
    found
    |> List.map (fun case -> rng.Next(), case)
    |> List.sortBy fst
    |> List.map snd
    |> List.groupBy _.What
    |> List.collect (fun (_, group) -> group |> List.mapi (fun turn case -> turn, case))
    |> List.sortBy fst
    |> List.map snd
    |> List.truncate 30

// Twenty of the thirty are given the next place to name.
let private set =
    spread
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
    Path.Combine(__SOURCE_DIRECTORY__, "set.json"),
    JsonSerializer.Serialize(set, JsonSerializerOptions(WriteIndented = true))
)

printfn "%d in the set, %d with a next place" set.Length (set |> List.filter (fun case -> case.Next <> null)).Length
