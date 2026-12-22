/// The `ask-labelled` command: the DM's Ask.
module RPGGen.Eval.AskCommand

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

/// The Ask the DM set (#124, docs/evals.md § 1c): each question through the asker (`TableCalls.ask`) on the Server's own
/// prompt and schema for its frozen story, settled as the Server does, then scored (AskSet). `set`: AskSet.setName.
let run (set: string) (repeats: int) (label: string) =
    task {
        let items = AskSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", $"{set}.json"))
        let stories = AskSet.stories Context.repoRoot

        match items |> List.collect (AskSet.problems stories) with
        | _ :: _ as problems ->
            problems |> List.iter (eprintfn "%s")
            return 2
        | [] ->
            use http = Cassette.httpClient Cassette.Live
            let engine = Shared.create http Llm.defaults
            let runId = RunsRoot.runId label
            let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
            let! mode = ModelGuard.detect "before the run"
            let! model = Runner.loadedModel http
            printfn "ask run %s: %d items x %d repeats; model %A" runId items.Length repeats model

            let ask schema prompt =
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) "before a question"
                    return! TableCalls.ask engine schema prompt Threading.CancellationToken.None
                }

            let! outcomes = AskSet.run ask stories items repeats
            let readable = AskSet.write folder runId set repeats (ModelGuard.recorded mode) model outcomes
            printfn "\n%s" (JsonSerializer.Serialize(readable, Runner.reportOptions))
            printfn "written: %s" folder
            return 0
    }
