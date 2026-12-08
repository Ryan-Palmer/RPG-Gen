module RPGGen.Eval.Program

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

/// The nearest folder at or above `d` holding RPGGen.slnx (else the current directory).
[<TailCall>]
let rec private findRoot (d: DirectoryInfo) =
    if File.Exists(Path.Combine(d.FullName, "RPGGen.slnx")) then d.FullName
    else
        match d.Parent with
        | null -> Directory.GetCurrentDirectory()
        | p -> findRoot p

let repoRoot = findRoot (DirectoryInfo(Directory.GetCurrentDirectory()))

let private flag (name: string) (args: string list) =
    args |> List.pairwise |> List.tryFind (fun (a, _) -> a = name) |> Option.map snd

let labelled (args: string list) =
    task {
        let repeats = flag "--repeats" args |> Option.map int |> Option.defaultValue 3
        let label = flag "--label" args |> Option.defaultValue "labelled"
        // --set confirm: the confirmation set (docs/evals.md), run only to confirm a change chosen on the main set.
        let set =
            match flag "--set" args with
            | Some "confirm" -> "interpreter-confirm"
            // --set owner: fresh, unseen items on whose thing a his/her/their names (8 Dec), for the owner guard.
            | Some "owner" -> "interpreter-owner"
            | _ -> "interpreter"

        let items = Labelled.load (Path.Combine(repoRoot, "evals", "labelled", set + ".json"))
        use http = Cassette.httpClient Cassette.Live
        let engine = Pipeline.create http Llm.defaults
        let runId = $"""{DateTime.Now.ToString("yyyyMMdd-HHmmss")}-{label}"""
        let folder = Path.Combine(repoRoot, "evals", "runs", runId)
        Directory.CreateDirectory folder |> ignore
        printfn "labelled run %s: %d items x %d repeats; model %A" runId items.Length repeats (Runner.loadedModel http)
        let! outcomes = Labelled.run engine items repeats (printfn "%s")

        for o in outcomes do
            File.AppendAllText(Path.Combine(folder, "outcomes.jsonl"), Json.serialize o + "\n")

        let summary = Labelled.summarise outcomes
        let opts = JsonSerializerOptions(Json.options)
        opts.WriteIndented <- true
        opts.NumberHandling <- Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals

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
                   ByClass = summary.ByClass |> List.map (fun (k, r) -> $"{k}: {Stats.format r}") |}
               Misses =
                outcomes
                |> List.filter (fun o -> not o.Correct)
                |> List.map (fun o -> {| Input = o.Item.Input; Label = o.Item.Label; Got = o.Actions |> List.map (fun a -> Json.serialize a.Kind) |}) |}

        let json = JsonSerializer.Serialize(report, opts)
        File.WriteAllText(Path.Combine(folder, "summary.json"), json)
        printfn "\n%s" (JsonSerializer.Serialize(report.Readable, opts))
        printfn "written: %s" folder
        return 0
    }

let resolverLabelled (args: string list) =
    task {
        let repeats = flag "--repeats" args |> Option.map int |> Option.defaultValue 3
        let label = flag "--label" args |> Option.defaultValue "resolver"
        // --set confirm: the Resolver confirmation set, run only to confirm a change chosen on the main set.
        let set =
            match flag "--set" args with
            | Some "confirm" -> "resolver-confirm"
            | Some other -> failwith $"unknown set {other}"
            | None -> "resolver"

        let items = ResolverSet.load (Path.Combine(repoRoot, "evals", "labelled", set + ".json"))
        use http = Cassette.httpClient Cassette.Live
        let engine = Pipeline.create http Llm.defaults
        let runId = $"""{DateTime.Now.ToString("yyyyMMdd-HHmmss")}-{label}"""
        let folder = Path.Combine(repoRoot, "evals", "runs", runId)
        Directory.CreateDirectory folder |> ignore
        printfn "resolver labelled run %s: %d items x %d repeats; model %A" runId items.Length repeats (Runner.loadedModel http)
        let! outcomes = ResolverSet.run engine items repeats (printfn "%s")

        for o in outcomes do
            File.AppendAllText(Path.Combine(folder, "outcomes.jsonl"), Json.serialize o + "\n")

        let summary = ResolverSet.summarise outcomes
        let opts = JsonSerializerOptions(Json.options)
        opts.WriteIndented <- true
        opts.NumberHandling <- Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals

        let report =
            {| RunId = runId
               Set = "resolver"
               Repeats = repeats
               Summary = summary
               Readable =
                {| Accuracy = Stats.format summary.Accuracy
                   ByLabel = summary.ByLabel |> List.map (fun (k, r) -> $"{k}: {Stats.format r}") |}
               Misses =
                outcomes
                |> List.collect (fun o ->
                    o.Results
                    |> List.filter (snd >> not)
                    |> List.map (fun (l, _) ->
                        {| Input = o.Item.Input; Label = l; Beat = o.Beat; Ops = o.Ops |> List.map Json.serialize |})) |}

        File.WriteAllText(Path.Combine(folder, "summary.json"), JsonSerializer.Serialize(report, opts))
        printfn "\n%s" (JsonSerializer.Serialize(report.Readable, opts))
        printfn "written: %s" folder
        return 0
    }

[<EntryPoint>]
let main argv =
    let stories = Path.Combine(repoRoot, "stories")
    let args = List.ofArray argv
    let wait (t: Threading.Tasks.Task<int>) = t.GetAwaiter().GetResult()

    match args with
    | [ "probe" ] -> wait (Probe.run ())
    | [ "play" ] -> wait (Play.run Cassette.Live stories Play.script)
    | [ "play"; "--record"; folder ] -> wait (Play.run (Cassette.Record folder) stories Play.script)
    // A one-off script on the compass opening: one input per line (not an eval; for checking a flow by eye).
    | [ "play"; "--script"; file ] ->
        let lines = File.ReadAllLines file |> Array.map _.Trim() |> Array.filter (fun l -> l <> "") |> List.ofArray
        wait (Play.run Cassette.Live stories lines)
    | "compare" :: baseRuns :: newRuns :: rest ->
        // Per-item comparison of labelled runs (Interpreter or Resolver); comma-joined runs are pooled per side.
        Compare.run (Path.Combine(repoRoot, "evals", "runs")) baseRuns newRuns (rest |> List.contains "--all")
    | "labelled" :: rest -> wait (labelled rest)
    | "resolver-labelled" :: rest -> wait (resolverLabelled rest)
    | "run" :: set :: rest ->
        let seeds = flag "--seeds" rest |> Option.map int |> Option.defaultValue 3
        let label = flag "--label" rest |> Option.defaultValue set
        let worn = not (rest |> List.contains "--no-worn-note")
        wait (Runner.run repoRoot set seeds label worn)
    | [ "dump"; folder ] ->
        // The sample world after its opening, its state slice, and the model schemas (for prompt experiments).
        let events =
            match RPGGen.Core.Setup.opening Samples.compass with
            | Ok e -> e
            | Error e -> failwithf "%A" e

        let w = RPGGen.Core.Evolve.fold RPGGen.Core.Evolve.empty events
        let ids = Schema.Ids.ofWorld w
        Directory.CreateDirectory folder |> ignore
        File.WriteAllText(Path.Combine(folder, "slice.txt"), Prompts.stateSlice w [])
        File.WriteAllText(Path.Combine(folder, "interpretation.schema.json"), Schema.forType<RPGGen.Core.Interpretation> ids)
        File.WriteAllText(Path.Combine(folder, "resolution.schema.json"), Schema.forType<RPGGen.Core.Resolution> ids)
        File.WriteAllText(Path.Combine(folder, "interpreter.txt"), Prompts.interpreter)

        // The labelled-set fixtures too, one folder each.
        for name in [ "compass-beach"; "bell-steps"; "greyhollow-gate"; "tam-nets" ] do
            let fw = Fixtures.world name
            let sub = Path.Combine(folder, name)
            Directory.CreateDirectory sub |> ignore
            File.WriteAllText(Path.Combine(sub, "slice.txt"), Prompts.stateSlice fw [])
            File.WriteAllText(Path.Combine(sub, "interpretation.schema.json"), Schema.forType<RPGGen.Core.Interpretation> (Schema.Ids.ofWorld fw))

        0
    | _ ->
        eprintfn "usage: RPGGen.Eval probe | play [--record <folder> | --script <file>] | labelled [--set confirm] [--repeats N] [--label L] | resolver-labelled [--set confirm] [--repeats N] [--label L] | run <set> [--seeds N] [--label L] [--no-worn-note] | dump <folder> | compare <base>[,<base>...] <new>[,<new>...] [--all]"
        2
