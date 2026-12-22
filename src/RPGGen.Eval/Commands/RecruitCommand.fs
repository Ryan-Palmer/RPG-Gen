/// The `recruit` command: how willing each person of a recruit set is to join (#224, RecruitSet), by play's own question.
module RPGGen.Eval.RecruitCommand

open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

let run (set: string) (repeats: int) (label: string) =
    task {
        let items = RecruitSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", set + ".json"))
        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let! mode = ModelGuard.detect "before the run"
        let! model = Runner.loadedModel http
        let runId = RunsRoot.runId label
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
        Directory.CreateDirectory folder |> ignore
        printfn "recruit run %s: set %s, %d items x %d repeats; model %A" runId set items.Length repeats model

        let! answers =
            [ for repeat in 1..repeats do
                  for item in items -> repeat, item ]
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun (repeat, item) ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) "before a question"
                    let! answer = CompanionStep.askWilling engine item.Known CancellationToken.None
                    let tier = Recruit.tier answer.Odds

                    Jsonl.append
                        (Path.Combine(folder, "outcomes.jsonl"))
                        {| Item = item
                           Repeat = repeat
                           Tier = tier
                           LeastMass = MoveSet.leastMass Recruit.words answer.Odds
                           Odds = answer.Odds |}

                    return item, tier
                })
            |> TaskSeq.toListAsync

        let summary = RecruitSet.summarise answers

        let report =
            {| RunId = runId
               Set = set
               Repeats = repeats
               Settings = ModelGuard.recorded mode
               Summary = summary
               Readable =
                {| Right = Stats.format summary.Right
                   RightEager = Stats.format summary.RightEager
                   RightPersuadable = Stats.format summary.RightPersuadable
                   RightUnwilling = Stats.format summary.RightUnwilling
                   Opposite = summary.Opposite
                   Eager = Stats.format summary.Eager
                   Unwilling = Stats.format summary.Unwilling |} |}

        File.WriteAllText(Path.Combine(folder, "summary.json"), JsonSerializer.Serialize(report, Runner.reportOptions))
        printfn "\n%s\nwritten: %s" (JsonSerializer.Serialize(report.Readable, Runner.reportOptions)) folder
        return 0
    }
