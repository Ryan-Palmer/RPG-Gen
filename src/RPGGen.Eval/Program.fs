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

/// The picture cast set (#183; docs/evals.md "Picture cast"): today's name match (no model), or with `--ask` the
/// cast question to the loaded model, `--repeats` times: the question alone, or with `--both` only those the question
/// and the name match both choose (the play default), or with `--tiebreak` that and the tiebreak question where they
/// disagree. `--set confirm`: the blind confirmation set.
let pictureCast (args: string list) =
    task {
        let label = flag "--label" args |> Option.defaultValue "cast"
        let set = flag "--set" args |> Option.defaultValue "cast"
        let ask = List.contains "--ask" args

        let rule, arm =
            if List.contains "--tiebreak" args then Pipeline.Tiebreak, "tiebreak"
            elif List.contains "--both" args then Pipeline.Both, "both"
            else Pipeline.QuestionOnly, "ask"

        let repeats = if ask then flag "--repeats" args |> Option.map int |> Option.defaultValue 2 else 1
        // `--set confirm`: the blind confirmation set (docs/evals.md "Tiebreaker").
        let setFile =
            match flag "--set" args with
            | Some "confirm" -> "cast-confirm.json"
            | _ -> "cast.json"

        let items = PictureCast.load (Path.Combine(repoRoot, "evals", "labelled", setFile))

        match PictureCast.stories repoRoot items with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok stories ->
            match items |> List.collect (PictureCast.problems stories) with
            | _ :: _ as problems ->
                problems |> List.iter (eprintfn "%s")
                return 2
            | [] ->
                let cases = items |> List.map (PictureCast.case stories >> Result.defaultWith failwith)

                let runId = $"""{DateTime.Now.ToString("yyyyMMdd-HHmmss")}-{label}"""
                let folder = Path.Combine(repoRoot, "evals", "runs", runId)

                let! summary =
                    if ask then
                        task {
                            use http = Cassette.httpClient Cassette.Live
                            let engine = Pipeline.create http Llm.defaults
                            let! mode = ModelGuard.detect "before the run"
                            let! model = Runner.loadedModel http
                            let odds = Pipeline.castOdds engine

                            let guarded rule question ct =
                                task {
                                    do! ModelGuard.ensure (ModelGuard.live mode) "before a question"
                                    return! odds rule question ct
                                }

                            printfn
                                "cast run %s: %d items x %d repeats, arm %s; model %A"
                                runId
                                items.Length
                                repeats
                                arm
                                model

                            let! outcomes = PictureCast.run (PictureCast.asking rule guarded) cases repeats

                            return
                                PictureCast.write
                                    folder
                                    runId
                                    set
                                    arm
                                    (Some(ModelGuard.recorded mode))
                                    (Some model)
                                    outcomes
                        }
                    else
                        task {
                            printfn "cast run %s: %d items, name match" runId items.Length
                            let! outcomes = PictureCast.run PictureCast.byName cases 1
                            return PictureCast.write folder runId set "name" None None outcomes
                        }

                printfn "\n%s" (JsonSerializer.Serialize(summary, Runner.reportOptions))
                printfn "written: %s" folder
                return 0
    }

/// The party-move sets (#182, MoveSet): `moves [--set blind] [--repeats N] --label L`, or `moves --probe` (the
/// probe lines' raw odds in both orders; it says STOP when any answer mass is under half).
let movesLabelled (args: string list) =
    task {
        let probing = List.contains "--probe" args
        let repeats = flag "--repeats" args |> Option.map int |> Option.defaultValue 3
        let label = flag "--label" args |> Option.defaultValue (if probing then "moves-probe" else "moves")

        match (if probing then Ok "moves-probe" else MoveSet.setName (flag "--set" args)) with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok set ->
            let items = MoveSet.load (Path.Combine(repoRoot, "evals", "labelled", set + ".json"))

            match (if probing then [] else items |> List.collect MoveSet.problems) with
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

                printfn
                    "moves run %s: set %s, %d items x %d repeats; model %A; mode %s"
                    runId
                    set
                    items.Length
                    (if probing then 1 else repeats)
                    model
                    (ModelGuard.modeName mode)

                if probing then
                    do! ModelGuard.ensure (ModelGuard.live mode) "before the probe"
                    let! lines = MoveSet.probe engine items (printfn "%s")

                    for line in lines do
                        File.AppendAllText(Path.Combine(folder, "probe.jsonl"), Json.serialize line + "\n")

                    let low =
                        lines
                        |> List.filter (fun line -> line.Counted && line.LeastMass < RPGGen.Core.PartyMove.leastMass)

                    let flips = lines |> List.filter _.Flipped

                    printfn
                        "probe: %d lines, %d with answer mass under %.1f, %d order flips"
                        lines.Length
                        low.Length
                        RPGGen.Core.PartyMove.leastMass
                        flips.Length

                    if not low.IsEmpty then
                        printfn
                            "STOP: answer mass under half on %s"
                            (low |> List.map (fun line -> $"{line.Item.Id} {line.Question}") |> String.concat ", ")

                    printfn "written: %s" folder
                    return (if low.IsEmpty then 0 else 1)
                else
                    let! outcomes = MoveSet.run (ModelGuard.live mode) engine items repeats (printfn "%s")

                    for outcome in outcomes do
                        File.AppendAllText(Path.Combine(folder, "outcomes.jsonl"), Json.serialize outcome + "\n")

                    let summary = MoveSet.summarise outcomes
                    let seconds = outcomes |> List.map _.Seconds

                    let report =
                        {| RunId = runId
                           Set = set
                           Repeats = repeats
                           Settings = ModelGuard.recorded mode
                           Summary = summary
                           Readable =
                            {| Right = Stats.format summary.Right
                               ByLabel =
                                summary.ByLabel |> List.map (fun (name, ratio) -> $"{name}: {Stats.format ratio}")
                               FalseMoves = Stats.format summary.FalseMoves
                               LeftRecall = Stats.format summary.LeftRecall
                               Destination = Stats.format summary.Destination
                               FalseMoveItems = Stats.format summary.FalseMoveItems
                               LeftRecallItems = Stats.format summary.LeftRecallItems
                               DestinationItems = Stats.format summary.DestinationItems
                               EveryOrderRule =
                                $"recall {Stats.format summary.LeftRecallEveryOrder}, false left {Stats.format summary.FalseMovesEveryOrder}"
                               LeftFlips = Stats.format summary.LeftFlips
                               WhereFlips = Stats.format summary.WhereFlips
                               LeastMass = summary.LeastMass
                               SecondsP50 = Stats.median seconds
                               SecondsP95 = Stats.percentile 0.95 seconds |} |}

                    File.WriteAllText(
                        Path.Combine(folder, "summary.json"),
                        JsonSerializer.Serialize(report, Runner.reportOptions)
                    )

                    printfn "\n%s" (JsonSerializer.Serialize(report.Readable, Runner.reportOptions))
                    printfn "written: %s" folder
                    return 0
    }

/// `set`: the set file's name (ResolverSet.setName).
/// The rulings set (#181, docs/design/rulings-questions.md): each item's ruling by its words and by its question
/// (`Pipeline.askRuling`). `--words`: the words alone, no model (the baseline). `--cure`: ask the cure question too
/// (play never asks it, Ryan 12 Dec; without the flag Lay on Hands items score the words in both arms).
let rulingsLabelled (args: string list) =
    task {
        let repeats = flag "--repeats" args |> Option.map int |> Option.defaultValue 3
        let label = flag "--label" args |> Option.defaultValue "rulings"
        let cure = List.contains "--cure" args

        let setFile =
            match flag "--set" args with
            | Some set -> $"rulings-{set}.json"
            | None -> "rulings.json"

        let items =
            if List.contains "--probe" args then
                RulingsSet.probes
            else
                RulingsSet.load (Path.Combine(repoRoot, "evals", "labelled", setFile))

        match RulingsSet.problems items with
        | _ :: _ as problems ->
            problems |> List.iter (eprintfn "%s")
            return 2
        | [] when List.contains "--words" args ->
            RulingsSet.lines (RulingsSet.wordsOnly items) |> List.iter (printfn "%s")
            return 0
        | [] ->
            use http = Cassette.httpClient Cassette.Live
            let engine = Pipeline.create http Llm.defaults
            let runId = $"""{DateTime.Now.ToString("yyyyMMdd-HHmmss")}-{label}"""
            let folder = Path.Combine(repoRoot, "evals", "runs", runId)
            Directory.CreateDirectory folder |> ignore
            let! mode = ModelGuard.detect "before the run"
            let! model = Runner.loadedModel http
            printfn "rulings run %s (%s): %d items x %d repeats; model %A" runId setFile items.Length repeats model

            let ask world (action: RPGGen.Core.PlannedAction) =
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before a ruling question: {action.Intent}"
                    return! Pipeline.askRulingWith cure engine world action Threading.CancellationToken.None
                }

            let! outcomes = RulingsSet.run ask items repeats (printfn "%s")

            if List.contains "--probe" args then
                for outcome in outcomes do
                    printfn "%s: %s" outcome.Item.Ruling (RulingsSet.oddsText outcome.Odds)


            for outcome in outcomes do
                File.AppendAllText(Path.Combine(folder, "outcomes.jsonl"), Json.serialize outcome + "\n")

            let report =
                {| RunId = runId
                   Repeats = repeats
                   Settings = ModelGuard.recorded mode
                   Summary = RulingsSet.summarise outcomes |}

            File.WriteAllText(
                Path.Combine(folder, "summary.json"),
                JsonSerializer.Serialize(report, Runner.reportOptions)
            )

            printfn ""
            RulingsSet.lines outcomes |> List.iter (printfn "%s")
            printfn "written: %s" folder
            return 0
    }

/// A play script's inputs: one per line, blank lines skipped.
let private scriptLines (file: string) =
    File.ReadAllLines file
    |> Array.map _.Trim()
    |> Array.filter (fun line -> line <> "")
    |> List.ofArray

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
    // A one-off script on the compass opening (or, with --skirmish, the skirmish's beach with two wolves): one input
    // per line (not an eval; for checking a flow by eye).
    | [ "play"; "--script"; file ] -> wait (Play.run Cassette.Live stories [] (scriptLines file))
    | [ "play"; "--skirmish"; "--script"; file ] ->
        wait (Play.run Cassette.Live stories Samples.skirmishSetup (scriptLines file))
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
    | "images" :: "calibrate" :: run :: rest when
        (List.contains "--sweep" rest || (flag "--threshold" rest).IsSome)
        && File.Exists(
            Faults.runSetFile (if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run))
        )
        ->
        // A planted-fault run (#114, docs/evals.md "Planted faults"): only the fault lines, which keep each story
        // folder apart (the usual sweep's answers merge a planted portrait with its twin).
        let folder = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)

        match Faults.calibrateLines repoRoot folder (flag "--as" rest) with
        | Ok lines ->
            lines |> List.iter (printfn "%s")
            0
        | Error error ->
            eprintfn "%s" error
            2
    | "images" :: "calibrate" :: run :: rest when (List.contains "--sweep" rest || (flag "--threshold" rest).IsSome) ->
        Images.calibrationReport
            repoRoot
            run
            (flag "--as" rest)
            (flag "--threshold" rest
             |> Option.map (fun text -> Double.Parse(text, Globalization.CultureInfo.InvariantCulture)))
    | "images" :: "calibrate" :: run :: rest -> Images.calibrate repoRoot run (flag "--as" rest)
    // Planted faults (#114; docs/evals.md "Planted faults"): draw evals/images/faults.json through ComfyUI.
    | "images" :: "faults" :: "draw" :: rest ->
        wait (Faults.draw repoRoot (flag "--label" rest |> Option.defaultValue "faults"))
    // The label page for a planted-fault run: no "no" target is shown.
    | "images" :: "label" :: run :: rest when List.contains "--faults" rest ->
        let folder = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)

        match Images.source folder with
        | Ok source ->
            wait (
                Faults.label
                    source
                    (flag "--out" rest |> Option.defaultValue (Images.portraitLabelsFile repoRoot))
                    (flag "--port" rest |> Option.map int |> Option.defaultValue PortraitLabels.defaultPort)
                    (not (List.contains "--no-open" rest))
            )
        | Error error ->
            eprintfn "%s" error
            2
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
    | "moves" :: rest -> wait (movesLabelled rest)
    | "cast" :: rest -> wait (pictureCast rest)
    | "rulings" :: rest -> wait (rulingsLabelled rest)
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
            "usage: RPGGen.Eval probe | play [--record <folder> | --script <file> | --skirmish [--record <folder>]] | labelled [--set confirm|owner|fight-orders|fight-orders-blind] [--repeats N] [--label L] | resolver-labelled [--set confirm|falls] [--repeats N] [--label L] | ask-labelled [--repeats N] [--label L] | moves [--set blind] [--probe] [--repeats N] [--label L] | run <set> [--seeds N] [--label L] [--no-worn-note] [--no-chronicle] [--notebook] [--fail-forward] [--recall] [--difficulty gentle|normal|hard] | rescore <run> [--out <file>] | latency <run>[,<run>...] [--budgets <file>] | quiz <run> [--label L] [--every N] [--without-chronicle] [--recall] | recall <run> [--lexical] [--floors] [--label L] | judge-story <run> [--repeats N] [--as NAME] [--scenarios a,b] [--seeds 1,2] | voice <story folder> [--out <file>] [--voice <url>] | dump <folder> | illustrate <story folder> [--pages 1-3] | images draw [--set dev | --from <run> [--seed N]] [--label L] [--reseed T] [--style KEY] [--scenarios a,b] [--pages 0-3] | images judge <run> [--repeats N] [--as NAME] [--scenarios a,b] [--pages 1] | images sheets <run or story folder> [--as NAME] | images compare <base>[,<base>] <new> [--as NAME] | images calibrate <run> [--as NAME] [--sweep | --threshold P] | images label <run> [--all] [--out <file>] [--port N] [--no-open] | compare <base>[,<base>...] <new>[,<new>...] [--all]"

        2
