/// One run of a labelled set against the loaded model: its folder, its questions asked in order, and its summary. A
/// set's command says only what it asks and what it reports.
module RPGGen.Eval.SetRun

open System
open System.IO
open System.Text.Json
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Engine

type Run =
    { Id: string
      Folder: string
      Set: string
      Repeats: int
      Engine: Shared.Engine
      Mode: ModelGuard.Mode
      Model: (string * int) option }

/// Starts a run of the command `kind`. `size`: what is asked, for the first line. `calls`: how the model is reached,
/// given the run's folder (Cassette.Record keeps each question and its reply).
let startWith (calls: string -> Cassette.Mode) (kind: string) (set: string) (size: string) repeats (label: string) =
    task {
        let id = RunsRoot.runId label
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, id)
        // In use until the command ends, and the program with it.
        let http = Cassette.httpClient (calls folder)
        Directory.CreateDirectory folder |> ignore
        let! mode = ModelGuard.detect "before the run"
        let! model = Runner.loadedModel http
        printfn $"{kind} run {id}: set {set}, {size} x {repeats}; model %A{model}; mode {ModelGuard.modeName mode}"

        return
            { Id = id
              Folder = folder
              Set = set
              Repeats = repeats
              Engine = Shared.create http Llm.defaults
              Mode = mode
              Model = model }
    }

let start kind set size repeats label = startWith (fun _ -> Cassette.Live) kind set size repeats label

/// Stops the run when the model was reloaded with other settings.
let guard (run: Run) = ModelGuard.ensure (ModelGuard.live run.Mode) "before a question"

/// Every item `repeats` times, one after another; each outcome is kept as soon as it is known.
let ask (run: Run) (question: int -> 'item -> Task<'outcome>) (items: 'item list) =
    List.allPairs [ 1 .. run.Repeats ] items
    |> TaskSeq.ofList
    |> TaskSeq.mapAsync (fun (repeat, item) ->
        task {
            do! guard run
            let! outcome = question repeat item
            Jsonl.append (Path.Combine(run.Folder, "outcomes.jsonl")) outcome
            return outcome
        })
    |> TaskSeq.toListAsync

/// Writes the run's `summary.json` and prints its readable part.
let finish (run: Run) (summary: 'summary) (readable: 'readable) =
    let report =
        {| RunId = run.Id
           Set = run.Set
           Repeats = run.Repeats
           GitCommit = BuildStamp.current.Commit
           GitDirty = BuildStamp.current.Dirty
           Settings = ModelGuard.recorded run.Mode
           Model = run.Model
           Summary = summary
           Readable = readable |}

    File.WriteAllText(Path.Combine(run.Folder, "summary.json"), JsonSerializer.Serialize(report, Runner.reportOptions))
    printfn "\n%s\nwritten: %s" (JsonSerializer.Serialize(readable, Runner.reportOptions)) run.Folder
    0

/// Runs `work` when the set has no problems; else prints them (exit code 2).
let whenSound (problems: string list) (work: unit -> Task<int>) =
    match problems with
    | [] -> work ()
    | problems ->
        problems |> List.iter (eprintfn "%s")
        Task.FromResult 2

/// The set files most commands read.
let labelled (name: string) = Path.Combine(Context.repoRoot, "evals", "labelled", name + ".json")
