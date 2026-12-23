/// The `strays` command (#319, StraySet): play's own two questions about someone made without a stat block, by each
/// person or animal of a set.
module RPGGen.Eval.StraysCommand

open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

let run (set: string) (repeats: int) (label: string) =
    task {
        let labelled = Path.Combine(Context.repoRoot, "evals", "labelled")

        let items =
            if set = "people" then
                StraySet.people labelled
            else
                StraySet.load (Path.Combine(labelled, set + ".json"))

        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let! mode = ModelGuard.detect "before the run"
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, RunsRoot.runId label)
        Directory.CreateDirectory folder |> ignore
        printfn "strays %s, %d items x %d: %s" set items.Length repeats folder

        let! answers =
            [ for repeat in 1..repeats do
                  for item in items -> repeat, item ]
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun (repeat, item) ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before {item.Id}"
                    let! nature = CompanionStep.askNature engine item.Person CancellationToken.None

                    let! block, _ =
                        if item.Animal then
                            CompanionStep.likeness engine item.Person CancellationToken.None
                        else
                            Tasks.Task.FromResult(None, [])

                    let read: StraySet.Read =
                        { Animal = CompanionCheck.isAnimal nature.Odds
                          Block = block }

                    Jsonl.append
                        (Path.Combine(folder, "outcomes.jsonl"))
                        {| Id = item.Id
                           Name = item.Person.Name
                           Animal = item.Animal
                           Repeat = repeat
                           Read = read
                           Odds = nature.Odds
                           Seconds = nature.Calls |> List.sumBy _.Seconds |}

                    return item, read
                })
            |> TaskSeq.toListAsync

        let summary = StraySet.summarise answers

        let report =
            {| Set = set
               Repeats = repeats
               Settings = ModelGuard.recorded mode
               Animals = Stats.format summary.Animals
               FalseAnimals = Stats.format summary.FalseAnimals
               Blocks = Stats.format summary.Blocks
               Wrong = summary.Wrong |}

        let text = JsonSerializer.Serialize(report, Runner.reportOptions)
        File.WriteAllText(Path.Combine(folder, "summary.json"), text)
        printfn "%s\nwritten: %s" text folder
        return 0
    }
