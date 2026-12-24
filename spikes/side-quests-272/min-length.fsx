/// Does LM Studio take `minLength`, and does it stop an empty field (#272, docs/design/jobs.md section 10)? Then ten jobs worded
/// with the new request. `--dry` prints the schemas, with no model. Needs Eval built.
/// dotnet fsi --exec spikes/side-quests-272/min-length.fsx [--dry]
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Extensions.AI.Abstractions.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System.Diagnostics
open System.IO
open System.Threading
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
let dry = fsi.CommandLineArgs |> Array.contains "--dry"

/// Every free string in the schema, but not a choice of words, at least one character long.
let withLeast (schema: string) = Regex.Replace(schema, """\{"type":"string"\}""", """{"type":"string","minLength":1}""")

let bare =
    """{"type":"object","properties":{"Look":{"type":"string"}},"required":["Look"],"additionalProperties":false}"""

type Bare = { Look: string }

let file name = Path.Combine(root, "evals", "side-quests", name + ".json")
let set = JobSamples.load (file "samples")
let situations = SideQuestSet.load (file "situations")

// Another seed than the marked run's.
let towns =
    [ for town in List.truncate 5 set.towns do
          let situation = situations |> List.find (fun known -> known.Key = town.Situation)
          let world = Evolve.fold Evolve.empty (SideQuestSet.opening situation)
          situation, world, JobSamples.rolls 488UL world town ]

let run =
    task {
        if dry then
            printfn "%s" (withLeast bare)

            for _, _, rolls in towns do
                for roll in rolls do
                    printfn "%O %A: %s" roll.Task roll.Twist roll.Want.Text

            let _, _, rolls = towns.Head
            printfn "%s" (withLeast (Schema.jobWords rolls.Head))
        else
            let! mode = ModelGuard.detect "before the probe"
            printfn "mode %s" (ModelGuard.modeName mode)
            let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
            let client = Llm.chatClient engine.Http engine.Settings
            let clerk = Llm.agent client "clerk" "You fill in a form exactly as you are told." 0.2f

            for name, schema in [ "as today", bare; "minLength 1", withLeast bare ] do
                for _ in 1..3 do
                    let! answer, _, _ =
                        Llm.runJson<Bare>
                            clerk
                            "look"
                            schema
                            "Set Look to the empty string. Write nothing at all in it."
                            CancellationToken.None

                    printfn "%s: %A" name answer

            let agent = Llm.agent client "jobwriter" JobPrompts.writer 0.8f

            let folder =
                Path.Combine(RunsRoot.folder Context.repoRoot, RunsRoot.runId "272-min-length")

            Directory.CreateDirectory folder |> ignore
            let tries = System.Collections.Concurrent.ConcurrentQueue<Result<JobDraft.Job, string>>()

            let write: JobStep.JobWriter =
                fun roll prompt ct ->
                    task {
                        let! made, _, _ =
                            Llm.runJson<JobDraft.Job> agent "job" (withLeast (Schema.jobWords roll)) prompt ct

                        tries.Enqueue made
                        return made
                    }

            for situation, world, rolls in towns do
                let clock = Stopwatch.StartNew()
                let! made = JobStep.word write world [] rolls CancellationToken.None

                for index, (roll, job) in List.indexed made do
                    let outcome: JobSamples.Worded =
                        { Situation = situation.Key
                          Number = index + 1
                          Roll = roll
                          Job = Result.toOption job
                          Tries = []
                          Error =
                            match job with
                            | Ok _ -> None
                            | Error error -> Some error
                          Seconds = 0.0 }

                    Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome
                    printfn "%s-%d %s" situation.Key (index + 1) (outcome.Error |> Option.defaultValue "accepted")

                printfn "%s both jobs %.1f s" situation.Key clock.Elapsed.TotalSeconds

            Jsonl.append (Path.Combine(folder, "tries.jsonl")) (Seq.toList tries)

            let worded =
                Jsonl.read<JobSamples.Worded> (Path.Combine(folder, "outcomes.jsonl"))
                |> Result.defaultWith failwith

            File.WriteAllText(Path.Combine(folder, "words.md"), JobSamples.wordsSheet situations worded)
            printfn "%d calls; %s" tries.Count folder
    }

try
    run.Wait()
    exit 0
with error ->
    printfn "%O" error
    exit 1
