module RPGGen.Eval.Program

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

/// The nearest folder at or above `directory` holding RPGGen.slnx (else the current directory).
[<TailCall>]
let rec private findRoot (directory: DirectoryInfo) =
    if File.Exists(Path.Combine(directory.FullName, "RPGGen.slnx")) then directory.FullName
    else
        match directory.Parent with
        | null -> Directory.GetCurrentDirectory()
        | parent -> findRoot parent

let repoRoot = findRoot (DirectoryInfo(Directory.GetCurrentDirectory()))

let private flag (name: string) (args: string list) =
    args |> List.pairwise |> List.tryFind (fun (arg, _) -> arg = name) |> Option.map snd

/// `set`: the set file's name (Labelled.setName).
let labelled (set: string) (args: string list) =
    task {
        let repeats = flag "--repeats" args |> Option.map int |> Option.defaultValue 3
        let label = flag "--label" args |> Option.defaultValue "labelled"
        let items = Labelled.load (Path.Combine(repoRoot, "evals", "labelled", set + ".json"))
        use http = Cassette.httpClient Cassette.Live
        let engine = Pipeline.create http Llm.defaults
        let runId = $"""{DateTime.Now.ToString("yyyyMMdd-HHmmss")}-{label}"""
        let folder = Path.Combine(repoRoot, "evals", "runs", runId)
        Directory.CreateDirectory folder |> ignore
        do! ModelGuard.ensure ModelGuard.live "before the run"
        let! model = Runner.loadedModel http
        printfn "labelled run %s: %d items x %d repeats; model %A" runId items.Length repeats model
        let! outcomes = Labelled.run ModelGuard.live engine items repeats (printfn "%s")

        for outcome in outcomes do
            File.AppendAllText(Path.Combine(folder, "outcomes.jsonl"), Json.serialize outcome + "\n")

        let summary = Labelled.summarise outcomes

        let report =
            {| RunId = runId
               Set = set
               Repeats = repeats
               Summary = summary
               Readable =
                {| Accuracy = Stats.format summary.Accuracy
                   MissedRoll = Stats.format summary.MissedRoll
                   FalseRoll = Stats.format summary.FalseRoll
                   FalseRefusal = Stats.format summary.FalseRefusal
                   ByClass = summary.ByClass |> List.map (fun (labelClass, ratio) -> $"{labelClass}: {Stats.format ratio}") |}
               Misses =
                outcomes
                |> List.filter (fun outcome -> not outcome.Correct)
                |> List.map (fun outcome ->
                    {| Input = outcome.Item.Input
                       Label = outcome.Item.Label
                       Got = outcome.Actions |> List.map (fun action -> Json.serialize action.Kind) |}) |}

        let json = JsonSerializer.Serialize(report, Runner.reportOptions)
        File.WriteAllText(Path.Combine(folder, "summary.json"), json)
        printfn "\n%s" (JsonSerializer.Serialize(report.Readable, Runner.reportOptions))
        printfn "written: %s" folder
        return 0
    }

/// `set`: the set file's name (ResolverSet.setName).
let resolverLabelled (set: string) (args: string list) =
    task {
        let repeats = flag "--repeats" args |> Option.map int |> Option.defaultValue 3
        let label = flag "--label" args |> Option.defaultValue "resolver"
        let items = ResolverSet.load (Path.Combine(repoRoot, "evals", "labelled", set + ".json"))
        use http = Cassette.httpClient Cassette.Live
        let engine = Pipeline.create http Llm.defaults
        let runId = $"""{DateTime.Now.ToString("yyyyMMdd-HHmmss")}-{label}"""
        let folder = Path.Combine(repoRoot, "evals", "runs", runId)
        Directory.CreateDirectory folder |> ignore
        do! ModelGuard.ensure ModelGuard.live "before the run"
        let! model = Runner.loadedModel http
        printfn "resolver labelled run %s: %d items x %d repeats; model %A" runId items.Length repeats model
        let! outcomes = ResolverSet.run ModelGuard.live engine items repeats (printfn "%s")

        for outcome in outcomes do
            File.AppendAllText(Path.Combine(folder, "outcomes.jsonl"), Json.serialize outcome + "\n")

        let summary = ResolverSet.summarise outcomes

        let report =
            {| RunId = runId
               Set = set
               Repeats = repeats
               Summary = summary
               Readable =
                {| Accuracy = Stats.format summary.Accuracy
                   ByLabel = summary.ByLabel |> List.map (fun (kind, ratio) -> $"{kind}: {Stats.format ratio}") |}
               Misses =
                outcomes
                |> List.collect (fun outcome ->
                    outcome.Results
                    |> List.filter (snd >> not)
                    |> List.map (fun (missed, _) ->
                        {| Input = outcome.Item.Input
                           Label = missed
                           Beat = outcome.Beat
                           Ops = outcome.Ops |> List.map Json.serialize |})) |}

        File.WriteAllText(Path.Combine(folder, "summary.json"), JsonSerializer.Serialize(report, Runner.reportOptions))
        printfn "\n%s" (JsonSerializer.Serialize(report.Readable, Runner.reportOptions))
        printfn "written: %s" folder
        return 0
    }

[<EntryPoint>]
let main argv =
    // Traces to a local viewer only when OTEL_EXPORTER_OTLP_ENDPOINT is set (evals pay nothing otherwise).
    use _tracing =
        match Telemetry.endpointFromEnvironment () with
        | Some endpoint -> Telemetry.export "rpggen-eval" endpoint
        | None -> { new IDisposable with member _.Dispose() = () }

    let stories = Path.Combine(repoRoot, "stories")
    let args = List.ofArray argv
    let wait (work: Threading.Tasks.Task<int>) =
        try
            work.GetAwaiter().GetResult()
        with ModelGuard.ModelChanged message ->
            eprintfn "ERROR: %s" message
            3

    match args with
    | [ "probe" ] -> wait (Probe.run ())
    | [ "play" ] -> wait (Play.run Cassette.Live stories Play.script)
    | [ "play"; "--record"; folder ] -> wait (Play.run (Cassette.Record folder) stories Play.script)
    // A one-off script on the compass opening: one input per line (not an eval; for checking a flow by eye).
    | [ "play"; "--script"; file ] ->
        let lines = File.ReadAllLines file |> Array.map _.Trim() |> Array.filter (fun line -> line <> "") |> List.ofArray
        wait (Play.run Cassette.Live stories lines)
    // Rename a cassette's entries to the current key of their recorded requests (after a change to Cassette.key).
    | [ "cassette"; "rekey"; folder ] ->
        match Cassette.rekey folder with
        | Ok renames ->
            for oldName, newName in renames do
                printfn "%s -> %s" oldName newName

            printfn "%d of %d entries renamed" renames.Length (Directory.GetFiles(folder, "*.json").Length)
            0
        | Error error ->
            eprintfn "rekey failed, nothing renamed: %s" error
            1
    | "compare" :: baseRuns :: newRuns :: rest ->
        // Per-item comparison of labelled runs (Interpreter or Resolver); comma-joined runs are pooled per side.
        Compare.run (Path.Combine(repoRoot, "evals", "runs")) baseRuns newRuns (rest |> List.contains "--all")
    | "rescore" :: run :: rest ->
        // Story metrics recomputed from a saved run's pages (no model calls); a folder name or a path.
        let folder = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)
        Runner.rescore folder (flag "--out" rest |> Option.defaultValue (Path.Combine(folder, "rescore.json")))
    // Pictures for a saved story through ComfyUI (127.0.0.1:8188), and a contact sheet in its folder.
    | "illustrate" :: folder :: rest -> wait (Illustrations.run folder (flag "--pages" rest))
    // Image evals (docs/evals.md § 3): draw needs ComfyUI, judge needs LM Studio's Gemma 4 with vision.
    | "images" :: "draw" :: rest ->
        let from =
            match flag "--from" rest with
            | Some run ->
                let folder = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)
                Images.StoryRun(folder, flag "--seed" rest |> Option.map int |> Option.defaultValue 1)
            | None -> Images.FrozenSet(flag "--set" rest |> Option.defaultValue "dev")

        let label = flag "--label" rest |> Option.defaultValue "images"
        wait (Images.draw repoRoot from label (flag "--reseed" rest) (flag "--scenarios" rest) (flag "--pages" rest))
    | "images" :: "judge" :: run :: rest ->
        let folder = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)
        let repeats = flag "--repeats" rest |> Option.map int |> Option.defaultValue 1
        wait (Images.judge repoRoot folder repeats (flag "--as" rest) (flag "--scenarios" rest) (flag "--pages" rest))
    | "images" :: "sheets" :: run :: rest ->
        let folder = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)
        Images.sheets folder (flag "--as" rest)
    | "images" :: "compare" :: baseRuns :: newRun :: rest -> Images.compare repoRoot baseRuns newRun (flag "--as" rest)
    | "images" :: "calibrate" :: run :: rest -> Images.calibrate repoRoot run (flag "--as" rest)
    // An unknown --set is an error, never a silent run of the main set.
    | "labelled" :: rest ->
        match Labelled.setName (flag "--set" rest) with
        | Ok set -> wait (labelled set rest)
        | Error error ->
            eprintfn "%s" error
            2
    | "resolver-labelled" :: rest ->
        match ResolverSet.setName (flag "--set" rest) with
        | Ok set -> wait (resolverLabelled set rest)
        | Error error ->
            eprintfn "%s" error
            2
    | "run" :: set :: rest ->
        let seeds = flag "--seeds" rest |> Option.map int |> Option.defaultValue 3
        let label = flag "--label" rest |> Option.defaultValue set
        let worn = not (rest |> List.contains "--no-worn-note")
        wait (Runner.run repoRoot set seeds label worn)
    | [ "dump"; folder ] ->
        // The sample world after its opening, its state slice, and the model schemas (for prompt experiments).
        let events =
            match RPGGen.Core.Setup.opening Samples.compass with
            | Ok events -> events
            | Error errors -> failwithf "%A" errors

        let world = RPGGen.Core.Evolve.fold RPGGen.Core.Evolve.empty events
        let ids = Schema.Ids.ofWorld world
        Directory.CreateDirectory folder |> ignore
        File.WriteAllText(Path.Combine(folder, "slice.txt"), Prompts.stateSlice world [])
        File.WriteAllText(Path.Combine(folder, "interpretation.schema.json"), Schema.forType<RPGGen.Core.Interpretation> ids)
        File.WriteAllText(Path.Combine(folder, "resolution.schema.json"), Schema.forType<RPGGen.Core.Resolution> ids)
        File.WriteAllText(Path.Combine(folder, "interpreter.txt"), Prompts.interpreter)

        // The labelled-set fixtures too, one folder each.
        for name in [ "compass-beach"; "bell-steps"; "greyhollow-gate"; "tam-nets" ] do
            let fixtureWorld = Fixtures.world name
            let fixtureFolder = Path.Combine(folder, name)
            Directory.CreateDirectory fixtureFolder |> ignore
            File.WriteAllText(Path.Combine(fixtureFolder, "slice.txt"), Prompts.stateSlice fixtureWorld [])

            File.WriteAllText(
                Path.Combine(fixtureFolder, "interpretation.schema.json"),
                Schema.forType<RPGGen.Core.Interpretation> (Schema.Ids.ofWorld fixtureWorld)
            )

        0
    | _ ->
        eprintfn "usage: RPGGen.Eval probe | play [--record <folder> | --script <file>] | labelled [--set confirm] [--repeats N] [--label L] | resolver-labelled [--set confirm|falls] [--repeats N] [--label L] | run <set> [--seeds N] [--label L] [--no-worn-note] | rescore <run> [--out <file>] | dump <folder> | illustrate <story folder> [--pages 1-3] | images draw [--set dev | --from <run> [--seed N]] [--label L] [--reseed T] [--scenarios a,b] [--pages 0-3] | images judge <run> [--repeats N] [--as NAME] [--scenarios a,b] [--pages 1] | images sheets <run or story folder> [--as NAME] | images compare <base>[,<base>] <new> [--as NAME] | images calibrate <run> [--as NAME] | compare <base>[,<base>...] <new>[,<new>...] [--all]"
        2
