/// The `companions` command: the companions sets (#224, CompanionSet) put through the app's own questions.
module RPGGen.Eval.CompanionsCommand

open System
open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

/// The questions' answer for one item, in the labels' words, the least answer mass of any order asked, and the odds of
/// every order asked, in order (saved so a near miss can be told from a clear wrong answer).
let private answer (engine: Shared.Engine) (item: CompanionSet.Item) =
    task {
        let ct = CancellationToken.None

        if not item.Companion then
            let! joined = CompanionStep.askJoined engine item.Who item.Beat ct
            let text = if CompanionCheck.isYes joined.Odds then "join" else "no"
            // Nothing asked: code settled it, so no order lacked an answer.
            let mass = if joined.Odds.IsEmpty then 1.0 else MoveSet.leastMass CompanionCheck.yesNo joined.Odds

            return text, mass, joined.Odds
        else
            let! parted = CompanionStep.askParted engine item.Who item.Beat ct
            let mass = MoveSet.leastMass CompanionCheck.yesNo parted.Odds

            if not (CompanionCheck.isYes parted.Odds) then
                return "stay", mass, parted.Odds
            else
                let! terms = CompanionStep.askTerms engine item.Who item.Beat ct

                // Play reads unclear terms as a stranger's; here they earn no credit.
                let text =
                    CompanionCheck.partingTerms terms.Odds
                    |> Option.map _.ToLowerInvariant()
                    |> Option.defaultValue "unclear"
                    |> fun terms -> $"left:{terms}"

                return text, min mass (MoveSet.leastMass CompanionCheck.terms terms.Odds), parted.Odds @ terms.Odds
    }

/// `companions --set class`: the class play picks for each person who joins, against the classes a fair player accepts.
let private runClasses (repeats: int) (label: string) =
    task {
        let items =
            CompanionSet.loadClasses (Path.Combine(Context.repoRoot, "evals", "labelled", "companions-class.json"))

        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let! mode = ModelGuard.detect "before the run"
        let! model = Runner.loadedModel http
        let runId = RunsRoot.runId label
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
        Directory.CreateDirectory folder |> ignore
        printfn "companions run %s: set class, %d items x %d repeats; model %A" runId items.Length repeats model

        let! picks =
            [ for repeat in 1..repeats do
                  for item in items -> repeat, item ]
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun (repeat, item) ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) "before a question"

                    let! pick, _ =
                        CompanionStep.calling
                            engine
                            (CompanionPrompts.callingUser item.Name item.Concept item.Visual item.Description item.Beat)
                            CancellationToken.None

                    let right = CompanionSet.classRight item pick
                    let accept = String.concat "/" item.Accept
                    let answer = pick |> Option.defaultValue "none"
                    printfn "  r%d %s %s -> %s %s" repeat item.Id accept answer (if right then "ok" else "WRONG")

                    Jsonl.append
                        (Path.Combine(folder, "outcomes.jsonl"))
                        {| Item = item
                           Repeat = repeat
                           Pick = pick |}

                    return item, right
                })
            |> TaskSeq.toListAsync

        // An item counts once, by its worst repeat, as in the other sets.
        let byItem = picks |> List.groupBy fst |> List.map (snd >> List.forall snd)

        let report =
            {| RunId = runId
               Set = "companions-class"
               Repeats = repeats
               Settings = ModelGuard.recorded mode
               Accepted = Stats.format (Stats.ratio (byItem |> List.filter id |> List.length) byItem.Length) |}

        File.WriteAllText(Path.Combine(folder, "summary.json"), JsonSerializer.Serialize(report, Runner.reportOptions))
        printfn "\naccepted: %s\nwritten: %s" report.Accepted folder
        return 0
    }

let private runPages (set: string) (repeats: int) (label: string) =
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
                        let! text, mass, odds = answer engine item

                        let outcome: CompanionSet.Outcome =
                            { Item = item
                              Repeat = repeat
                              Answer = text
                              LeastMass = mass
                              Odds = odds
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
                       Betrayals = Stats.format summary.Betrayals
                       BetrayalsAsFriends = Stats.format summary.BetrayalsAsFriends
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

/// `companions [--set blind|play|class] [--repeats N] --label L`. `set`: the set file's name (CompanionSet.setName).
let run (set: string) (repeats: int) (label: string) =
    if set = "companions-class" then runClasses repeats label else runPages set repeats label
