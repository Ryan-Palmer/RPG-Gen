// #511: saved looks taken again by the build this script stands beside, with the saved reading of the line, so the same dice fall. Head: this file copied into a checkout of head.
//   dotnet fsi spikes/slow-511/replay.fsx requests <rows.jsonl> <runs folder> <out.jsonl>    no model: the Resolver's request and the dice of every page with a look
//   dotnet fsi spikes/slow-511/replay.fsx play <set.jsonl> <runs folder> <out.jsonl>         Gemma, through gpu.sh: the page, written anew
#load "../story-bugs/saved.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.IO
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let live, from, runs, out =
    fsi.CommandLineArgs[1] = "play", fsi.CommandLineArgs[2], fsi.CommandLineArgs[3], fsi.CommandLineArgs[4]

type Check = { Look: bool }
type Row = { Story: string; Number: int; Scenario: string; Checks: Check list }

type Taken =
    { Story: string
      Number: int
      Input: string
      Request: string
      Dice: string
      SavedDice: string
      Won: bool
      Beat: string
      Page: string
      Earlier: string list
      Made: string list
      Seconds: float }

/// Always answers with `reply`: the saved reading.
type Canned(reply: string) =
    interface IChatClient with
        member _.GetResponseAsync(_, _, _) = Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))
        member _.GetStreamingResponseAsync(_, _, _) =
            ChatResponse(ChatMessage(ChatRole.Assistant, reply)).ToChatResponseUpdates() |> FSharp.Control.TaskSeq.ofSeq
        member _.GetService(_, _) = null
        member _.Dispose() = ()

/// Keeps the Resolver's first request.
type Keeping() =
    inherit DelegatingHandler(new HttpClientHandler())
    member val Request = "" with get, set
    member private _.Forward(request, ct) = base.SendAsync(request, ct)
    override this.SendAsync(request, ct) =
        task {
            let! body = match request.Content with null -> Task.FromResult "" | content -> content.ReadAsStringAsync ct
            if this.Request = "" && body.Contains @"\n\nDICE:\n" then this.Request <- body
            if live then return! this.Forward(request, ct) else return new HttpResponseMessage(HttpStatusCode.NotFound)
        }

let clock = Diagnostics.Stopwatch.StartNew()
File.Delete out

let rows =
    Jsonl.read<Row> from
    |> Result.defaultWith failwith
    |> List.filter (fun row -> live || not (row.Scenario.StartsWith "foe-") && row.Checks |> List.exists _.Look)

for run, wanted in rows |> List.groupBy (fun row -> row.Story.Split('/')[0]) do
    let stories = StoryJudge.readStories (Path.Combine(runs, run)) |> Result.defaultWith failwith

    for code, wanted in wanted |> List.groupBy _.Story do
        let story = stories |> List.find (fun story -> $"{run}/{story.Scenario}-s{story.Seed}" = code)
        let turns = Saved.turns (run, story)

        for row in wanted do
            let turn = turns |> List.find (fun turn -> turn.Page.Number = row.Number)

            let header: StoryHeader =
                { LogVersion = Store.currentLogVersion
                  Id = code
                  Title = turn.Before.Bible.Title
                  Seed = Rng.scenarioSeed story.Scenario story.Seed
                  Created = DateTimeOffset.UnixEpoch
                  Parent = None
                  Style = None
                  Difficulty = None
                  Follows = None }

            let keeping = new Keeping()
            let whole = Shared.create (new HttpClient(keeping, Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
            let reading = { whole with Interpreter = Llm.agent (new Canned(Json.serialize { Actions = turn.Page.Actions })) "interpreter" "" 0.0f }
            let begun = clock.Elapsed.TotalSeconds

            let save (page: Page option) =
                let request = keeping.Request
                let start = request.IndexOf @"\n\nDICE:\n"
                let events = page |> Option.map _.Events |> Option.defaultValue []

                let taken =
                    { Story = code
                      Number = row.Number
                      Input = turn.Page.Input
                      Request = request
                      Dice = page |> Option.map (fun page -> Slice.rolls turn.Before page.Rolls) |> Option.defaultValue (if start < 0 then "" else request.Substring(start, min 1500 (request.Length - start)))
                      SavedDice = Slice.rolls turn.Before turn.Page.Rolls
                      Won = Denials.partyWon turn.Before turn.Page.Rolls
                      Beat = page |> Option.map _.Beat |> Option.defaultValue ""
                      Page = page |> Option.map _.Narration |> Option.defaultValue ""
                      Earlier = turn.Earlier |> List.rev |> List.truncate 3 |> List.rev |> List.map _.Narration
                      Made = events |> List.choose (function ItemCreated item -> Some item.Name | FactSet _ | LoreAdded _ as told -> Some(Json.serialize told) | _ -> None)
                      Seconds = clock.Elapsed.TotalSeconds - begun }

                File.AppendAllText(out, Json.serialize taken + "\n")

            // Without the model the turn stops at the Resolver; its request has been kept by then.
            let result =
                try
                    (Pipeline.turn reading header turn.Earlier turn.Page.Input ignore CancellationToken.None).Result |> Result.mapError string
                with error -> Error(string error)

            match result with
            | Ok page -> save (Some page)
            | Error error ->
                if live then printfn $"{code} page {row.Number}: {error}"
                save None

printfn $"{rows.Length} pages, {clock.Elapsed.TotalMinutes:F1} minutes"
