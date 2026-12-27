// docs/design/event-given-once.md: new saved places, none walked by the earlier probe, drawn by the game's own rule
// (`StoryArc.atParty`), and how many planned events have a place at all. No model. From the repository root, after
// dotnet build RPGGen.slnx: dotnet fsi spikes/event-given-469/draw.fsx
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

let private stories =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let name = Path.GetFileName folder
          let file = Path.Combine(folder, "pages.jsonl")

          if (name.StartsWith "20261224" || name.StartsWith "20261225") && File.Exists file then
              match Images.readSet file with
              | Error _ -> ()
              | Ok found ->
                  for scenario, seed, pages in found do
                      yield name, scenario, string seed, List.ofSeq pages ]

// Of each story's first act, as last saved: the planned events that have a place the world knows.
let private placed =
    [ for _, _, _, pages in stories do
          match (Evolve.ofPages pages).Arc with
          | Some arc ->
              let beats = StoryArc.beatsOf 1 arc
              let smaller, turns = beats |> List.partition (fun beat -> not beat.Turn)
              let has beat = (StoryArc.placeOf arc beat).IsSome

              yield
                  {| Smaller = smaller.Length
                     SmallerPlaced = smaller |> List.filter has |> List.length
                     Turn = turns |> List.exists has |}
          | None -> () ]

printfn
    "%d stories with an arc: %d of %d smaller events have a place; %d turning points; %d stories with 2 smaller and the turning point placed"
    placed.Length
    (placed |> List.sumBy _.SmallerPlaced)
    (placed |> List.sumBy _.Smaller)
    (placed |> List.filter _.Turn |> List.length)
    (placed |> List.filter (fun one -> one.Turn && one.SmallerPlaced >= 2) |> List.length)

let private found =
    [ for run, scenario, seed, pages in stories do
          if Directory.Exists(Path.Combine(runs, run, "stories", $"{scenario}-s{seed}")) then
              for page in pages do
                  match pages |> List.tryFind (fun next -> next.Number = page.Number + 1) with
                  | Some next when page.Number > 0 && page.Round.IsNone && next.Round.IsNone ->
                      let world = Evolve.ofPages (pages |> List.filter (fun one -> one.Number <= page.Number))

                      match StoryArc.atParty world |> List.tryHead with
                      | Some beat when world.Combat.IsNone && world.Notebook.Danger.IsNone ->
                          yield
                              {| Run = run
                                 Scenario = scenario
                                 Seed = seed
                                 Page = page.Number
                                 What = beat.What |}
                      | _ -> ()
                  | _ -> () ]

printfn "%d pages at a waiting event's place; %d events" found.Length (found |> List.distinctBy _.What).Length

// Drawn order: a page of each event first, then more.
let private rng = Random 4695

// The 125 places the earlier probe walked, by the first entries of its drawn list.
let private walked =
    [ for item in
          JsonDocument
              .Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "../event-next-469/set.json")))
              .RootElement.EnumerateArray()
          |> Seq.truncate 125 ->
          item.GetProperty("Run").GetString(),
          item.GetProperty("Scenario").GetString(),
          item.GetProperty("Seed").GetString(),
          item.GetProperty("Page").GetInt32() ]
    |> set

let private drawn =
    found
    |> List.filter (fun case -> not (walked.Contains((case.Run, case.Scenario, case.Seed, case.Page))))
    |> List.map (fun case -> rng.Next(), case)
    |> List.sortBy fst
    |> List.map snd
    |> List.groupBy _.What
    |> List.collect (fun (_, group) -> List.indexed group)
    |> List.sortBy fst
    |> List.map snd
    |> List.truncate 300

File.WriteAllText(
    Path.Combine(__SOURCE_DIRECTORY__, "set.json"),
    JsonSerializer.Serialize(drawn, JsonSerializerOptions(WriteIndented = true))
)

printfn "%d in the drawn list" drawn.Length
