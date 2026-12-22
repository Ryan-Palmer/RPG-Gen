/// The `jobs` commands: slice 2's marks for side quests (JobSets, #272).
module RPGGen.Eval.JobsCommand

open System.Collections.Concurrent
open System.Diagnostics
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let private file (name: string) = Path.Combine(Context.repoRoot, "evals", "side-quests", name + ".json")

let situations () = SideQuestSet.load (file "situations")
let hubs () = JobSets.hubs (file "hubs")
let lines () = JobSets.lines (file "agree")

/// `jobs check`: the sets' own checks and counts. No model.
let check () =
    let hubs, lines = hubs (), lines ()

    match JobSets.problems hubs lines (situations ()) with
    | [] ->
        for (half, hub), items in hubs |> List.groupBy (fun hub -> hub.Half, hub.Hub) do
            printfn "hubs %-8s hub %-5b %d" half hub items.Length

        for agrees, items in lines |> List.groupBy _.Agrees do
            printfn "lines agrees %-5b %d" agrees items.Length

        0
    | problems ->
        problems |> List.iter (eprintfn "%s")
        2

/// A run's folder, its engine and the guard on its model's settings.
let private start (label: string) =
    task {
        let http = Cassette.httpClient Cassette.Live
        let runId = RunsRoot.runId label
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
        Directory.CreateDirectory folder |> ignore
        let! mode = ModelGuard.detect "before the run"
        printfn "jobs run %s; mode %s" runId (ModelGuard.modeName mode)
        return Shared.create http Llm.defaults, folder, mode
    }

let private keep (folder: string) outcome = Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome

let private report (folder: string) (mode: ModelGuard.Mode) (marks: JobSets.Mark list) (notes: string list) =
    File.WriteAllText(
        Path.Combine(folder, "summary.json"),
        JsonSerializer.Serialize(
            {| Settings = ModelGuard.recorded mode
               Marks = marks
               Notes = notes |},
            Runner.reportOptions
        )
    )

    for mark in marks do
        printfn "%s  %-50s %s" (if mark.Passed then "pass" else "FAIL") mark.Name mark.Found

    notes |> List.iter (printfn "%s")
    printfn "written: %s" folder

/// `jobs drafts`: the arc writer's main drafts of the three openings (H2), as play asks for them before page 0.
let drafts (repeats: int) (label: string) =
    task {
        let! engine, folder, mode = start label

        let! outcomes =
            [ for repeat in 1..repeats do
                  for name in Samples.openings.Keys -> repeat, name ]
            |> Shared.inOrder (fun (repeat, name) ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before {name} (repeat {repeat})"

                    let setup =
                        Setup.opening Samples.openings[name]
                        |> Result.defaultWith (fun errors -> failwithf "%s: %A" name errors)
                        |> Evolve.fold Evolve.empty

                    let calls, notes = ConcurrentQueue<string>(), ConcurrentQueue<string>()
                    let real = ArcStep.writer engine

                    let counted: ArcStep.ArcWriter =
                        { real with
                            Noted = notes.Enqueue
                            Spine =
                                fun prompt ct ->
                                    calls.Enqueue "spine"
                                    real.Spine prompt ct
                            Detail =
                                fun prompt ct ->
                                    calls.Enqueue "detail"
                                    real.Detail prompt ct
                            Routes =
                                fun beats sites prompt ct ->
                                    calls.Enqueue "routes"
                                    real.Routes beats sites prompt ct }

                    let clock = Stopwatch.StartNew()
                    let! drafted = ArcStep.draft counted setup [] setup.PartyLocation 0 CancellationToken.None
                    let made = calls |> Seq.countBy id |> Map.ofSeq
                    let seconds = clock.Elapsed.TotalSeconds
                    let outcome = JobSets.draftOutcome name repeat setup made (List.ofSeq notes) seconds drafted
                    keep folder outcome

                    printfn
                        "%s r%d %s first try %b, %.1f s %A"
                        name
                        repeat
                        (if outcome.Passed then "pass" else "FAIL")
                        outcome.FirstTry
                        seconds
                        outcome.Problems

                    return outcome
                })

        let passed = outcomes |> List.filter _.Passed |> List.length
        let first = outcomes |> List.filter _.FirstTry |> List.length
        report folder mode [] [ $"{passed} of {outcomes.Length} pass Core's checks, {first} on the first try" ]
        return 0
    }

/// `jobs drafts-compare`: H2 from two saved runs.
let compareDrafts (head: string) (now: string) =
    let read (run: string) =
        Path.Combine(RunsRoot.resolve Context.repoRoot run, "outcomes.jsonl")
        |> Jsonl.read<JobSets.DraftOutcome>
        |> Result.defaultWith failwith

    let mark = JobSets.draftMark (read head) (read now)
    printfn "%s  %-50s %s" (if mark.Passed then "pass" else "FAIL") mark.Name mark.Found
    0
