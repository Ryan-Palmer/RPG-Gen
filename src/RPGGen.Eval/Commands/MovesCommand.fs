/// The `moves` command: the moves set.
module RPGGen.Eval.MovesCommand

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

/// The party-move sets (#182, MoveSet): `moves [--set blind|confirm|blind2] [--repeats N] --label L`, or `moves --probe` (the
/// probe lines' raw odds in both orders; it says STOP when any answer mass is under half).
/// `set`: the set file's name (MoveSet.setName, or "moves-probe" when probing).
let run (probing: bool) (set: string) (repeats: int) (label: string) =
    task {
        let items = MoveSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", set + ".json"))

        match (if probing then [] else items |> List.collect MoveSet.problems) with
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
                (if probing then 1 else repeats)
                model
                (ModelGuard.modeName mode)

            if probing then
                do! ModelGuard.ensure (ModelGuard.live mode) "before the probe"
                let! lines = MoveSet.probe engine items (printfn "%s")

                for line in lines do
                    Jsonl.append (Path.Combine(folder, "probe.jsonl")) line

                let low = lines |> List.filter (fun line -> line.Counted && line.LeastMass < RPGGen.Core.Odds.leastMass)

                let flips = lines |> List.filter _.Flipped

                printfn
                    "probe: %d lines, %d with answer mass under %.1f, %d order flips"
                    lines.Length
                    low.Length
                    RPGGen.Core.Odds.leastMass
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
                        {| Right = Stats.format summary.Right
                           ByLabel = summary.ByLabel |> List.map (fun (name, ratio) -> $"{name}: {Stats.format ratio}")
                           FalseMoves = Stats.format summary.FalseMoves
                           LeftRecall = Stats.format summary.LeftRecall
                           Destination = Stats.format summary.Destination
                           FalseMoveItems = Stats.format summary.FalseMoveItems
                           LeftRecallItems = Stats.format summary.LeftRecallItems
                           DestinationItems = Stats.format summary.DestinationItems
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
