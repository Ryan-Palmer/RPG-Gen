/// The `rescore` commands: a saved run scored again with this build's code (no model).
module RPGGen.Eval.RescoreCommand

open System
open System.IO
open System.Text.Json
open FsToolkit.ErrorHandling
open RPGGen.Engine
open RPGGen.Eval.Scorecard

/// A run's pages, one per line of its pages.jsonl.
let private savedPages (folder: string) =
    File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
    |> Array.toList
    |> List.mapi (fun index line ->
        Json.deserialize<SavedPage> line |> Result.mapError (sprintf "line %d: %s" (index + 1)))
    |> List.sequenceResultM

/// ((scenario, seed), (turn failures, transport retries)) in the original scorecard's order.
let private originalCounts (folder: string) =
    let path = Path.Combine(folder, "scorecard.json")

    if not (File.Exists path) then
        []
    else
        use doc = JsonDocument.Parse(File.ReadAllText path)

        match doc.RootElement with
        | Prop "Stories" stories ->
            [ for story in stories.EnumerateArray() do
                  let metrics = story.GetProperty "Metrics"

                  (story.GetProperty("Scenario").GetString() |> string, story.GetProperty("Seed").GetInt32()),
                  (metrics.GetProperty("TurnFailures").GetInt32(), metrics.GetProperty("TransportRetries").GetInt32()) ]
        | _ -> []

/// Every story of the original scorecard, a failed opening too (no pages, #140), then any story with pages the
/// scorecard does not list; each scored again from its saved pages.
let private storyRuns (saved: SavedPage list) (counted: ((string * int) * (int * int)) list) =
    let pages =
        saved
        |> List.groupBy (fun line -> line.Scenario, line.Seed)
        |> List.map (fun (key, lines) -> key, lines |> List.map _.Page)

    let counts = Map.ofList counted
    let pagesOf = Map.ofList pages
    let keys = (counted |> List.map fst) @ (pages |> List.map fst) |> List.distinct

    keys
    |> List.map (fun (scenario, seed) ->
        let failures, retries = counts.TryFind(scenario, seed) |> Option.defaultValue (0, 0)
        let story = pagesOf.TryFind(scenario, seed) |> Option.defaultValue []

        ({ Scenario = scenario
           Seed = seed
           Metrics = Metrics.ofStory story failures retries }
        : StoryRun))

let private printXp (metrics: Metrics.StoryMetrics list) =
    let xp = Scorecard.xp metrics

    printfn
        "  XP %d (round pages %d), %.0f per member per story, stories with XP %d, level-ups %d"
        xp.Gained
        xp.FromRounds
        xp.PerMemberPerStory
        xp.StoriesWithXp
        xp.LevelUps

let private printNotebook (metrics: Metrics.StoryMetrics list) =
    let notebook = Scorecard.notebook metrics

    printfn
        "  notebook: plot steps %d (missing %d), scenes answered %d, clock steps %d (filled %d, stopped %d), complications %d, clues found %d, secrets earned %d/%d, secret leaks %d/%d pages, note echoes %d"
        notebook.PlotSteps
        notebook.MissingPlotSteps
        notebook.ScenesAnswered
        notebook.ClockSteps
        notebook.ClocksFilled
        notebook.ClocksStopped
        notebook.Complications
        notebook.CluesFound
        notebook.SecretsEarned
        notebook.Secrets
        notebook.SecretLeaks.Hits
        notebook.SecretLeaks.Of
        notebook.NoteEchoes.Hits

let private printThreads (metrics: Metrics.StoryMetrics list) =
    let threads = Scorecard.threads metrics

    printfn
        "  threads: opened %d, closed %d, callbacks %d (of %d turn pages), longest unlinked run %d (outside safe places %d)"
        threads.ThreadsOpened
        threads.ThreadsClosed
        threads.Callbacks
        (metrics |> List.sumBy _.Pages)
        threads.LongestUnlinkedRun
        threads.LongestUnlinkedOutsideSafe

let private printArc (metrics: Metrics.StoryMetrics list) =
    let arc = Scorecard.arc metrics

    printfn
        "  arc: %d arcs, acts ended %d (at turn pages %A), beats reached %d, opened %d, lost %d, cast due %d, bound %d, near misses %d, pushes %d, revisions %A (mean edits %.1f), throughline mid-act %d, places judged %d (safe %d), safe pages %d, closed %d, leak pages %A"
        arc.Arcs
        arc.ActsEnded
        arc.ActEnds
        arc.BeatsReached
        arc.BeatsOpened
        arc.BeatsLost
        arc.CastDue
        arc.CastBound
        arc.NearMisses.Length
        arc.Pushes
        arc.Revisions
        arc.MeanEdits
        arc.ThroughlineMidAct
        arc.PlacesJudged
        arc.PlacesSafe
        arc.SafePages
        arc.Closed
        arc.ArcLeakPages

    arc.NearMisses |> List.iter (printfn "    near miss %s")

let private printSticky (metrics: Metrics.StoryMetrics list) =
    let sticky = Scorecard.sticky metrics

    printfn
        "  sticky DCs: target questions %d, %d checks tied (things %d, ways %d, the place %d, people and creatures %d), DCs set %d, kept %d (changed %d), forgotten %d, retries %d"
        sticky.TargetQuestions
        sticky.AgainstChecks
        sticky.TiedThings
        sticky.TiedWays
        sticky.TiedPlaces
        sticky.TiedPeople
        sticky.DcsSet
        sticky.DcsKept
        sticky.DcsChanged
        sticky.DcsForgotten
        sticky.Retries

let private printSoak (turnFailures: int) (violations: int) (metrics: Metrics.StoryMetrics list) =
    let soak = Scorecard.soak metrics

    printfn
        "  soak: turn failures %d, invariant violations %d, stories under %d pages %d; by window of %d turn pages (stories, breaks per page, re-creations, echo, unknown names, first rejections, length ok):"
        turnFailures
        violations
        soak.SoakPages
        soak.ShortStories
        Metrics.soakWindow

    for window in soak.Windows do
        printfn
            "    pages %3d-%3d  %d  %.2f  %.1f%%  %.1f%%  %.1f%%  %.1f%%  %.1f%%"
            window.FirstPage
            (window.FirstPage + Metrics.soakWindow - 1)
            window.Stories
            window.ViolationsPerPage
            (100.0 * window.Recreations.Rate)
            (100.0 * window.EchoMean)
            (100.0 * window.UnknownNames.Rate)
            (100.0 * window.OpRejectionFirst.Rate)
            (100.0 * window.LengthOk.Rate)

    match soak.Drift with
    | Some drift ->
        printfn
            "    drift (window %d - window %d, points): breaks per page %+.2f, re-creations %+.1f, echo %+.1f, unknown names %+.1f, first rejections %+.1f, length ok %+.1f"
            drift.To
            drift.From
            drift.ViolationsPerPage
            (100.0 * drift.Recreations)
            (100.0 * drift.EchoMean)
            (100.0 * drift.UnknownNames)
            (100.0 * drift.OpRejectionFirst)
            (100.0 * drift.LengthOk)
    | None -> printfn "    drift: fewer than two full windows"

/// The headline, the rejections and the failed rolls, then each section's line.
let private printSummary (runId: string) (output: string) (runs: StoryRun list) =
    let overall = Scorecard.overall runs
    let metrics = runs |> List.map _.Metrics
    let recreations = overall.Recreations

    printfn
        "%s: %d stories, %d pages; Recreations %d/%d pages (%.1f%%), stories with one %d; calm pages %d, hostile created on them %d, of them people %d; repetition across %.1f%% within %.1f%%; stalls %d (%d pages, %d stories), stuck pages %d, longest stuck run %d (every turn page); pages in safe places %d, outside them stuck %d, stalls %d, longest run %d; written %s"
        runId
        overall.Stories
        overall.Pages
        recreations.Hits
        recreations.Of
        (100.0 * recreations.Rate)
        overall.RecreationStories
        overall.CalmPages
        overall.CalmHostileCreated
        overall.CalmHostilePeople
        (100.0 * overall.RepetitionAcross.Rate)
        (100.0 * overall.RepetitionWithin.Rate)
        overall.Stalls
        overall.StalledPages.Hits
        overall.StallStories
        overall.StuckPages.Hits
        overall.LongestStuckRun
        overall.SafePageShare.Hits
        overall.StuckOutsideSafe.Hits
        overall.StallsOutsideSafe
        overall.LongestStuckRunOutsideSafe
        output

    printXp metrics

    let first = overall.OpRejectionFirst
    let repairs = overall.RepairRate

    printfn
        "  first-attempt rejections %d/%d (%.1f%%), repair pages %d/%d (%.1f%%); by kind:"
        first.Hits
        first.Of
        (100.0 * first.Rate)
        repairs.Hits
        repairs.Of
        (100.0 * repairs.Rate)

    for kind in overall.FirstRejectedByKind do
        printfn "    %3d  %s" kind.Count kind.Kind

    let failedStuck = overall.FailedStuck

    printfn
        "  failed-roll pages that change nothing %d/%d (%.1f%%)"
        failedStuck.Hits
        failedStuck.Of
        (100.0 * failedStuck.Rate)

    printNotebook metrics
    printSticky metrics
    printThreads metrics
    printArc metrics
    printSoak overall.TurnFailures overall.InvariantViolations.Length metrics

/// `rescore <run> [--out <file>]`: the story metrics recomputed from a saved run's pages with the current code
/// (no model calls), written to `output` (by default `rescore.json` beside the original scorecard, which is left
/// alone). Failures and retries are not in the pages; they come from the original scorecard. Fails on runs whose
/// pages no longer read as `Page` (then `spikes/phase1/recreations.fsx` is the instrument for re-creations).
let story (folder: string) (output: string) =
    let saved = savedPages folder
    let counted = originalCounts folder

    match saved with
    | Error error ->
        eprintfn
            "rescore: %s does not read as the current Page type (%s); use spikes/phase1/*.fsx for old runs"
            folder
            error

        2
    | Ok saved ->
        let runs = storyRuns saved counted
        let runId = Path.GetFileName(Path.TrimEndingDirectorySeparator folder)

        let rescored =
            {| RunId = runId
               Rescored = RunsRoot.stamp ()
               GitCommit = BuildStamp.current.Commit
               Overall = Scorecard.overall runs
               ByScenario =
                runs
                |> List.groupBy _.Scenario
                |> List.map (fun (name, stories) ->
                    {| Scenario = name
                       Metrics = Scorecard.overall stories |}) |}

        File.WriteAllText(output, JsonSerializer.Serialize(rescored, Runner.reportOptions))
        printSummary runId output runs
        0

/// A saved fight orders run (outcomes.jsonl) rescored with this build's scorer (no model).
let fightOrders (folder: string) (out: string option) =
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

/// A saved Resolver run's outcomes.
let private resolverOutcomes (folder: string) =
    File.ReadLines(Path.Combine(folder, "outcomes.jsonl"))
    |> Seq.filter (String.IsNullOrWhiteSpace >> not)
    |> Seq.map (fun line ->
        match Json.deserialize<ResolverSet.Outcome> line with
        | Ok outcome -> outcome
        | Error error -> failwith $"bad outcome line: {error}")
    |> List.ofSeq

/// A saved Resolver run rescored with this build's code (ResolverSet.rescore; no model): saved and rescored results
/// side by side, by label kind, then every label that flips.
let resolver (folder: string) =
    let before = resolverOutcomes folder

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

/// `resolver-rescore <run> --without <net>` (#260): the run's first answers replayed with every net on and with `net`
/// off (ResolverSet.ablate; no model): accuracy both ways, how many answers the net changed, what it changed and every
/// label that flips. Nothing is written to the run's folder.
let ablate (folder: string) (net: ResolverSet.Net) =
    let ablated = ResolverSet.ablate net (resolverOutcomes folder)

    let ratio (results: (string * bool) list) =
        Stats.format (Stats.ratio (results |> List.filter snd |> List.length) results.Length)

    let fired = ablated |> List.filter _.Fired

    printfn
        "%s: %d first answers, net %A off: accuracy %s -> %s; the net changed %d answers"
        (Path.GetFileName(Path.TrimEndingDirectorySeparator folder))
        ablated.Length
        net
        (ratio (ablated |> List.collect _.On))
        (ratio (ablated |> List.collect _.Off))
        fired.Length

    for answer in fired do
        let on, off = answer.Changed

        printfn
            "  fired r%d on %s | off %s  %s"
            answer.Outcome.Repeat
            (Json.serialize on)
            (Json.serialize off)
            answer.Outcome.Item.Input

        for (label, was), (_, now) in List.zip answer.On answer.Off do
            if was <> now then
                printfn "    flip %-22s %b -> %b" label was now

    0

/// A saved Interpreter run rescored with this build's code checks and rules (Labelled.rescore; no model).
let labelled (folder: string) =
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
