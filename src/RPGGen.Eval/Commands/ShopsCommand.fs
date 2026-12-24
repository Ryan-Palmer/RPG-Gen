/// The `shops` command: the sets for the question what a person sells (#328, docs/design/trade-1b.md section 3).
module RPGGen.Eval.ShopsCommand

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let private items (set: string) = ShopSet.load (Path.Combine(Context.repoRoot, "evals", "shops")) set

/// `--check`: how many people of each kind. No model.
let check (set: string) =
    for sells, count in items set |> List.countBy _.Sells |> List.sort do
        printfn "%s %-10s %d" set sells count

    0

/// Prints ids and counts only: a blind set stays unread.
let run (set: string) (repeats: int) (label: string) =
    task {
        let items = items set
        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let runId = RunsRoot.runId label
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
        Directory.CreateDirectory folder |> ignore
        let! mode = ModelGuard.detect "before the run"
        printfn "shops run %s (%s): %d people x %d" runId set items.Length repeats

        let ask: ShopStep.Ask =
            fun rule question words ct ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) "before a shop question"
                    return! ShopStep.asker engine rule question words ct
                }

        let! outcomes =
            ShopSet.run ask items repeats (fun outcome -> Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome)

        let marks = ShopSet.marks outcomes
        let otherKind = ShopSet.otherKind outcomes

        File.WriteAllText(
            Path.Combine(folder, "summary.json"),
            JsonSerializer.Serialize(
                {| RunId = runId
                   Set = set
                   Repeats = repeats
                   Commit = BuildStamp.current.Commit
                   Settings = ModelGuard.recorded mode
                   Marks = marks
                   OtherKind = otherKind |},
                Runner.reportOptions
            )
        )

        for mark in marks do
            printfn
                "%s  %-52s %s  %s"
                (if mark.Passed then "pass" else "FAIL")
                mark.Name
                (Stats.format mark.Found)
                (String.concat " " mark.Misses)

        printfn "      a shop of another kind: %d  %s" otherKind.Length (String.concat " " otherKind)
        printfn "written: %s" folder
        return 0
    }
