/// The `sales` command: the sale sets (SaleSet, #274).
module RPGGen.Eval.SalesCommand

open System.IO
open System.Text.Json
open RPGGen.Engine

let private items (set: string) = SaleSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", set + ".json"))

/// `sales --check`: how many lines of each kind the play code would ask about (no model). Ids only.
let check (set: string) =
    for kind, lines in items set |> List.groupBy _.Kind do
        let missed = lines |> List.filter (SaleSet.found >> not) |> List.map _.Id
        printfn "%s: asked about %d of %d; not asked: %A" kind (lines.Length - missed.Length) lines.Length missed

    0

/// `sales [--set blind] [--repeats N] --label L`: each line put to the model as play asks it. Prints and saves ids and
/// odds, never a line's text.
let run (set: string) (repeats: int) (label: string) =
    task {
        let items = items set
        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let runId = RunsRoot.runId label
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
        Directory.CreateDirectory folder |> ignore
        let! mode = ModelGuard.detect "before the run"

        printfn
            "sales run %s: set %s, %d items x %d repeats; mode %s"
            runId
            set
            items.Length
            repeats
            (ModelGuard.modeName mode)

        let! outcomes = SaleSet.run (ModelGuard.live mode) engine items repeats (printfn "%s")

        for outcome in outcomes do
            Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome

        let summary = SaleSet.summarise outcomes

        let report =
            {| RunId = runId
               Set = set
               Repeats = repeats
               Settings = ModelGuard.recorded mode
               Summary = summary
               Readable =
                {| SalesCaught = Stats.format summary.SalesCaught
                   ByShape =
                    summary.SalesCaughtByShape |> List.map (fun (shape, ratio) -> $"{shape}: {Stats.format ratio}")
                   PaymentsTurned = Stats.format summary.PaymentsTurned
                   NeitherTurned = Stats.format summary.NeitherTurned
                   NotAsked = summary.NotAsked
                   Wrong = summary.Wrong
                   SecondsP50 = Stats.median (outcomes |> List.map _.Seconds) |} |}

        File.WriteAllText(Path.Combine(folder, "summary.json"), JsonSerializer.Serialize(report, Runner.reportOptions))
        printfn "\n%s" (JsonSerializer.Serialize(report.Readable, Runner.reportOptions))
        printfn "written: %s" folder
        return 0
    }
