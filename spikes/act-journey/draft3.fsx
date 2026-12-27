// #469, the third form: each story's plan alone (no beats, no page), with each act's place and how far it is.
// dotnet build RPGGen.slnx, then: dotnet fsi spikes/act-journey/draft3.fsx <out.jsonl> <seconds>   (needs Gemma)
#load "../refs.fsx"
#load "openings.fsx"

open System
open System.IO
open System.Diagnostics
open System.Net.Http
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open Openings

let private args = fsi.CommandLineArgs |> Array.skip 1
let private out = args[0]
let private limit = float args[1]
let private root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")

/// The 24 used stories: the four seen ones of draft.fsx, then worlds.json.
let private stories =
    let briefs = RPGGen.Eval.BriefSet.loadTyped (Path.Combine(root, "evals", "briefs", "typed.json"))
    let item = briefs[0]
    let file = File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "worlds.json"))

    [ for name in [ "compass"; "bell"; "greyhollow" ] -> name, Samples.openings[name]
      yield item.Id, { (RPGGen.Eval.BriefSet.opening item).Value with Brief = Some item.Brief }
      for world in JsonDocument.Parse(file).RootElement.EnumerateArray() -> written world ]

let private http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
let private engine = Shared.create http Llm.defaults
let private whole = Stopwatch.StartNew()

/// A second run takes up where the first ran out of time.
let private done' =
    if File.Exists out then
        Set.ofList [ for line in File.ReadAllLines out -> JsonDocument.Parse(line).RootElement.GetProperty("Id").GetString() ]
    else
        Set.empty

for id, spec in stories |> List.filter (fun (id, _) -> not (done'.Contains id)) do
    if whole.Elapsed.TotalSeconds < limit then
        let notes = Collections.Concurrent.ConcurrentQueue<string>()

        let writer =
            { ArcStep.writer engine with
                Noted = notes.Enqueue
                Detail = fun _ _ _ -> Task.FromResult(Error "not asked") }

        match Setup.opening spec with
        | Error errors -> printfn "%s: %s" id (String.Join("; ", errors))
        | Ok setup ->
            let world = Evolve.fold Evolve.empty setup

            let drafted =
                (ArcStep.draftWith None writer world [] world.PartyLocation 0 CancellationToken.None)
                    .GetAwaiter()
                    .GetResult()

            match drafted with
            | Error error -> printfn "%s: %s" id error
            | Ok(events, _) ->
                let arc = (Evolve.fold world events).Arc.Value
                let start = world.Locations[world.PartyLocation]

                let line =
                    {| Id = id
                       Start = start.Name
                       StartDescription = start.Description
                       Genre = world.Bible.Genre
                       Plan = ArcPrompts.arcText arc
                       Acts =
                        [| for beat in arc.Beats |> List.filter _.Turn ->
                               let goal =
                                   beat.Goal
                                   |> Option.map (fun goal ->
                                       let entry = arc.Cast |> List.find (fun entry -> entry.Key = goal.Place)
                                       entry.Name, $"{goal.Reach}", goal.Far)

                               {| Act = beat.Act
                                  What = beat.What
                                  Place = goal |> Option.map (fun (name, _, _) -> name) |> Option.defaultValue ""
                                  Reach = goal |> Option.map (fun (_, way, _) -> way) |> Option.defaultValue ""
                                  Far = goal |> Option.exists (fun (_, _, far) -> far) |} |]
                       Notes = List.ofSeq notes |}

                File.AppendAllText(out, JsonSerializer.Serialize line + "\n")
                printfn "%s: %.0f s in all" id whole.Elapsed.TotalSeconds
    else
        printfn "%s: not run, out of time" id
