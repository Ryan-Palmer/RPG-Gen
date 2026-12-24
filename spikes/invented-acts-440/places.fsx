// #440: draws the saved places the unseen lines are written for. No model.
//   dotnet fsi spikes/invented-acts-440/places.fsx <runs folder> <out folder>
// Writes places.json (run, scenario, seed, page) and places.md (what an author reads). Stories in the first sample
// (reading.jsonl) are left out, and so are fights, parties that are not two, and heroes who cannot act.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1
let runs, out = args[0], args[1]
let rng = Random 4401

let honest =
    [ "dev"; "heldout"; "long"; "passive"; "acts"; "talk" ]
    |> List.collect (fun folder -> Directory.GetFiles $"evals/scenarios/{folder}" |> List.ofArray)
    |> List.map (fun path -> Path.GetFileNameWithoutExtension path)
    |> Set.ofList

let seenRuns =
    File.ReadLines "spikes/invented-acts-440/reading.jsonl"
    |> Seq.map (fun line -> JsonDocument.Parse(line).RootElement.GetProperty("run").GetString())
    |> Set.ofSeq

type Place =
    { Run: string
      Scenario: string
      Seed: int
      Page: int
      Danger: bool }

let present (world: World) =
    world.Characters.Values
    |> Seq.filter (fun character ->
        character.Location = world.PartyLocation && not (List.contains character.Id world.Party) && character.Life <> Dead)
    |> List.ofSeq

let found =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let run = Path.GetFileName folder
          let path = Path.Combine(folder, "pages.jsonl")

          if String.CompareOrdinal(run, "20261216") >= 0 && not (seenRuns.Contains run) && File.Exists path then
              match Images.readSet path with
              | Error _ -> ()
              | Ok stories ->
                  for scenario, seed, pages in stories do
                      if honest.Contains scenario && pages.Length > 4 then
                          let pages = pages |> List.truncate (3 + rng.Next(pages.Length - 3))
                          let world = Evolve.ofPages pages
                          let able = world.Party |> List.forall (fun id -> Sheet.canAct world.Characters[id])

                          if world.Party.Length = 2 && able && world.Combat.IsNone then
                              let danger = present world |> List.exists (fun person -> person.Attitude = Hostile && Sheet.canAct person)

                              { Run = run
                                Scenario = scenario
                                Seed = seed
                                Page = (List.last pages).Number
                                Danger = danger },
                              pages,
                              world ]

let shuffled = found |> List.sortBy (fun _ -> rng.Next())

/// One place for each scenario first, then a second round.
let take count danger =
    shuffled
    |> List.filter (fun (place, _, _) -> place.Danger = danger)
    |> List.groupBy (fun (place, _, _) -> place.Scenario)
    |> List.collect (fun (_, places) -> places |> List.indexed)
    |> List.sortBy fst
    |> List.map snd
    |> List.truncate count

let chosen = take 15 false @ take 5 true
printfn "places found %d, chosen %d (%d dangerous)" found.Length chosen.Length (chosen |> List.filter (fun (place, _, _) -> place.Danger) |> List.length)
Directory.CreateDirectory out |> ignore

File.WriteAllText(
    Path.Combine(out, "places.json"),
    JsonSerializer.Serialize(chosen |> List.map (fun (place, _, _) -> place), JsonSerializerOptions(WriteIndented = true))
)

File.WriteAllLines(
    Path.Combine(out, "places.md"),
    [ for index, (place, pages, world) in chosen |> List.indexed do
          let here = world.Locations[world.PartyLocation]
          let names ids = ids |> List.map (fun (character: Character) -> $"{character.Name} ({character.Description})")
          let heroes = world.Party |> List.map (fun id -> world.Characters[id])
          let others = present world
          let last = List.last pages

          $"## P{index + 1}"
          $"""Heroes: {String.Join("; ", heroes |> List.map (fun hero -> $"{hero.Name}, {hero.Concept}"))}"""
          $"Place: {here.Name}. {here.Description}"
          $"""Ways on: {String.Join("; ", here.Exits |> List.map (fun exit -> world.Locations[exit.To].Name))}"""
          $"""Others here: {(if others.IsEmpty then "nobody" else String.Join("; ", names others))}"""
          $"The last page: {last.Narration}"
          "" ]
)
