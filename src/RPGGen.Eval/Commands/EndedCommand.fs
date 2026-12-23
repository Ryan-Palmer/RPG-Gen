/// The `ended` command: facts and lore that are no longer true (#394, docs/design/facts-that-end.md).
module RPGGen.Eval.EndedCommand

open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

let private runs = RunsRoot.folder Context.repoRoot

/// `--check`: the set's counts, and that its stories are saved here. No model.
let check (set: string) =
    for story in EndedSet.load Context.repoRoot set do
        let scored = story.Lines |> List.filter _.Scored
        let ended = scored |> List.filter _.EndedBy.IsSome
        let saved = EndedSet.pages runs story

        printfn
            "%s %d pages, %d lines, %d scored: %d ended, %d never"
            story.Story
            saved.Length
            story.Lines.Length
            scored.Length
            ended.Length
            (scored.Length - ended.Length)

    0

let run (set: string) (repeats: int) (label: string) =
    task {
        let stories = EndedSet.load Context.repoRoot set
        use http = Cassette.httpClient Cassette.Live
        let calls = EndedStep.calls (Shared.create http Llm.defaults)
        let runId = RunsRoot.runId label
        let folder = Path.Combine(runs, runId)
        Directory.CreateDirectory folder |> ignore
        let! mode = ModelGuard.detect "before the run"

        let judge pages =
            task {
                do! ModelGuard.ensure (ModelGuard.live mode) "before an ended question"
                return! EndedStep.judge calls pages CancellationToken.None
            }

        let! replays =
            List.allPairs [ 1..repeats ] stories
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun (repeat, story) ->
                task {
                    let! outcomes = EndedSet.replay judge story.Story repeat (EndedSet.pages runs story)
                    outcomes |> List.iter (Jsonl.append (Path.Combine(folder, "outcomes.jsonl")))
                    let verdicts = story.Lines |> List.map (fun line -> line, EndedSet.verdict outcomes line)
                    let named kind = verdicts |> List.filter (snd >> (=) kind) |> List.length

                    printfn
                        "%s #%d: in time %d, late %d, missed %d, kept %d, taken while true %d, too early %d, problems %d"
                        story.Story
                        repeat
                        (named EndedSet.InTime)
                        (named EndedSet.Late)
                        (named EndedSet.Missed)
                        (named EndedSet.Kept)
                        (named EndedSet.TakenTrue)
                        (named EndedSet.TakenEarly)
                        (outcomes |> List.filter _.Problem.IsSome |> List.length)

                    return List.map snd verdicts, outcomes
                })
            |> TaskSeq.toListAsync

        let marks = EndedSet.marks (replays |> List.collect fst) (replays |> List.collect snd)

        File.WriteAllText(
            Path.Combine(folder, "summary.json"),
            JsonSerializer.Serialize(
                {| RunId = runId
                   Set = set
                   Repeats = repeats
                   Commit = BuildStamp.current.Commit
                   Settings = ModelGuard.recorded mode
                   Marks = marks |},
                Runner.reportOptions
            )
        )

        for mark in marks do
            printfn
                "%s  %-38s %.3f (limit %.2f)"
                (if mark.Passed then "pass" else "FAIL")
                mark.Name
                mark.Value
                mark.Limit

        printfn "written: %s" folder
        return 0
    }
