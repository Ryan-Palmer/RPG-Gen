// #469 (docs/design/act-journey.md §5): each story's plan and opening page, written by the build this script sits in.
// Head and new run it from their own trees. dotnet build RPGGen.slnx, then:
// dotnet fsi spikes/act-journey/draft.fsx <seen|blind> <out.jsonl> <seconds>   (needs Gemma; stops after <seconds>)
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
let private out = args[1]
let private limit = float args[2]
let private root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")

/// The stories, frozen before the first run. Wording: the three sample openings and one typed brief of #222. Blind:
/// `worlds.json`, 20 worlds written by a fresh agent that saw no code (coordinator, 24 December).
let private briefs = RPGGen.Eval.BriefSet.loadTyped (Path.Combine(root, "evals", "briefs", "typed.json"))

let private sample name = name, Samples.openings[name]

let private typed (index: int) =
    let item = briefs[index]

    item.Id,
    { (RPGGen.Eval.BriefSet.opening item).Value with
        Brief = Some item.Brief }

let private set =
    match args[0] with
    | "seen" -> [ sample "compass"; sample "bell"; sample "greyhollow"; typed 0 ]
    | _ ->
        let file = File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "worlds.json"))
        [ for world in JsonDocument.Parse(file).RootElement.EnumerateArray() -> written world ]

let private http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
let private engine = Shared.create http Llm.defaults
let private whole = Stopwatch.StartNew()

for id, spec in set do
    if whole.Elapsed.TotalSeconds < limit then
        let notes = Collections.Concurrent.ConcurrentQueue<string>()
        let real = ArcStep.writer engine

        // The opening as play writes it: the plan, act 1's place and beats, then page 0.
        let writer = { real with Noted = notes.Enqueue }

        let clock = Stopwatch.StartNew()

        let page =
            (Pipeline.openingWith (Some writer) engine spec ignore CancellationToken.None).GetAwaiter().GetResult()

        let line =
            match page with
            | Error error ->
                {| Id = id
                   Error = error
                   Start = ""
                   Kept = false
                   Surrounds = ""
                   Plan = ""
                   Acts = [||]
                   Opening = ""
                   Notes = List.ofSeq notes
                   Seconds = clock.Elapsed.TotalSeconds |}
            | Ok page ->
                let world = Evolve.fold Evolve.empty page.Events

                // Acts 2 and 3 are asked for their place here, early: play asks when the act begins.
                let arc =
                    world.Arc
                    |> Option.map (fun drafted ->
                        (drafted, drafted.Beats |> List.filter (fun beat -> beat.Turn && beat.Act > 1))
                        ||> List.fold (fun arc turn ->
                            let moved =
                                (ArcStep.twice
                                    real.Move
                                    (StoryArc.ofMove world 0 arc turn)
                                    (ArcPrompts.moveUser None world [ page ] arc turn)
                                    CancellationToken.None)
                                    .GetAwaiter()
                                    .GetResult()

                            match moved with
                            | Ok(moved, place) ->
                                { arc with
                                    Cast = arc.Cast @ place
                                    Beats = arc.Beats |> List.map (fun beat -> if beat.Key = turn.Key then moved else beat) }
                            | Error error ->
                                notes.Enqueue $"place none, act {turn.Act}: {error}"
                                arc))

                {| Id = id
                   Error = ""
                   Start = world.Locations[world.PartyLocation].Name
                   Kept = arc.IsSome
                   Surrounds = arc |> Option.map (fun arc -> $"{arc.Surrounds}") |> Option.defaultValue ""
                   Plan = arc |> Option.map ArcPrompts.arcText |> Option.defaultValue ""
                   // Each turning point, with the place code holds it to.
                   Acts =
                    [| for arc in Option.toList arc do
                           for beat in arc.Beats |> List.filter _.Turn ->
                               let goal =
                                   beat.Goal
                                   |> Option.map (fun goal ->
                                       let entry = arc.Cast |> List.find (fun entry -> entry.Key = goal.Place)
                                       {| Place = entry.Name; Far = goal.Far; Barrier = goal.Barrier |})

                               {| Act = beat.Act
                                  What = beat.What
                                  Lead = beat.Lead
                                  Place = goal |> Option.map _.Place |> Option.defaultValue ""
                                  Far = goal |> Option.exists _.Far
                                  Barrier = goal |> Option.map _.Barrier |> Option.defaultValue "" |} |]
                   Opening = page.Narration
                   Notes = List.ofSeq notes
                   Seconds = clock.Elapsed.TotalSeconds |}

        File.AppendAllText(out, JsonSerializer.Serialize line + "\n")

        printfn "%s: %.0f s (%.0f s in all)" id clock.Elapsed.TotalSeconds whole.Elapsed.TotalSeconds
    else
        printfn "%s: not run, out of time" id
