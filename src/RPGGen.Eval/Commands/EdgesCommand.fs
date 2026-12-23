/// The `edges` command (#398): what a won act in a fight gives, on the seen or the blind set.
module RPGGen.Eval.EdgesCommand

open System.IO
open System.Text.Json
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

let private setFile set =
    let name = if set = "blind" then "edges-blind.json" else "edges.json"
    Path.Combine(Context.repoRoot, "evals", "labelled", name)

/// `check`: the set's own checks, no model.
let run (set: string) (check: bool) (repeats: int) (label: string) =
    task {
        let items = EdgesSet.load (setFile set)

        match EdgesSet.problems items with
        | _ :: _ as problems ->
            problems |> List.iter (eprintfn "%s")
            return 2
        | [] when check ->
            printfn "%d acts: %A" items.Length (items |> List.countBy _.Label)
            return 0
        | [] ->
            use http = Cassette.httpClient Cassette.Live
            let engine = Shared.create http Llm.defaults
            let runId = RunsRoot.runId label
            let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
            Directory.CreateDirectory folder |> ignore
            let! mode = ModelGuard.detect "before the run"
            printfn "edges run %s (%s): %d acts x %d repeats" runId set items.Length repeats

            let! outcomes =
                [ for repeat in 1..repeats do
                      for item in items -> repeat, item ]
                |> TaskSeq.ofList
                |> TaskSeq.mapAsync (fun (repeat, item: EdgesSet.Item) ->
                    task {
                        do! ModelGuard.ensure (ModelGuard.live mode) $"before {item.Id}"

                        let! odds, answer, _ =
                            SideQuestions.askEdge
                                engine
                                item.Intent
                                item.Actor
                                item.Foe
                                System.Threading.CancellationToken.None

                        let outcome: EdgesSet.Outcome =
                            { Item = item
                              Repeat = repeat
                              Odds = odds
                              Answer = answer |> Option.map EdgesSet.nameOf
                              Given = answer |> Option.defaultValue Hinder |> EdgesSet.nameOf }

                        Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome
                        let mark = if outcome.Given = item.Label then "ok  " else "MISS"

                        printfn
                            $"r{repeat} {mark} {item.Id} {item.Label} -> {outcome.Given}  {RulingsSet.oddsText odds}"

                        return outcome
                    })
                |> TaskSeq.toListAsync

            let report =
                {| RunId = runId
                   Set = set
                   Repeats = repeats
                   Settings = ModelGuard.recorded mode
                   Marks = EdgesSet.marks outcomes |}

            File.WriteAllText(
                Path.Combine(folder, "summary.json"),
                JsonSerializer.Serialize(report, Runner.reportOptions)
            )

            EdgesSet.lines outcomes |> List.iter (printfn "%s")
            printfn "written: %s" folder
            return 0
    }
