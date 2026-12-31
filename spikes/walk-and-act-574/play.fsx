/// #574: fresh lines played as one full turn each from their saved starts, by the build this script stands beside (Gemma, through gpu.sh).
///   dotnet fsi spikes/walk-and-act-574/play.fsx <runs folder> <play-ids.txt> <out.jsonl>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let runs, ids, out = fsi.CommandLineArgs[1], File.ReadAllLines fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let folder = "spikes/walk-and-act-574"
let cells file = File.ReadAllLines $"{folder}/{file}" |> Array.filter ((<>) "") |> Array.map (_.Split('\t'))
let lines = cells "fresh-2.tsv" |> Array.map (fun row -> row[0], row) |> Map.ofArray
let starts = cells "starts.tsv" |> Array.map (fun row -> row[0], row) |> Map.ofArray

type Told = { Id: string; Kind: string; Input: string; Here: string; Asked: string; Ended: string; Rolls: string; Beat: string; Page: string; Before: string; Repaired: bool; Rejected: string list; Fight: bool; Seconds: float }

for id in ids do
    let line = lines[id]
    let row = starts[line[1]]
    let scenario, seed = let parts = row[2].Split '/' in parts[0], int parts[1]
    let story = RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, row[1])) |> Result.defaultWith failwith |> List.find (fun story -> story.Scenario = scenario && story.Seed = seed)
    let turn = Saved.turns (row[1], story) |> List.find (fun turn -> turn.Page.Number = int row[3])
    let header: StoryHeader =
        { LogVersion = Store.currentLogVersion; Id = id; Title = turn.Before.Bible.Title; Seed = Rng.scenarioSeed scenario seed
          Created = DateTimeOffset.UnixEpoch; Parent = None; Style = None; Difficulty = None; Follows = None }
    let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
    let clock = Diagnostics.Stopwatch.StartNew()
    let result = try (Pipeline.turn engine header turn.Earlier line[4] ignore CancellationToken.None).Result |> Result.mapError string with error -> Error(string error)
    match result with
    | Error error -> printfn $"FAILED {id}: {error}"
    | Ok page ->
        let ended = Evolve.fold turn.Before (Evolve.pageEvents page)
        let told =
            { Id = id; Kind = line[2]; Input = line[4]; Here = World.placeName turn.Before turn.Before.PartyLocation; Asked = line[3]
              Ended = World.placeName ended ended.PartyLocation; Rolls = Slice.rolls turn.Before page.Rolls; Beat = page.Beat; Page = page.Narration
              Before = (List.last turn.Earlier).Narration; Repaired = page.Repaired; Rejected = page.Rejected |> List.collect _.Errors
              Fight = ended.Combat.IsSome; Seconds = clock.Elapsed.TotalSeconds }
        File.AppendAllText(out, Json.serialize told + "\n")
        printfn $"{id} {told.Kind} -> {told.Ended} ({told.Seconds:F1} s)"
