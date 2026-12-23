/// The `places` command: what a place is, for the map (PlaceSet, #349).
module RPGGen.Eval.PlacesCommand

open System.Diagnostics
open System.IO
open System.Text.Json
open RPGGen.Engine

/// `places [--set blind] [--repeats N] --label L`: prints and saves ids and kinds, never a place's words.
let run (set: string) (repeats: int) (label: string) =
    task {
        let items = PlaceSet.load (Path.Combine(Context.repoRoot, "evals", "places", set + ".json"))
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, RunsRoot.runId label)
        Directory.CreateDirectory folder |> ignore
        let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
        let! mode = ModelGuard.detect "before the run"
        printfn "places: set %s, %d places x %d; mode %s" set items.Length repeats (ModelGuard.modeName mode)
        let clock = Stopwatch.StartNew()
        let! outcomes = PlaceSet.run (ModelGuard.live mode) engine items repeats
        let secondsEach = clock.Elapsed.TotalSeconds / float outcomes.Length

        for outcome in outcomes do
            Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome

        let marks = PlaceSet.marks outcomes

        let missed =
            outcomes
            |> List.filter (PlaceSet.right >> not)
            |> List.map (fun outcome ->
                let said = outcome.Said |> Option.map string |> Option.defaultValue "no answer"
                let wanted = outcome.Wanted |> List.map string |> String.concat " or "
                $"{outcome.Id}: {said}, wanted {wanted}")
            |> List.countBy id
            |> List.map (fun (line, count) -> $"{line} (x{count})")

        let report =
            {| Set = set
               Repeats = repeats
               Settings = ModelGuard.recorded mode
               Marks = marks
               SecondsEach = secondsEach
               Missed = missed |}

        File.WriteAllText(Path.Combine(folder, "summary.json"), JsonSerializer.Serialize(report, Runner.reportOptions))
        missed |> List.iter (printfn "  %s")

        for mark in marks do
            printfn "%s  %-50s %s" (if mark.Passed then "pass" else "FAIL") mark.Name mark.Found

        printfn "%.2f s for each place; written: %s" secondsEach folder
        return 0
    }
