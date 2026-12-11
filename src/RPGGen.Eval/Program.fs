module RPGGen.Eval.Program

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

/// The nearest folder at or above `directory` holding RPGGen.slnx (else the current directory).
[<TailCall>]
let rec private findRoot (directory: DirectoryInfo) =
    if File.Exists(Path.Combine(directory.FullName, "RPGGen.slnx")) then
        directory.FullName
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
        let! mode = ModelGuard.detect "before the run"
        let! model = Runner.loadedModel http

        printfn
            "labelled run %s: %d items x %d repeats; model %A; mode %s"
            runId
            items.Length
            repeats
            model
            (ModelGuard.modeName mode)

        let! outcomes = Labelled.run (ModelGuard.live mode) engine items repeats (printfn "%s")

        for outcome in outcomes do
            File.AppendAllText(Path.Combine(folder, "outcomes.jsonl"), Json.serialize outcome + "\n")

        let summary = Labelled.summarise outcomes

        let report =
            {| RunId = runId
               Set = set
               Repeats = repeats
               Settings = ModelGuard.recorded mode
               Summary = summary
               Readable =
                {| Accuracy = Stats.format summary.Accuracy
                   MissedRoll = Stats.format summary.MissedRoll
                   FalseRoll = Stats.format summary.FalseRoll
                   FalseRefusal = Stats.format summary.FalseRefusal
                   ImpossibleAccepted = Stats.format summary.ImpossibleAccepted
                   ByClass =
                    summary.ByClass |> List.map (fun (labelClass, ratio) -> $"{labelClass}: {Stats.format ratio}") |}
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

/// Spike #178 (docs/design/focused-checks.md): the three arms of saved focused records written as labelled runs
/// (`<stamp>-<label>-interp`, `-play`, `-focused`: `outcomes.jsonl` and `summary.json` each, so `compare` reads them),
/// and the spike's report (`report.json` in the focused folder): items right by class, the flips between arms, and the
/// agreement on the open actions. `settings`: the mode the records were made in (ModelGuard.recorded), as JSON.
let private writeFocusedArms
    (stamp: string)
    (label: string)
    (set: string)
    (threshold: float)
    (settings: JsonElement option)
    (records: FocusedChecks.ItemRecord list)
    =
    let folderOf (arm: FocusedChecks.Arm) =
        Path.Combine(repoRoot, "evals", "runs", $"{stamp}-{label}-{FocusedChecks.armName arm}")

    let arms = [ FocusedChecks.Interp; FocusedChecks.Play; FocusedChecks.Focused ]

    let outcomes =
        arms
        |> List.map (fun arm -> arm, records |> List.map (FocusedChecks.outcome threshold arm))
        |> Map.ofList

    for arm in arms do
        let folder = folderOf arm
        Directory.CreateDirectory folder |> ignore
        let armOutcomes = outcomes[arm]

        File.WriteAllLines(
            Path.Combine(folder, "outcomes.jsonl"),
            armOutcomes |> List.map (fun outcome -> Json.serialize outcome)
        )

        let summary = Labelled.summarise armOutcomes

        let report =
            {| RunId = Path.GetFileName folder
               Set = set
               Arm = FocusedChecks.armName arm
               Threshold = threshold
               Settings = settings
               Summary = summary
               Readable =
                {| Accuracy = Stats.format summary.Accuracy
                   MissedRoll = Stats.format summary.MissedRoll
                   FalseRoll = Stats.format summary.FalseRoll
                   FalseRefusal = Stats.format summary.FalseRefusal
                   ImpossibleAccepted = Stats.format summary.ImpossibleAccepted |} |}

        File.WriteAllText(Path.Combine(folder, "summary.json"), JsonSerializer.Serialize(report, Runner.reportOptions))

    let tally (arm: FocusedChecks.Arm) =
        FocusedChecks.classTally outcomes[arm]
        |> List.map (fun (labelClass, right, items) -> $"{labelClass}: {right}/{items}")

    let flips (base': FocusedChecks.Arm) (next: FocusedChecks.Arm) =
        FocusedChecks.flips outcomes[base'] outcomes[next]
        |> List.map (fun (labelClass, gained, lost) -> $"{labelClass}: +{gained} -{lost}")

    let agreement = FocusedChecks.agreement threshold records

    let report =
        {| Set = set
           Threshold = threshold
           Settings = settings
           Records = records.Length
           Errors = records |> List.filter _.Error.IsSome |> List.length
           ItemsRightByClass =
            {| Interp = tally FocusedChecks.Interp
               Play = tally FocusedChecks.Play
               Focused = tally FocusedChecks.Focused |}
           Flips =
            {| FocusedAgainstPlay = flips FocusedChecks.Play FocusedChecks.Focused
               FocusedAgainstInterp = flips FocusedChecks.Interp FocusedChecks.Focused
               PlayAgainstInterp = flips FocusedChecks.Interp FocusedChecks.Play |}
           Agreement = agreement
           Readable =
            {| RollAgreement = Stats.format agreement.RollAgreement
               SkillAgreement = Stats.format agreement.SkillAgreement
               DcExact = Stats.format agreement.DcExact
               DcWithinOne = Stats.format agreement.DcWithinOne
               DcStableInterp = Stats.format agreement.DcStableInterp
               DcStableFocused = Stats.format agreement.DcStableFocused
               TargetFill = Stats.format agreement.TargetFill |} |}

    let json = JsonSerializer.Serialize(report, Runner.reportOptions)
    File.WriteAllText(Path.Combine(folderOf FocusedChecks.Focused, "report.json"), json)
    printfn "\n%s" json
    printfn "written: %s" (folderOf FocusedChecks.Focused)

/// Spike #178: the focused questions on a labelled Interpreter set, beside the Interpreter's own fields and today's
/// check step, on one Interpreter answer per item. Records are written as each item finishes (a crash loses only the
/// item in flight; `focused-report` rebuilds the arms from them).
let focused (set: string) (args: string list) =
    task {
        let repeats = flag "--repeats" args |> Option.map int |> Option.defaultValue 3
        let label = flag "--label" args |> Option.defaultValue "focused"
        // `--limit N`: the first N items only (a smoke before the full set).
        let items =
            Labelled.load (Path.Combine(repoRoot, "evals", "labelled", set + ".json"))
            |> List.truncate (flag "--limit" args |> Option.map int |> Option.defaultValue Int32.MaxValue)

        use http = Cassette.httpClient Cassette.Live
        let engine = Pipeline.create http Llm.defaults
        let agents = FocusedChecks.agents engine
        let stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss")
        let folder = Path.Combine(repoRoot, "evals", "runs", $"{stamp}-{label}-focused")
        Directory.CreateDirectory folder |> ignore
        let! mode = ModelGuard.detect "before the run"
        let! model = Runner.loadedModel http

        printfn
            "focused run %s-%s: set %s, %d items x %d repeats; model %A; mode %s"
            stamp
            label
            set
            items.Length
            repeats
            model
            (ModelGuard.modeName mode)

        let settings = JsonSerializer.SerializeToElement(ModelGuard.recorded mode, Runner.reportOptions)
        File.WriteAllText(Path.Combine(folder, "settings.json"), settings.GetRawText())
        File.WriteAllText(Path.Combine(folder, "set.txt"), set)

        let! records =
            FSharp.Control.TaskSeq.ofList
                [ for repeat in 1..repeats do
                      for item in items -> repeat, item ]
            |> FSharp.Control.TaskSeq.mapAsync (fun (repeat, item) ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before item (repeat {repeat}): {item.Input}"
                    let! record = FocusedChecks.runItem engine agents item repeat Threading.CancellationToken.None
                    File.AppendAllText(Path.Combine(folder, "focused.jsonl"), Json.serialize record + "\n")
                    let right arm = (FocusedChecks.outcome FocusedChecks.threshold arm record).Correct
                    let mark arm = if right arm then "ok  " else "MISS"

                    printfn
                        "r%d interp %s play %s focused %s %-8s %s%s"
                        repeat
                        (mark FocusedChecks.Interp)
                        (mark FocusedChecks.Play)
                        (mark FocusedChecks.Focused)
                        item.Label
                        item.Input
                        // A failed focused question falls back to the Interpreter's field: show it, never hide it.
                        (match record.Error, record.Asked |> List.collect _.Errors with
                         | Some error, _ -> $"  ERROR {error}"
                         | None, [] -> ""
                         | None, errors -> $"""  ERRORS {String.Join("; ", errors)}""")

                    return record
                })
            |> FSharp.Control.TaskSeq.toListAsync

        writeFocusedArms stamp label set FocusedChecks.threshold (Some settings) records
        return 0
    }

/// The fight orders set (#105, docs/evals.md § 2b): each item's player line through the combat Interpreter
/// (`Pipeline.interpretOrders`) on its mid-fight fixture, the orders mapped to `FightOrders.Answered`, then scored.
/// `set`: the set file's name (FightOrders.setName).
let fightOrders (set: string) (args: string list) =
    task {
        let repeats = flag "--repeats" args |> Option.map int |> Option.defaultValue 3
        let label = flag "--label" args |> Option.defaultValue set
        let items = FightOrders.load (Path.Combine(repoRoot, "evals", "labelled", set + ".json"))

        match items |> List.collect FightOrders.problems with
        | _ :: _ as problems ->
            problems |> List.iter (eprintfn "%s")
            return 2
        | [] ->
            use http = Cassette.httpClient Cassette.Live
            let engine = Pipeline.create http Llm.defaults
            let runId = $"""{DateTime.Now.ToString("yyyyMMdd-HHmmss")}-{label}"""
            let folder = Path.Combine(repoRoot, "evals", "runs", runId)
            Directory.CreateDirectory folder |> ignore
            let! mode = ModelGuard.detect "before the run"
            let! model = Runner.loadedModel http
            printfn "fight orders run %s: %d items x %d repeats; model %A" runId items.Length repeats model

            let! outcomes =
                FSharp.Control.TaskSeq.ofList
                    [ for repeat in 1..repeats do
                          for item in items -> repeat, item ]
                |> FSharp.Control.TaskSeq.mapAsync (fun (repeat, item) ->
                    task {
                        do! ModelGuard.ensure (ModelGuard.live mode) $"before item (repeat {repeat}): {item.Input}"
                        let world = Fixtures.world item.Fixture

                        let! answered =
                            task {
                                try
                                    match world.Combat with
                                    | None -> return Error $"'{item.Fixture}' has no fight"
                                    | Some fight ->
                                        let slice = Prompts.stateSlice world []

                                        let! result, _, _ =
                                            Pipeline.interpretOrders
                                                engine
                                                world
                                                fight
                                                slice
                                                item.Input
                                                Threading.CancellationToken.None

                                        return result |> Result.map (FightOrders.answered world)
                                with error ->
                                    return Error error.Message
                            }

                        let outcome = FightOrders.outcome item repeat answered
                        let right = outcome.Results |> List.forall snd
                        printfn "%s r%d %s" (if right then "ok  " else "MISS") repeat item.Input
                        return outcome
                    })
                |> FSharp.Control.TaskSeq.toListAsync

            for outcome in outcomes do
                File.AppendAllText(Path.Combine(folder, "outcomes.jsonl"), Json.serialize outcome + "\n")

            let report =
                {| RunId = runId
                   Set = set
                   Repeats = repeats
                   Settings = ModelGuard.recorded mode
                   Model = model
                   Readable = FightOrders.readable outcomes
                   Misses =
                    outcomes
                    |> List.filter (fun outcome -> outcome.Results |> List.exists (snd >> not))
                    |> List.map (fun outcome ->
                        {| Input = outcome.Item.Input
                           Repeat = outcome.Repeat
                           Missed = outcome.Results |> List.filter (snd >> not) |> List.map fst
                           Got = outcome.Answers |> List.map Json.serialize
                           Error = outcome.Error |}) |}

            let json = JsonSerializer.Serialize(report, Runner.reportOptions)
            File.WriteAllText(Path.Combine(folder, "summary.json"), json)
            printfn "\n%s" (JsonSerializer.Serialize(report.Readable, Runner.reportOptions))
            printfn "written: %s" folder
            return 0
    }

/// The Ask the DM set (#124, docs/evals.md § 1c): each question through the asker (`Pipeline.ask`) on the Server's own
/// prompt and schema for its frozen story, settled as the Server does, then scored (AskSet).
let askLabelled (args: string list) =
    task {
        let repeats = flag "--repeats" args |> Option.map int |> Option.defaultValue 3
        let label = flag "--label" args |> Option.defaultValue "ask"
        let items = AskSet.load (Path.Combine(repoRoot, "evals", "labelled", "ask.json"))
        let stories = AskSet.stories repoRoot

        match items |> List.collect (AskSet.problems stories) with
        | _ :: _ as problems ->
            problems |> List.iter (eprintfn "%s")
            return 2
        | [] ->
            use http = Cassette.httpClient Cassette.Live
            let engine = Pipeline.create http Llm.defaults
            let runId = $"""{DateTime.Now.ToString("yyyyMMdd-HHmmss")}-{label}"""
            let folder = Path.Combine(repoRoot, "evals", "runs", runId)
            let! mode = ModelGuard.detect "before the run"
            let! model = Runner.loadedModel http
            printfn "ask run %s: %d items x %d repeats; model %A" runId items.Length repeats model

            let ask schema prompt =
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) "before a question"
                    return! Pipeline.ask engine schema prompt Threading.CancellationToken.None
                }

            let! outcomes = AskSet.run ask stories items repeats
            let readable = AskSet.write folder runId repeats (ModelGuard.recorded mode) model outcomes
            printfn "\n%s" (JsonSerializer.Serialize(readable, Runner.reportOptions))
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
        let! mode = ModelGuard.detect "before the run"
        let! model = Runner.loadedModel http

        printfn
            "resolver labelled run %s: %d items x %d repeats; model %A; mode %s"
            runId
            items.Length
            repeats
            model
            (ModelGuard.modeName mode)

        let! outcomes = ResolverSet.run (ModelGuard.live mode) engine items repeats (printfn "%s")

        for outcome in outcomes do
            File.AppendAllText(Path.Combine(folder, "outcomes.jsonl"), Json.serialize outcome + "\n")

        let summary = ResolverSet.summarise outcomes

        let report =
            {| RunId = runId
               Set = set
               Repeats = repeats
               Settings = ModelGuard.recorded mode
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
        | None ->
            { new IDisposable with
                member _.Dispose() = () }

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
    | [ "play" ] -> wait (Play.run Cassette.Live stories [] Play.script)
    | [ "play"; "--record"; folder ] -> wait (Play.run (Cassette.Record folder) stories [] Play.script)
    // The `skirmish` cassette's story (#99): two wolves on the beach and a fight played to its end.
    | [ "play"; "--skirmish" ] -> wait (Play.run Cassette.Live stories Samples.skirmishSetup Samples.skirmishScript)
    | [ "play"; "--skirmish"; "--record"; folder ] ->
        wait (Play.run (Cassette.Record folder) stories Samples.skirmishSetup Samples.skirmishScript)
    // A one-off script on the compass opening: one input per line (not an eval; for checking a flow by eye).
    | [ "play"; "--script"; file ] ->
        let lines =
            File.ReadAllLines file
            |> Array.map _.Trim()
            |> Array.filter (fun line -> line <> "")
            |> List.ofArray

        wait (Play.run Cassette.Live stories [] lines)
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
    | "latency" :: runs :: rest ->
        // p50/p95 per stage over saved runs' turn pages against evals/latency-budgets.json (#34; no model).
        Latency.run
            (Path.Combine(repoRoot, "evals", "runs"))
            (flag "--budgets" rest
             |> Option.defaultValue (Path.Combine(repoRoot, "evals", "latency-budgets.json")))
            runs
    | "rescore" :: run :: rest ->
        // Story metrics recomputed from a saved run's pages (no model calls); a folder name or a path.
        let folder = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)
        Runner.rescore folder (flag "--out" rest |> Option.defaultValue (Path.Combine(folder, "rescore.json")))
    | "fight-orders-rescore" :: run :: rest ->
        // A saved fight orders run (outcomes.jsonl) rescored with this build's scorer (no model); a folder name or a path.
        let folder = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)

        let before =
            File.ReadLines(Path.Combine(folder, "outcomes.jsonl"))
            |> Seq.filter (String.IsNullOrWhiteSpace >> not)
            |> Seq.map (fun line ->
                match Json.deserialize<FightOrders.Outcome> line with
                | Ok outcome -> outcome
                | Error error -> failwith $"bad outcome line: {error}")
            |> List.ofSeq

        let after = before |> List.map FightOrders.rescore

        let report =
            {| Run = Path.GetFileName folder
               // The run's own summary.json holds the numbers as scored when it ran.
               Rescored = FightOrders.readable after
               // Items whose labels scored differently once rescored (code checks and scorer of this build).
               Changed =
                List.zip before after
                |> List.filter (fun (old, fresh) -> old.Results <> fresh.Results)
                |> List.map (fun (old, fresh) ->
                    {| Input = old.Item.Input
                       Repeat = old.Repeat
                       Was = old.Results |> List.filter (snd >> not) |> List.map fst
                       Now = fresh.Results |> List.filter (snd >> not) |> List.map fst |}) |}

        let json = JsonSerializer.Serialize(report, Runner.reportOptions)

        flag "--out" rest |> Option.iter (fun out -> File.WriteAllText(out, json))
        printfn "%s" json
        0
    | "quiz" :: run :: rest ->
        // The continuity quiz (#29, docs/evals.md) over a saved run's stories; needs LM Studio.
        let folder = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)
        let every = flag "--every" rest |> Option.map int |> Option.defaultValue Quiz.defaultEvery
        // `--without-chronicle` (#29): every page's line, as if no entry had been written (the paired arm).
        let withChronicle = not (rest |> List.contains "--without-chronicle")
        // `--recall` (#31): each question is asked with the section retrieval would add for it (needs the embedder).
        let recall = rest |> List.contains "--recall"

        wait (Quiz.run repoRoot folder (flag "--label" rest |> Option.defaultValue "quiz") every withChronicle recall)
    | "recall" :: run :: rest ->
        // Retrieval alone over a saved run (#31, docs/evals.md "Retrieval"): the embedder only, or none (`--lexical`).
        let folder = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)

        wait (
            RecallEval.run
                repoRoot
                folder
                (flag "--label" rest |> Option.defaultValue "recall")
                (rest |> List.contains "--lexical")
                (rest |> List.contains "--floors")
        )
    | "resolver-rescore" :: run :: _ ->
        // A saved Resolver run rescored with this build's code (ResolverSet.rescore; no model): saved and rescored
        // results side by side, by label kind, then every label that flips.
        let folder = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)

        let before =
            File.ReadLines(Path.Combine(folder, "outcomes.jsonl"))
            |> Seq.filter (String.IsNullOrWhiteSpace >> not)
            |> Seq.map (fun line ->
                match Json.deserialize<ResolverSet.Outcome> line with
                | Ok outcome -> outcome
                | Error error -> failwith $"bad outcome line: {error}")
            |> List.ofSeq

        let after = ResolverSet.rescore before
        let saved, rescored = ResolverSet.summarise before, ResolverSet.summarise after
        printfn "%s: %d outcomes" (Path.GetFileName(Path.TrimEndingDirectorySeparator folder)) before.Length

        printfn
            "  accuracy %d/%d -> %d/%d; rejected ops %d -> %d"
            saved.Accuracy.Hits
            saved.Accuracy.Of
            rescored.Accuracy.Hits
            rescored.Accuracy.Of
            saved.RejectedOps
            rescored.RejectedOps

        for (kind, was), (_, now) in List.zip saved.ByLabel rescored.ByLabel do
            printfn "  %-20s %d/%d -> %d/%d" kind was.Hits was.Of now.Hits now.Of

        for old, fresh in List.zip before after do
            for (label, was), (_, now) in List.zip old.Results fresh.Results do
                if was <> now then
                    printfn "  flip r%d %-22s %b -> %b  %s" old.Repeat label was now old.Item.Input

        0
    | "labelled-rescore" :: run :: _ ->
        // A saved Interpreter run rescored with this build's code checks and rules (Labelled.rescore; no model).
        let folder = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)

        let before =
            File.ReadLines(Path.Combine(folder, "outcomes.jsonl"))
            |> Seq.filter (String.IsNullOrWhiteSpace >> not)
            |> Seq.map (fun line ->
                match Json.deserialize<Labelled.Outcome> line with
                | Ok outcome -> outcome
                | Error error -> failwith $"bad outcome line: {error}")
            |> List.ofSeq

        let after = Labelled.rescore before

        let readable (outcomes: Labelled.Outcome list) =
            let summary = Labelled.summarise outcomes

            {| Accuracy = Stats.format summary.Accuracy
               FalseRefusal = Stats.format summary.FalseRefusal
               ImpossibleAccepted = Stats.format summary.ImpossibleAccepted
               ByClass = summary.ByClass |> List.map (fun (labelClass, ratio) -> $"{labelClass}: {Stats.format ratio}") |}

        let changed =
            List.zip before after
            |> List.filter (fun (old, fresh) -> old.Correct <> fresh.Correct)
            |> List.map (fun (old, fresh) ->
                {| Input = old.Item.Input
                   Label = old.Item.Label
                   Was = old.Correct
                   Now = fresh.Correct
                   Got = fresh.Actions |> List.map (fun action -> Json.serialize action.Kind) |})

        let report =
            {| Run = Path.GetFileName folder
               Before = readable before
               After = readable after
               Changed = changed
               StillAccepted =
                after
                |> List.filter (fun outcome -> outcome.Item.Label = "refuse" && not outcome.Correct)
                |> List.map _.Item.Input
                |> List.countBy id |}

        let json = JsonSerializer.Serialize(report, Runner.reportOptions)
        File.WriteAllText(Path.Combine(folder, "rescore-labelled.json"), json)
        printfn "%s" json
        0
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

        wait (
            Images.draw
                repoRoot
                from
                label
                (flag "--reseed" rest)
                (flag "--style" rest)
                (flag "--scenarios" rest)
                (flag "--pages" rest)
        )
    | "images" :: "judge" :: run :: rest ->
        let folder = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)
        let repeats = flag "--repeats" rest |> Option.map int |> Option.defaultValue 1
        wait (Images.judge repoRoot folder repeats (flag "--as" rest) (flag "--scenarios" rest) (flag "--pages" rest))
    // The story-quality judge (docs/evals.md "Story-quality judge"): needs qwen/qwen3.8-27b loaded alone in LM Studio.
    | "judge-story" :: run :: rest ->
        let folder = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)
        let repeats = flag "--repeats" rest |> Option.map int |> Option.defaultValue 1
        use http = new Net.Http.HttpClient(Timeout = TimeSpan.FromMinutes 5.0)

        wait (
            StoryJudge.run
                folder
                repeats
                (flag "--as" rest)
                (flag "--scenarios" rest)
                (flag "--seeds" rest)
                http
                (ModelGuard.aloneGuard StoryJudge.judgeModel StoryJudge.judgeContext ModelGuard.readLoaded)
        )
    // The voice eval (docs/evals.md "Voice"): a saved story's audio, transcribed by the sidecar (POST /transcribe).
    | "voice" :: storyFolder :: rest ->
        wait (
            VoiceEval.run
                repoRoot
                storyFolder
                (flag "--voice" rest |> Option.map Uri |> Option.defaultValue Speech.defaultAddress)
                (flag "--out" rest)
        )
    | "images" :: "sheets" :: run :: rest ->
        let folder = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)
        Images.sheets folder (flag "--as" rest)
    | "images" :: "compare" :: baseRuns :: newRun :: rest -> Images.compare repoRoot baseRuns newRun (flag "--as" rest)
    | "images" :: "calibrate" :: run :: rest when (List.contains "--sweep" rest || (flag "--threshold" rest).IsSome) ->
        Images.calibrationReport
            repoRoot
            run
            (flag "--as" rest)
            (flag "--threshold" rest
             |> Option.map (fun text -> Double.Parse(text, Globalization.CultureInfo.InvariantCulture)))
    | "images" :: "calibrate" :: run :: rest -> Images.calibrate repoRoot run (flag "--as" rest)
    // Ryan's portrait labels (#114): a page on 127.0.0.1 that saves to evals/images/calibration-portraits.json.
    | "images" :: "label" :: run :: rest ->
        let folder = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)

        // Only the frozen sample's yes and no answers leave the page; the label file is resumed, never dropped.
        match Images.source folder, Images.readCalibrationFile (Images.calibrationFile repoRoot) with
        | Ok source, Ok frozen ->
            wait (
                PortraitLabels.run
                    source
                    (List.contains "--all" rest)
                    frozen
                    (flag "--out" rest |> Option.defaultValue (Images.portraitLabelsFile repoRoot))
                    (flag "--port" rest |> Option.map int |> Option.defaultValue PortraitLabels.defaultPort)
                    (not (List.contains "--no-open" rest))
            )
        | Error error, _
        | _, Error error ->
            eprintfn "%s" error
            2
    // An unknown --set is an error, never a silent run of the main set.
    | "labelled" :: rest when (flag "--set" rest |> Option.exists (fun set -> set.StartsWith "fight-orders")) ->
        // `--set fight-orders` (dev items) or `--set fight-orders-blind`.
        match
            FightOrders.setName (
                flag "--set" rest
                |> Option.map (fun set -> set.Substring("fight-orders".Length).TrimStart('-'))
                |> Option.filter ((<>) "")
            )
        with
        | Ok set -> wait (fightOrders set rest)
        | Error error ->
            eprintfn "%s" error
            2
    | "labelled" :: rest ->
        match Labelled.setName (flag "--set" rest) with
        | Ok set -> wait (labelled set rest)
        | Error error ->
            eprintfn "%s" error
            2
    | "ask-labelled" :: rest -> wait (askLabelled rest)
    // Spike #178: the focused check questions on a labelled Interpreter set (main, confirm or adversarial).
    | "focused" :: rest ->
        match Labelled.setName (flag "--set" rest) with
        | Ok set -> wait (focused set rest)
        | Error error ->
            eprintfn "%s" error
            2
    // Spike #178: a saved focused run's arms and report again (no model), at another roll threshold if given.
    | "focused-report" :: run :: rest ->
        let runsDir = Path.Combine(repoRoot, "evals", "runs")
        let folder = Path.Combine(runsDir, Compare.resolve runsDir run)
        let records = FocusedChecks.loadRecords (Path.Combine(folder, "focused.jsonl"))

        let threshold =
            flag "--threshold" rest |> Option.map float |> Option.defaultValue FocusedChecks.threshold

        let label = flag "--label" rest |> Option.defaultValue $"rescored-t{threshold:F2}"

        let settings =
            let path = Path.Combine(folder, "settings.json")

            if File.Exists path then
                Some(JsonDocument.Parse(File.ReadAllText path).RootElement.Clone())
            else
                None

        let set =
            let path = Path.Combine(folder, "set.txt")
            if File.Exists path then File.ReadAllText path else "?"

        writeFocusedArms (DateTime.Now.ToString("yyyyMMdd-HHmmss")) label set threshold settings records
        0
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
        // The rolling chronicle (#29) during play, as the server writes it; `--no-chronicle` for the arm without.
        let chronicle = not (rest |> List.contains "--no-chronicle")
        // The DM's notebook and the fail-forward note (#30): off unless asked for, so a plain run is the head arm.
        match Runner.difficultyOf (flag "--difficulty" rest) with
        | Error error ->
            eprintfn "%s" error
            2
        | Ok difficulty ->
            let arm: Runner.Arm =
                { WornNote = worn
                  Chronicle = chronicle
                  Notebook = rest |> List.contains "--notebook"
                  FailForward = rest |> List.contains "--fail-forward"
                  // Retrieval (#31): off unless asked for.
                  Recall = rest |> List.contains "--recall"
                  // A story difficulty (#154): none unless asked for.
                  Difficulty = difficulty }

            wait (Runner.run repoRoot set seeds label arm)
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

        File.WriteAllText(
            Path.Combine(folder, "interpretation.schema.json"),
            Schema.forType<RPGGen.Core.Interpretation> ids
        )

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
                Schema.forType<RPGGen.Core.Interpretation>(Schema.Ids.ofWorld fixtureWorld)
            )

        0
    | _ ->
        eprintfn
            "usage: RPGGen.Eval probe | play [--record <folder> | --script <file> | --skirmish [--record <folder>]] | labelled [--set confirm|owner|fight-orders|fight-orders-blind] [--repeats N] [--label L] | resolver-labelled [--set confirm|falls] [--repeats N] [--label L] | ask-labelled [--repeats N] [--label L] | focused [--set confirm|adversarial] [--repeats N] [--label L] [--limit N] | focused-report <run> [--threshold P] [--label L] | run <set> [--seeds N] [--label L] [--no-worn-note] [--no-chronicle] [--notebook] [--fail-forward] [--recall] [--difficulty gentle|normal|hard] | rescore <run> [--out <file>] | latency <run>[,<run>...] [--budgets <file>] | quiz <run> [--label L] [--every N] [--without-chronicle] [--recall] | recall <run> [--lexical] [--floors] [--label L] | judge-story <run> [--repeats N] [--as NAME] [--scenarios a,b] [--seeds 1,2] | voice <story folder> [--out <file>] [--voice <url>] | dump <folder> | illustrate <story folder> [--pages 1-3] | images draw [--set dev | --from <run> [--seed N]] [--label L] [--reseed T] [--style KEY] [--scenarios a,b] [--pages 0-3] | images judge <run> [--repeats N] [--as NAME] [--scenarios a,b] [--pages 1] | images sheets <run or story folder> [--as NAME] | images compare <base>[,<base>] <new> [--as NAME] | images calibrate <run> [--as NAME] [--sweep | --threshold P] | images label <run> [--all] [--out <file>] [--port N] [--no-open] | compare <base>[,<base>...] <new>[,<new>...] [--all]"

        2
