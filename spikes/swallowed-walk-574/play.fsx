// #574: each turn of a set taken again by the build this script stands beside, with the saved acts, so the same dice fall
// (from spikes/lost-look-568/play.fsx). v2: this folder copied into a checkout of v2.
//   dotnet fsi spikes/swallowed-walk-574/play.fsx <runs folder> <gate.tsv> <ids, one a line> <out.jsonl> <minutes, a cap>   (Gemma, through gpu.sh)
#load "../story-bugs/saved.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, set', ids, out, cap =
    fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], File.ReadAllLines fsi.CommandLineArgs[3], fsi.CommandLineArgs[4], float fsi.CommandLineArgs[5]

type Told = { Id: string; Input: string; Here: string; Asked: string; Ended: string; Rolls: string; Beat: string; Page: string; Before: string; Sent: bool; Seconds: float }

/// Always answers with `reply`.
type Canned(reply: string) =
    interface IChatClient with
        member _.GetResponseAsync(_, _, _) = Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))
        member _.GetStreamingResponseAsync(_, _, _) =
            ChatResponse(ChatMessage(ChatRole.Assistant, reply)).ToChatResponseUpdates() |> FSharp.Control.TaskSeq.ofSeq
        member _.GetService(_, _) = null
        member _.Dispose() = ()

let clock = Diagnostics.Stopwatch.StartNew()
let rows = File.ReadAllLines set' |> Array.map (_.Split('\t')) |> Array.map (fun row -> row[0], row) |> Map.ofArray

for id in ids do
    if clock.Elapsed.TotalMinutes < cap then
        let row = rows[id]
        let run, name, asked = row[1], row[2], LocationId row[5]
        let scenario, seed = let parts = name.Split '/' in parts[0], int parts[1]
        let story = StoryJudge.readStories (Path.Combine(runs, run)) |> Result.defaultWith failwith |> List.find (fun story -> story.Scenario = scenario && story.Seed = seed)
        let turn = Saved.turns (run, story) |> List.find (fun turn -> turn.Page.Number = int row[3])
        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion
              Id = name
              Title = turn.Before.Bible.Title
              Seed = Rng.scenarioSeed scenario seed
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = None
              Follows = None }
        let whole = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
        let reading = { whole with Interpreter = Llm.agent (new Canned(Json.serialize { Actions = turn.Page.Actions })) "interpreter" "" 0.0f }
        let begun = clock.Elapsed.TotalSeconds
        let result =
            try (Pipeline.turn reading header turn.Earlier turn.Page.Input ignore CancellationToken.None).Result |> Result.mapError string
            with error -> Error(string error)
        match result with
        | Error error -> printfn $"{id}: {error}"
        | Ok page ->
            let ended = Evolve.fold turn.Before (Evolve.pageEvents page)
            let told =
                { Id = id
                  Input = turn.Page.Input
                  Here = World.placeName turn.Before turn.Before.PartyLocation
                  Asked = World.placeName turn.Before asked
                  Ended = World.placeName ended ended.PartyLocation
                  Rolls = Slice.rolls turn.Before page.Rolls
                  Beat = page.Beat
                  Page = page.Narration
                  Before = (List.last turn.Earlier).Narration
                  Sent = page.Timings |> Map.tryFind "walksent" |> Option.exists (fun count -> count > 0.)
                  Seconds = clock.Elapsed.TotalSeconds - begun }
            File.AppendAllText(out, Json.serialize told + "\n")

printfn $"{clock.Elapsed.TotalMinutes:F1} minutes"
