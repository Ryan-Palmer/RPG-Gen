/// The `moves` command: the moves set.
module RPGGen.Eval.MovesCommand

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

/// `moves [--set gate|blind] [--repeats N] --label L`: who had left the place, asked as play asks it (MoveSet).
let run (set: string) (repeats: int) (label: string) =
    task {
        let items = MoveSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", set + ".json"))

        match items |> List.collect MoveSet.problems with
        | _ :: _ as problems ->
            problems |> List.iter (eprintfn "%s")
            return 2
        | [] ->
            use http = Cassette.httpClient Cassette.Live
            let engine = Shared.create http Llm.defaults
            let runId = RunsRoot.runId label
            let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
            Directory.CreateDirectory folder |> ignore
            let! mode = ModelGuard.detect "before the run"
            let! model = Runner.loadedModel http

            printfn
                "moves run %s: set %s, %d items x %d repeats; model %A; mode %s"
                runId
                set
                items.Length
                repeats
                model
                (ModelGuard.modeName mode)

            let! outcomes = MoveSet.run (ModelGuard.live mode) engine items repeats (printfn "%s")

            for outcome in outcomes do
                Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome

            let summary = MoveSet.summarise outcomes
            let seconds = outcomes |> List.map _.Seconds

            let report =
                {| RunId = runId
                   Set = set
                   Repeats = repeats
                   Settings = ModelGuard.recorded mode
                   Summary = summary
                   Readable =
                    {| NewFalseMoves = Stats.format summary.NewFalseMoves
                       FalseLines = Stats.format summary.FalseLines
                       TrueMovesLost = Stats.format summary.TrueMovesLost
                       MissedMovesFound = Stats.format summary.MissedMovesFound
                       OneHeroRight = Stats.format summary.OneHeroRight
                       FalseMovesUndone = Stats.format summary.FalseMovesUndone
                       Right = Stats.format summary.Right
                       RightBefore = Stats.format summary.RightBefore
                       FoundMovesPlaced = Stats.format summary.FoundMovesPlaced
                       FalseMoves = Stats.format summary.FalseMoves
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
