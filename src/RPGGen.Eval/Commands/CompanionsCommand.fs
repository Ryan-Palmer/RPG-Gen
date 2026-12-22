/// The `companions` command: the companions sets (#224, CompanionSet) put through the app's own questions.
module RPGGen.Eval.CompanionsCommand

open System
open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

/// The questions' answer for one item, in the labels' words, and the least answer mass of any order asked.
let private answer (engine: Shared.Engine) (item: CompanionSet.Item) =
    task {
        let ct = CancellationToken.None

        if not item.Companion then
            let! joined = CompanionStep.askJoined engine item.Who item.Beat ct
            let text = if CompanionCheck.isYes joined.Odds then "join" else "no"
            return text, MoveSet.leastMass CompanionCheck.yesNo joined.Odds
        else
            let! parted = CompanionStep.askParted engine item.Who item.Beat ct
            let mass = MoveSet.leastMass CompanionCheck.yesNo parted.Odds

            if not (CompanionCheck.isYes parted.Odds) then
                return "stay", mass
            else
                let! terms = CompanionStep.askTerms engine item.Who item.Beat ct

                let text =
                    match CompanionCheck.partingAttitude terms.Odds with
                    | Friendly -> "left:friend"
                    | Indifferent -> "left:stranger"
                    | Hostile -> "left:enemy"

                return text, min mass (MoveSet.leastMass CompanionCheck.terms terms.Odds)
    }

/// `companions [--set blind] [--repeats N] --label L`. `set`: the set file's name (CompanionSet.setName).
let run (set: string) (repeats: int) (label: string) =
    task {
        let items = CompanionSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", set + ".json"))

        match items |> List.collect CompanionSet.problems with
        | _ :: _ as problems ->
            problems |> List.iter (eprintfn "%s")
            return 2
        | [] ->
            use http = Cassette.httpClient Cassette.Live
            let engine = Shared.create http Llm.defaults
            let! mode = ModelGuard.detect "before the run"
            let! model = Runner.loadedModel http
            let runId = RunsRoot.runId label
            let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
            Directory.CreateDirectory folder |> ignore

            printfn
                "companions run %s: set %s, %d items x %d repeats; model %A; mode %s"
                runId
                set
                items.Length
                repeats
                model
                (ModelGuard.modeName mode)

            let! outcomes =
                [ for repeat in 1..repeats do
                      for item in items -> repeat, item ]
                |> TaskSeq.ofList
                |> TaskSeq.mapAsync (fun (repeat, item) ->
                    task {
                        do! ModelGuard.ensure (ModelGuard.live mode) "before a question"
                        let started = Diagnostics.Stopwatch.StartNew()
                        let! text, mass = answer engine item

                        let outcome: CompanionSet.Outcome =
                            { Item = item
                              Repeat = repeat
                              Answer = text
                              LeastMass = mass
                              Seconds = started.Elapsed.TotalSeconds }

                        let mark = if text = item.Label then "ok" else "WRONG"
                        printfn "  r%d %s %s -> %s %s" repeat item.Id item.Label text mark
                        Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome
                        return outcome
                    })
                |> TaskSeq.toListAsync

            let summary = CompanionSet.summarise outcomes
            let seconds = outcomes |> List.map _.Seconds

            let report =
                {| RunId = runId
                   Set = set
                   Repeats = repeats
                   Settings = ModelGuard.recorded mode
                   Summary = summary
                   Readable =
                    {| Joins = Stats.format summary.Joins
                       FalseJoins = Stats.format summary.FalseJoins
                       Partings = Stats.format summary.Partings
                       FalsePartings = Stats.format summary.FalsePartings
                       Terms = Stats.format summary.Terms
                       LeastMass = summary.LeastMass
                       Wrong = summary.Wrong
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
