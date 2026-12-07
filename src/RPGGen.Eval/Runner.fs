/// `run`: play every dev scenario once per seed through the real pipeline and write
/// evals/runs/<stamp>-<label>/ { pages.jsonl, scorecard.json, report.html } (docs/evals.md).
module RPGGen.Eval.Runner

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Scenario =
    { Name: string
      Opening: string
      Script: string list }

let loadScenarios (folder: string) =
    Directory.GetFiles(folder, "*.json")
    |> Array.sort
    |> Array.map (fun f ->
        use doc = JsonDocument.Parse(File.ReadAllText f)
        let r = doc.RootElement

        { Name = Path.GetFileNameWithoutExtension f
          Opening = r.GetProperty("opening").GetString() |> string
          Script = [ for s in r.GetProperty("script").EnumerateArray() -> s.GetString() |> string ] })
    |> Array.toList

type StoryRun =
    { Scenario: string
      Seed: int
      Metrics: Metrics.StoryMetrics }

let private git (args: string) =
    try
        let psi = ProcessStartInfo("git", args, RedirectStandardOutput = true, UseShellExecute = false)

        match Process.Start psi with
        | null -> "?"
        | p ->
            let out = p.StandardOutput.ReadToEnd().Trim()
            p.WaitForExit()
            out
    with _ ->
        "?"

/// LM Studio's view of the loaded model (Holly: it can silently reload at a smaller context).
let loadedModel (http: HttpClient) =
    try
        let json = http.GetStringAsync("http://127.0.0.1:1234/api/v0/models").GetAwaiter().GetResult()
        use doc = JsonDocument.Parse json

        doc.RootElement.GetProperty("data").EnumerateArray()
        |> Seq.tryFind (fun m -> m.GetProperty("id").GetString() = Llm.defaults.Model)
        |> Option.map (fun m ->
            let ctx =
                match m.TryGetProperty "loaded_context_length" with
                | true, v -> v.GetInt32()
                | _ -> 0

            let state =
                match m.TryGetProperty "state" with
                | true, v -> v.GetString() |> string
                | _ -> "?"

            state, ctx)
    with _ ->
        None

let private playOne (engine: Pipeline.Engine) (scenario: Scenario) (seed: int) (log: string -> unit) =
    task {
        let opening = Samples.openings[scenario.Opening]

        let header =
            { LogVersion = Store.currentLogVersion
              Id = $"{scenario.Name}-s{seed}"
              Title = opening.Bible.Title
              Seed = uint64 seed
              Created = DateTimeOffset.UnixEpoch }

        let ignoreEvent (_: Pipeline.TurnEvent) = ()
        let mutable failures = 0
        let mutable retries = 0

        match! Pipeline.opening engine opening ignoreEvent CancellationToken.None with
        | Error e -> return failwith $"opening failed: {e}"
        | Ok p0 ->
            let mutable pages = [ p0 ]

            for input in scenario.Script do
                // One retry for transport errors (LM Studio's occasional "predict request failed").
                let attempt () =
                    task {
                        try
                            return! Pipeline.turn engine header pages input ignoreEvent CancellationToken.None
                        with e ->
                            return Error $"transport: {e.Message}"
                    }

                let! first = attempt ()

                let! result =
                    match first with
                    | Error e when e.StartsWith "transport" ->
                        retries <- retries + 1
                        attempt ()
                    | r -> Threading.Tasks.Task.FromResult r

                match result with
                | Ok p ->
                    pages <- pages @ [ p ]
                    let total = p.Timings.TryFind "total" |> Option.defaultValue 0.0
                    log $"  {scenario.Name} s{seed} p{p.Number} {total:F1}s"
                | Error e ->
                    failures <- failures + 1
                    log $"  {scenario.Name} s{seed} TURN FAILED: {e}"

            return pages, failures, retries
    }

/// Totals over a set of story runs.
let overall (runs: StoryRun list) =
    let ms = runs |> List.map _.Metrics
    let r = Stats.ratio
    let tot (f: Metrics.StoryMetrics -> int) = ms |> List.sumBy f

    let timing key =
        let xs = ms |> List.collect (fun m -> m.Timings.TryFind key |> Option.defaultValue [])
        {| P50 = Stats.median xs; P95 = Stats.percentile 0.95 xs |}

    {| Stories = runs.Length
       Pages = tot _.Pages
       TurnFailures = tot _.TurnFailures
       TransportRetries = tot _.TransportRetries
       InvariantViolations = ms |> List.collect _.InvariantViolations
       OpRejectionFinal = r (tot _.OpsRejected) (tot _.OpsRequested)
       OpRejectionFirst = r (tot _.FirstOpsRejected) (tot _.FirstOpsRequested)
       OpsAcceptedPerPage = float (tot _.OpsRequested - tot _.OpsRejected) / float (max 1 (tot _.Pages))
       RepairRate = r (tot _.RepairPages) (tot _.Pages)
       RollRate = r (tot _.RollingActions) (tot _.Actions)
       CheckSuccess = r (tot _.ChecksPassed) (tot _.Checks)
       DcHistogram = ms |> List.collect _.Dcs |> List.countBy id |> List.sort
       GameWords = r (tot _.GameWordPages) (tot _.Pages)
       LengthOk = r (tot _.LengthOkPages) (tot _.Pages)
       WordsMedian = Stats.median (ms |> List.collect _.Words |> List.map float)
       EchoMean = Stats.mean (ms |> List.collect _.EchoRates)
       UnknownNames = r (tot _.UnknownNamePages) (tot _.Pages)
       UnknownNameSamples = ms |> List.collect _.UnknownNames |> List.countBy id |> List.sortByDescending snd |> List.truncate 20
       Interpret = timing "interpret"
       Resolve = timing "resolve"
       Repair = timing "repair"
       Narrate = timing "narrate"
       NarrateFirst = timing "narrate_first"
       Total = timing "total" |}

let private html (title: string) (scorecardJson: string) (samples: (string * Page list) list) =
    let sb = StringBuilder()
    let enc (s: string) = Net.WebUtility.HtmlEncode s

    sb.Append($"<!doctype html><meta charset=utf-8><title>{enc title}</title>")
      .Append("<style>body{font:15px/1.5 Georgia,serif;max-width:60rem;margin:2rem auto;padding:0 1rem;color:#2b2118;background:#f6efdf}")
      .Append("pre{background:#fffaf0;padding:1rem;overflow:auto;font-size:12px}h3{margin-top:2rem}.p{margin:0 0 1rem}.i{font-style:italic;color:#8a3b1e}.d{font:12px monospace;color:#7a6a55}</style>")
      .Append($"<h1>{enc title}</h1><h2>Scorecard</h2><pre>{enc scorecardJson}</pre><h2>Sample stories</h2>")
    |> ignore

    for name, pages in samples do
        sb.Append($"<h3>{enc name}</h3>") |> ignore

        for p in pages do
            if p.Input <> "" then sb.Append($"<p class=i>{p.Number}. {enc p.Input}</p>") |> ignore
            if not p.Rejected.IsEmpty then sb.Append($"<p class=d>rejected: {p.Rejected.Length}</p>") |> ignore
            sb.Append($"<p class=p>{enc p.Narration}</p>") |> ignore

    sb.ToString()

let run (root: string) (set: string) (seeds: int) (label: string) (wornNote: bool) =
    task {
        let scenarios = loadScenarios (Path.Combine(root, "evals", "scenarios", set))
        use http = Cassette.httpClient Cassette.Live
        let engine = { Pipeline.create http Llm.defaults with WornNote = wornNote }

        let stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss")
        let runId = $"{stamp}-{label}"
        let folder = Path.Combine(root, "evals", "runs", runId)
        Directory.CreateDirectory folder |> ignore
        let pagesFile = Path.Combine(folder, "pages.jsonl")
        let logFile = Path.Combine(folder, "log.txt")

        let log (s: string) =
            printfn "%s" s
            File.AppendAllText(logFile, s + "\n")

        let model = loadedModel http
        log $"run {runId}: {scenarios.Length} scenarios x {seeds} seeds; model {model}; worn note {wornNote}"

        match model with
        | Some(_, ctx) when ctx > 0 && ctx < 12288 -> log $"WARNING: Gemma loaded at {ctx} context, expected 12288"
        | None -> log "WARNING: could not read LM Studio's loaded model"
        | _ -> ()

        let runs = ResizeArray<StoryRun>()
        let samples = ResizeArray<string * Page list>()

        for sc in scenarios do
            for seed in 1..seeds do
                let! pages, failures, retries = playOne engine sc seed log

                for p in pages do
                    File.AppendAllText(pagesFile, Json.serialize {| Scenario = sc.Name; Seed = seed; Page = p |} + "\n")

                runs.Add
                    { Scenario = sc.Name
                      Seed = seed
                      Metrics = Metrics.ofStory pages failures retries }

                if seed = 1 then samples.Add(sc.Name, pages)

        let scorecard =
            {| RunId = runId
               Set = set
               Seeds = seeds
               GitCommit = git "rev-parse --short HEAD"
               GitDirty = git "status --porcelain" <> ""
               Model = Llm.defaults.Model
               Loaded = model |> Option.map (fun (s, c) -> {| State = s; Context = c |})
               WornNote = wornNote
               Overall = overall (List.ofSeq runs)
               ByScenario =
                runs
                |> Seq.groupBy _.Scenario
                |> Seq.map (fun (name, rs) -> {| Scenario = name; Metrics = overall (List.ofSeq rs) |})
                |> Seq.toList
               Stories = List.ofSeq runs |}

        let opts = JsonSerializerOptions(Json.options)
        opts.WriteIndented <- true
        opts.NumberHandling <- Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals
        let json = JsonSerializer.Serialize(scorecard, opts)
        File.WriteAllText(Path.Combine(folder, "scorecard.json"), json)
        let summary = JsonSerializer.Serialize(scorecard.Overall, opts)
        File.WriteAllText(Path.Combine(folder, "report.html"), html $"RPGGen eval {runId}" summary (List.ofSeq samples))
        log $"\nOVERALL\n{summary}\nwritten: {folder}"
        return if scorecard.Overall.InvariantViolations.IsEmpty then 0 else 1
    }
