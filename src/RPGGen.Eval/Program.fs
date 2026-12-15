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

/// `set`: the set file's name (Labelled.setName).
let labelled (set: string) (repeats: int) (label: string) =
    task {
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
let fightOrders (set: string) (repeats: int) (label: string) =
    task {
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
let askLabelled (repeats: int) (label: string) =
    task {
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

/// The downed-acting set (#115; docs/evals.md "Downed acting"): the downed question on each frozen narration,
/// `repeats` times, with YES counts by label at each threshold.
let downed (label: string) (repeats: int) =
    task {
        let items = DownedSet.load (Path.Combine(repoRoot, "evals", "labelled", "downed.json"))
        let runId = $"""{DateTime.Now.ToString("yyyyMMdd-HHmmss")}-{label}"""
        let folder = Path.Combine(repoRoot, "evals", "runs", runId)
        use http = Cassette.httpClient Cassette.Live
        let engine = Pipeline.create http Llm.defaults
        let! mode = ModelGuard.detect "before the run"
        let! model = Runner.loadedModel http
        let odds = Pipeline.downedOdds engine

        let guarded rule question ct =
            task {
                do! ModelGuard.ensure (ModelGuard.live mode) "before a question"
                return! odds rule question ct
            }

        printfn "downed run %s: %d items x %d repeats; model %A" runId items.Length repeats model
        let! outcomes = DownedSet.run guarded items repeats
        DownedSet.write folder runId (ModelGuard.recorded mode) model outcomes |> ignore
        printfn "written: %s" folder
        return 0
    }

/// The picture cast set (#183; docs/evals.md "Picture cast"): today's name match (no model), or with `--ask` the
/// cast question to the loaded model, `--repeats` times: the question alone, or with `--both` only those the question
/// and the name match both choose (the play default), or with `--tiebreak` that and the tiebreak question where they
/// disagree. `--set confirm`: the blind confirmation set.
/// `set`: "cast" or "confirm" (the blind confirmation set, docs/evals.md "Tiebreaker"). `ask`: the rule and arm name
/// when the question is asked.
let pictureCast (label: string) (set: string) (ask: (Pipeline.CastRule * string) option) (repeats: int) =
    task {
        let setFile = if set = "confirm" then "cast-confirm.json" else "cast.json"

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
                    match ask with
                    | Some(rule, arm) ->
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
                    | None ->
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
/// `set`: the set file's name (MoveSet.setName, or "moves-probe" when probing).
let movesLabelled (probing: bool) (set: string) (repeats: int) (label: string) =
    task {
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
                    lines |> List.filter (fun line -> line.Counted && line.LeastMass < RPGGen.Core.PartyMove.leastMass)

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
                           ByLabel = summary.ByLabel |> List.map (fun (name, ratio) -> $"{name}: {Stats.format ratio}")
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
/// `setFile`: the set's file name. `probe`: the probe items in place of the set. `words`: the words alone, no model.
let rulingsLabelled (setFile: string) (probe: bool) (words: bool) (cure: bool) (repeats: int) (label: string) =
    task {
        let items =
            if probe then
                RulingsSet.probes
            else
                RulingsSet.load (Path.Combine(repoRoot, "evals", "labelled", setFile))

        match RulingsSet.problems items with
        | _ :: _ as problems ->
            problems |> List.iter (eprintfn "%s")
            return 2
        | [] when words ->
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

            if probe then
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

let resolverLabelled (set: string) (repeats: int) (label: string) =
    task {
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

/// A run folder: a path as given, else a name under evals/runs.
let private runFolder (run: string) = if Directory.Exists run then run else Path.Combine(repoRoot, "evals", "runs", run)

/// A model guard that fired mid-run ends the command with exit 3.
let private wait (work: Threading.Tasks.Task<int>) =
    try
        work.GetAwaiter().GetResult()
    with ModelGuard.ModelChanged message ->
        eprintfn "ERROR: %s" message
        3

/// Rename a cassette's entries to the current key of their recorded requests (after a change to Cassette.key).
let private rekey (folder: string) =
    match Cassette.rekey folder with
    | Ok renames ->
        for oldName, newName in renames do
            printfn "%s -> %s" oldName newName

        printfn "%d of %d entries renamed" renames.Length (Directory.GetFiles(folder, "*.json").Length)
        0
    | Error error ->
        eprintfn "rekey failed, nothing renamed: %s" error
        1

/// A saved fight orders run (outcomes.jsonl) rescored with this build's scorer (no model).
let private fightOrdersRescore (folder: string) (out: string option) =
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

    out |> Option.iter (fun out -> File.WriteAllText(out, json))
    printfn "%s" json
    0

/// A saved Resolver run rescored with this build's code (ResolverSet.rescore; no model): saved and rescored results
/// side by side, by label kind, then every label that flips.
let private resolverRescore (folder: string) =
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

/// A saved Interpreter run rescored with this build's code checks and rules (Labelled.rescore; no model).
let private labelledRescore (folder: string) =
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

/// `images calibrate`: with `--sweep` or `--threshold`, the threshold report, or for a planted-fault run (#114,
/// docs/evals.md "Planted faults") only the fault lines, which keep each story folder apart (the usual sweep's answers
/// merge a planted portrait with its twin); without either, the calibration itself.
let private calibrate (run: string) (judgedName: string option) (sweep: bool) (threshold: float option) =
    if not (sweep || threshold.IsSome) then
        Images.calibrate repoRoot run judgedName
    elif File.Exists(Faults.runSetFile (runFolder run)) then
        match Faults.calibrateLines repoRoot (runFolder run) judgedName with
        | Ok lines ->
            lines |> List.iter (printfn "%s")
            0
        | Error error ->
            eprintfn "%s" error
            2
    else
        Images.calibrationReport repoRoot run judgedName threshold

/// `images label`: Ryan's portrait labels (#114), a page on 127.0.0.1 that saves to
/// evals/images/calibration-portraits.json; with `--faults`, the label page for a planted-fault run (no "no" target
/// is shown).
let private labelPortraits
    (folder: string)
    (faults: bool)
    (all: bool)
    (out: string option)
    (port: int option)
    openPage
    =
    let out = out |> Option.defaultValue (Images.portraitLabelsFile repoRoot)
    let port = port |> Option.defaultValue PortraitLabels.defaultPort

    if faults then
        match Images.source folder with
        | Ok source -> wait (Faults.label source out port openPage)
        | Error error ->
            eprintfn "%s" error
            2
    else
        // Only the frozen sample's yes and no answers leave the page; the label file is resumed, never dropped.
        match Images.source folder, Images.readCalibrationFile (Images.calibrationFile repoRoot) with
        | Ok source, Ok frozen -> wait (PortraitLabels.run source all frozen out port openPage)
        | Error error, _
        | _, Error error ->
            eprintfn "%s" error
            2

/// The sample world after its opening, its state slice, and the model schemas (for prompt experiments).
let private dump (folder: string) =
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

/// The work a parsed command line names, not yet started: every flag is read and every value checked here, so a bad
/// line stops before anything touches a model, a file or a service (it only looks whether a run name is a folder).
let private work (parsed: Args.Parsed) : Result<unit -> int, string> =
    let text name = Args.text name parsed
    let has name = Args.has name parsed
    let count name fallback = Args.number name parsed |> Option.defaultValue fallback
    let stories = Path.Combine(repoRoot, "stories")

    match parsed.Spec.Words, parsed.Arguments with
    | [ "probe" ], [] -> Ok(fun () -> wait (Probe.run ()))
    | [ "play" ], [] ->
        // The `skirmish` cassette's story (#99): two wolves on the beach and a fight played to its end. `--script`: a
        // one-off script on that opening, one input per line (not an eval; for checking a flow by eye).
        let setup, script =
            if has "--skirmish" then Samples.skirmishSetup, Samples.skirmishScript else [], Play.script

        match text "--record", text "--script" with
        | Some _, Some _ -> Error "--record and --script do not go together"
        | Some folder, None -> Ok(fun () -> wait (Play.run (Cassette.Record folder) stories setup script))
        | None, Some file -> Ok(fun () -> wait (Play.run Cassette.Live stories setup (scriptLines file)))
        | None, None -> Ok(fun () -> wait (Play.run Cassette.Live stories setup script))
    | [ "labelled" ], [] ->
        let repeats = count "--repeats" 3
        let label = text "--label"

        match text "--set" with
        // `--set fight-orders` (dev items), or `--set fight-orders-blind` and the like.
        | Some set when set.StartsWith "fight-orders" ->
            FightOrders.setName (Some(set.Substring("fight-orders".Length).TrimStart('-')) |> Option.filter ((<>) ""))
            |> Result.map (fun set -> fun () -> wait (fightOrders set repeats (label |> Option.defaultValue set)))
        // An unknown --set is an error, never a silent run of the main set.
        | set ->
            Labelled.setName set
            |> Result.map (fun set -> fun () -> wait (labelled set repeats (label |> Option.defaultValue "labelled")))
    | [ "resolver-labelled" ], [] ->
        let repeats = count "--repeats" 3
        let label = text "--label" |> Option.defaultValue "resolver"

        ResolverSet.setName (text "--set")
        |> Result.map (fun set -> fun () -> wait (resolverLabelled set repeats label))
    | [ "ask-labelled" ], [] ->
        let repeats = count "--repeats" 3
        let label = text "--label" |> Option.defaultValue "ask"
        Ok(fun () -> wait (askLabelled repeats label))
    | [ "moves" ], [] ->
        // `--probe`: the probe lines' raw odds in both orders (it says STOP when any answer mass is under half).
        let probing = has "--probe"
        let repeats = count "--repeats" 3
        let label = text "--label" |> Option.defaultValue (if probing then "moves-probe" else "moves")

        (if probing then Ok "moves-probe" else MoveSet.setName (text "--set"))
        |> Result.map (fun set -> fun () -> wait (movesLabelled probing set repeats label))
    | [ "cast" ], [] ->
        // The picture cast set (#183): the name match alone (no model), or with `--ask` the cast question: alone, with
        // `--both` combined with the name match (the play default), or with `--tiebreak` that and the tiebreak question.
        let ask =
            if not (has "--ask") then None
            elif has "--tiebreak" then Some(Pipeline.Tiebreak, "tiebreak")
            elif has "--both" then Some(Pipeline.Both, "both")
            else Some(Pipeline.QuestionOnly, "ask")

        let repeats = if ask.IsSome then count "--repeats" 2 else 1
        let label = text "--label" |> Option.defaultValue "cast"

        match text "--set" |> Option.defaultValue "cast" with
        | _ when ask.IsNone && (has "--both" || has "--tiebreak" || (Args.number "--repeats" parsed).IsSome) ->
            Error "--both, --tiebreak and --repeats need --ask"
        | "cast"
        | "confirm" as set -> Ok(fun () -> wait (pictureCast label set ask repeats))
        | other -> Error $"unknown cast set '{other}' (use confirm, or no --set for the main set)"
    | [ "downed" ], [] ->
        // The downed-acting set (#115): the downed question on frozen round-page narrations.
        let label = text "--label" |> Option.defaultValue "downed"
        Ok(fun () -> wait (downed label (count "--repeats" 2)))
    | [ "rulings" ], [] ->
        // The rulings set (#181): `--words` the words alone (no model); `--cure` asks the cure question too.
        let setFile =
            match text "--set" with
            | Some set -> $"rulings-{set}.json"
            | None -> "rulings.json"

        let label = text "--label" |> Option.defaultValue "rulings"
        let probe, words, cure = has "--probe", has "--words", has "--cure"
        let repeats = count "--repeats" 3
        Ok(fun () -> wait (rulingsLabelled setFile probe words cure repeats label))
    | [ "run" ], [ set ] ->
        Runner.difficultyOf (text "--difficulty")
        |> Result.map (fun difficulty ->
            let arm: Runner.Arm =
                // The rolling chronicle (#29) during play, as the server writes it; `--no-chronicle` for the arm
                // without. The DM's notebook and the fail-forward note (#30) and a story difficulty (#154): off unless asked for, so a plain run is the head arm.
                { WornNote = not (has "--no-worn-note")
                  Chronicle = not (has "--no-chronicle")
                  Notebook = has "--notebook"
                  FailForward = has "--fail-forward"
                  Difficulty = difficulty
                  DownedCheck = Args.fraction "--downed-check" parsed }

            let seeds = count "--seeds" 3
            let label = text "--label" |> Option.defaultValue set
            fun () -> wait (Runner.run repoRoot set seeds label arm))
    | [ "rescore" ], [ run ] ->
        // Story metrics recomputed from a saved run's pages (no model calls); a folder name or a path.
        let folder = runFolder run
        let out = text "--out" |> Option.defaultValue (Path.Combine(folder, "rescore.json"))
        Ok(fun () -> Runner.rescore folder out)
    | [ "fight-orders-rescore" ], [ run ] ->
        let out = text "--out"
        Ok(fun () -> fightOrdersRescore (runFolder run) out)
    | [ "labelled-rescore" ], [ run ] -> Ok(fun () -> labelledRescore (runFolder run))
    | [ "resolver-rescore" ], [ run ] -> Ok(fun () -> resolverRescore (runFolder run))
    | [ "latency" ], [ runs ] ->
        // p50/p95 per stage over saved runs' turn pages against evals/latency-budgets.json (#34; no model).
        let budgets =
            text "--budgets" |> Option.defaultValue (Path.Combine(repoRoot, "evals", "latency-budgets.json"))

        Ok(fun () -> Latency.run (Path.Combine(repoRoot, "evals", "runs")) budgets runs)
    | [ "quiz" ], [ run ] ->
        // The continuity quiz (#29, docs/evals.md) over a saved run's stories; needs LM Studio. `--without-chronicle`:
        // every page's line, as if no entry had been written (the paired arm).
        let label = text "--label" |> Option.defaultValue "quiz"
        let every = count "--every" Quiz.defaultEvery
        let withChronicle = not (has "--without-chronicle")
        Ok(fun () -> wait (Quiz.run repoRoot (runFolder run) label every withChronicle))
    | [ "judge-story" ], [ run ] ->
        // The story-quality judge (docs/evals.md "Story-quality judge"): needs qwen/qwen3.8-27b loaded alone.
        let repeats = count "--repeats" 1
        let judgedName, scenarios, seeds = text "--as", text "--scenarios", text "--seeds"

        Ok(fun () ->
            use http = new Net.Http.HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
            let guard = ModelGuard.aloneGuard StoryJudge.judgeModel StoryJudge.judgeContext ModelGuard.readLoaded
            wait (StoryJudge.run (runFolder run) repeats judgedName scenarios seeds http guard))
    | [ "voice" ], [ storyFolder ] ->
        // The voice eval (docs/evals.md "Voice"): a saved story's audio, transcribed by the sidecar.
        let voice = Args.address "--voice" parsed |> Option.defaultValue Speech.defaultAddress
        let out = text "--out"
        Ok(fun () -> wait (VoiceEval.run repoRoot storyFolder voice out))
    | [ "dump" ], [ folder ] -> Ok(fun () -> dump folder)
    | [ "cassette"; "rekey" ], [ folder ] -> Ok(fun () -> rekey folder)
    // Pictures for a saved story through ComfyUI (127.0.0.1:8188), and a contact sheet in its folder.
    | [ "illustrate" ], [ folder ] ->
        let pages = text "--pages"
        Ok(fun () -> wait (Illustrations.run folder pages))
    // Image evals (docs/evals.md § 3): draw needs ComfyUI, judge needs LM Studio's Gemma 4 with vision.
    | [ "images"; "draw" ], [] ->
        let from =
            match text "--from", text "--set", Args.number "--seed" parsed with
            | Some _, Some _, _ -> Error "--from and --set do not go together"
            | Some run, None, seed -> Ok(Images.StoryRun(runFolder run, seed |> Option.defaultValue 1))
            | None, _, Some _ -> Error "--seed needs --from"
            | None, set, None -> Ok(Images.FrozenSet(set |> Option.defaultValue "dev"))

        let label = text "--label" |> Option.defaultValue "images"

        let reseed, style, scenarios, pages =
            text "--reseed", text "--style", text "--scenarios", text "--pages"

        from
        |> Result.map (fun from -> fun () -> wait (Images.draw repoRoot from label reseed style scenarios pages))
    | [ "images"; "judge" ], [ run ] ->
        let repeats = count "--repeats" 1
        let judgedName, scenarios, pages = text "--as", text "--scenarios", text "--pages"
        Ok(fun () -> wait (Images.judge repoRoot (runFolder run) repeats judgedName scenarios pages))
    | [ "images"; "sheets" ], [ run ] ->
        let judgedName = text "--as"
        Ok(fun () -> Images.sheets (runFolder run) judgedName)
    | [ "images"; "compare" ], [ baseRuns; newRun ] ->
        let judgedName = text "--as"
        Ok(fun () -> Images.compare repoRoot baseRuns newRun judgedName)
    | [ "images"; "calibrate" ], [ run ] ->
        let judgedName, sweep, threshold = text "--as", has "--sweep", Args.fraction "--threshold" parsed

        if sweep && threshold.IsSome then
            Error "--sweep and --threshold do not go together"
        else
            Ok(fun () -> calibrate run judgedName sweep threshold)
    // Planted faults (#114; docs/evals.md "Planted faults"): draw evals/images/faults.json through ComfyUI.
    | [ "images"; "faults"; "draw" ], [] ->
        let label = text "--label" |> Option.defaultValue "faults"
        Ok(fun () -> wait (Faults.draw repoRoot label))
    | [ "images"; "label" ], [ run ] ->
        let faults, all = has "--faults", has "--all"
        let out, port, openPage = text "--out", Args.number "--port" parsed, not (has "--no-open")

        if faults && all then
            Error "--faults and --all do not go together"
        else
            Ok(fun () -> labelPortraits (runFolder run) faults all out port openPage)
    | [ "compare" ], [ baseRuns; newRuns ] ->
        // Per-item comparison of labelled runs (Interpreter or Resolver); comma-joined runs are pooled per side.
        let all = has "--all"
        Ok(fun () -> Compare.run (Path.Combine(repoRoot, "evals", "runs")) baseRuns newRuns all)
    | words, _ -> invalidOp $"""'{String.concat " " words}' has a spec but no work (Program.work)"""

/// A command line checked and turned into its work, not yet started (#192). The tests call it.
let plan (args: string list) : Result<unit -> int, Args.Failure> =
    Args.parse args
    |> Result.bind (fun parsed ->
        work parsed
        |> Result.mapError (fun problem ->
            { Problem = problem
              Usage = Args.usageOf parsed.Spec }))

[<EntryPoint>]
let main argv =
    match plan (List.ofArray argv) with
    | Error failure ->
        eprintfn "ERROR: %s" failure.Problem
        eprintfn "usage:\n%s" failure.Usage
        2
    | Ok start ->
        // Traces to a local viewer only when OTEL_EXPORTER_OTLP_ENDPOINT is set (evals pay nothing otherwise).
        use _tracing =
            match Telemetry.endpointFromEnvironment () with
            | Some endpoint -> Telemetry.export "rpggen-eval" endpoint
            | None ->
                { new IDisposable with
                    member _.Dispose() = () }

        start ()
