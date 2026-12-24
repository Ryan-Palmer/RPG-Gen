/// The `shots` command: saved pages' shot lines written again by the shot call (ShotSet, #371).
module RPGGen.Eval.ShotsCommand

open System.IO
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open FsToolkit.ErrorHandling
open RPGGen.Engine

/// The first 40 tuning pages, the next 40, or the frozen stories.
type Pages =
    | Tune
    | TuneAgain
    | Gate

let private stories (gate: bool) =
    if gate then
        Images.readSet (Path.Combine(Context.repoRoot, "evals", "images", "dev.jsonl"))
    else
        ShotSet.tuningRuns
        |> List.traverseResultM (fun run ->
            Images.readSet (Path.Combine(RunsRoot.find Context.repoRoot run, "pages.jsonl")))
        |> Result.map List.concat

/// `shots [--set tune2|gate] --label L`: `lines.jsonl` (old and new line of each page), `pages.jsonl` for the gate (the stories
/// with the new lines, for `images draw --from`), `summary.json`. Prints no page's words.
let run (set: Pages) (label: string) =
    task {
        let gate = set.IsGate

        match stories gate with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok stories ->
            let runId = RunsRoot.runId label
            let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
            Directory.CreateDirectory folder |> ignore
            use http = Cassette.httpClient (Cassette.Record(Path.Combine(folder, "replies")))
            let engine = Shared.create http Llm.defaults
            let! mode = ModelGuard.detect "before the run"
            let cases = if gate then ShotSet.gate stories else ShotSet.tuning set.IsTuneAgain stories
            printfn "shots run %s: %d pages; mode %s" runId cases.Length (ModelGuard.modeName mode)

            let write seen narration last =
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) "before a page"
                    return! ShotStep.write engine seen narration last CancellationToken.None
                }

            // As play asks them: an opening has no cast question.
            let about number seen shot =
                task {
                    let! chosen =
                        if number = 0 then
                            Task.FromResult None
                        else
                            SideQuestions.castChoice (SideQuestions.castOdds engine) seen shot CancellationToken.None
                            |> Task.map fst

                    let! setting =
                        SideQuestions.askSetting (SideQuestions.settingOdds engine) seen shot CancellationToken.None

                    return chosen, setting
                }

            let chained (before: ShotSet.Case) (case: ShotSet.Case) =
                not gate || (before.Scenario = case.Scenario && before.Seed = case.Seed)

            let! outcomes = ShotSet.run write about chained cases (printfn "%s")
            outcomes |> List.iter (Jsonl.append (Path.Combine(folder, "lines.jsonl")))

            if gate then
                ShotSet.redrawn stories outcomes |> List.iter (Jsonl.append (Path.Combine(folder, "pages.jsonl")))

            let report =
                {| RunId = runId
                   Set =
                    (match set with
                     | Tune -> "tune"
                     | TuneAgain -> "tune2"
                     | Gate -> "gate")
                   Settings = ModelGuard.recorded mode
                   Summary = ShotSet.summarise outcomes |}

            let text = JsonSerializer.Serialize(report, Runner.reportOptions)
            File.WriteAllText(Path.Combine(folder, "summary.json"), text)
            printfn "\n%s\nwritten: %s" text folder
            return 0
    }
