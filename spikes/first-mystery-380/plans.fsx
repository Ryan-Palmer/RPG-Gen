// #380 step 1 (docs/design/first-mystery.md): plans only, written by the build of the tree this file sits in; no page.
// dotnet build RPGGen.slnx, then:
// dotnet fsi spikes/first-mystery-380/plans.fsx <arm> <out.jsonl> <from> <to> <stop>   (needs Gemma; the starts from <from>
// up to <to>, counted from 0; none is begun after <stop>, in Unix seconds). plans.sh runs the arms.
// `check` in place of an arm lists the 40 starts and asks no model.
#load "../refs.fsx"
#load "../act-journey/openings.fsx"

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open Openings

let private args = fsi.CommandLineArgs |> Array.skip 1
let private root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")

/// 40 starts, the same for each arm: #469's 20 blind worlds and 8 play worlds, the 6 typed briefs of #222, and the three
/// sample worlds twice.
let private starts =
    let worlds (file: string) =
        [ for world in
              JsonDocument
                  .Parse(File.ReadAllText(Path.Combine(root, "spikes", "act-journey", file)))
                  .RootElement.EnumerateArray() -> written world ]

    let typed =
        RPGGen.Eval.BriefSet.loadTyped (Path.Combine(root, "evals", "briefs", "typed.json"))
        |> List.map (fun item ->
            item.Id,
            { (RPGGen.Eval.BriefSet.opening item).Value with
                Brief = Some item.Brief })

    let samples =
        [ for turn in [ "1"; "2" ] do
              for name in [ "compass"; "bell"; "greyhollow" ] -> $"{name}-{turn}", Samples.openings[name] ]

    worlds "worlds.json" @ worlds "play-worlds.json" @ typed @ samples

/// A field that only a newer build has, as text ("" where there is none).
let private field (name: string) (value: obj) =
    value.GetType().GetProperty name
    |> Option.ofObj
    |> Option.bind (fun property -> Option.ofObj (property.GetValue value))
    |> Option.map (fun held ->
        match held with
        | :? (string option) as text -> Option.defaultValue "" text
        | other -> string other)
    |> Option.defaultValue ""

let private nameOf (cast: CastEntry list) key =
    cast |> List.tryFind (fun entry -> entry.Key = key) |> Option.map _.Name |> Option.defaultValue "?"

let private beatOf (cast: CastEntry list) (beat: Beat) =
    {| Key = StoryArc.beatKey beat.Key
       Truth = field "Truth" beat
       What = beat.What
       Lead = beat.Lead
       Turn = beat.Turn
       Knows = beat.Knows |> Option.map (fun knower -> nameOf cast knower.Who) |> Option.defaultValue ""
       IsBehind = beat.Knows |> Option.exists _.IsBehind
       At = beat.Knows |> Option.bind _.At |> Option.map (nameOf cast) |> Option.defaultValue ""
       Needs = beat.Needs |> List.map (nameOf cast)
       Clues = beat.Routes |> List.map _.Text |}

let private plan (writer: ArcStep.ArcWriter) (spec: Setup.OpeningSpec) =
    task {
        let events =
            match Setup.opening spec with
            | Ok events -> events
            | Error problems -> failwithf "%A" problems

        let world = Evolve.fold Evolve.empty events
        let! drafted = ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None

        return
            drafted
            |> Result.map (fun (made, detailProblem) -> Evolve.fold world made, Option.defaultValue "" detailProblem)
    }

let private run (arm: string) (out: string) (from: int) (upTo: int) (stop: int64) =
    let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

    for id, spec in starts[from .. upTo - 1] do
        if DateTimeOffset.UtcNow.ToUnixTimeSeconds() < stop then
            let notes = Collections.Concurrent.ConcurrentQueue<string>()

            let drafts = Collections.Concurrent.ConcurrentQueue<string>()
            let made = ArcStep.writer engine

            // What the model wrote for the truths, before code drops any.
            let writer =
                { made with
                    Noted = notes.Enqueue
                    Truths =
                        fun beats people places prompt ct ->
                            task {
                                let! answer = made.Truths beats people places prompt ct

                                match answer with
                                | Ok held -> drafts.Enqueue(Json.serialize held)
                                | Error error -> drafts.Enqueue $"ERROR {error}"

                                return answer
                            } }

            let clock = Stopwatch.StartNew()
            let planned = (plan writer spec).GetAwaiter().GetResult()
            let seconds = clock.Elapsed.TotalSeconds

            let error, situation, first, beats, shape, cast, present =
                match planned with
                | Error problem -> problem, "", "", [], "", [], []
                | Ok(world, problem) ->
                    let arc = world.Arc.Value

                    // The aim's secret, as the notebook would hold it: the truth, or in a build without one the lead.
                    let first =
                        StoryArc.aim world
                        |> Option.map (fun beat ->
                            match field "Truth" beat with
                            | "" -> beat.Lead
                            | truth -> truth)
                        |> Option.defaultValue ""

                    problem,
                    arc.Opening.Situation,
                    first,
                    arc.Beats |> List.map (beatOf arc.Cast),
                    ArcPrompts.arcText arc,
                    arc.Cast
                    |> List.map (fun entry ->
                        {| Name = entry.Name
                           Kind = string entry.Kind
                           Role = entry.Role |}),
                    arc.Opening.Present |> List.map (nameOf arc.Cast)

            let line =
                {| Arm = arm
                   Id = id
                   Error = error
                   Seconds = seconds
                   Situation = situation
                   First = first
                   Beats = beats
                   Shape = shape
                   Cast = cast
                   Present = present
                   Drafts = List.ofSeq drafts
                   Notes = List.ofSeq notes |}

            File.AppendAllText(out, JsonSerializer.Serialize line + "\n")
            printfn "%s %s: %.1f s %s" arm id seconds error
        else
            printfn "%s %s: not run, out of time" arm id

match args[0] with
| "check" ->
    for id, spec in starts do
        printfn "%s: %s, %d heroes, brief %b" id spec.StartName spec.Party.Length spec.Brief.IsSome

    printfn "%d starts" starts.Length
| arm -> run arm args[1] (int args[2]) (int args[3]) (int64 args[4])
