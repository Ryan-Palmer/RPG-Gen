/// The warning above two saved runs that did not use the same LM Studio engine or model (#427).
module RPGGen.Eval.Tests.SameEngineTests

open System.IO
open Expecto
open RPGGen.Eval
open RPGGen.Eval.SameEngine

let private engine (version: string) : Engine =
    { Runtime = Some $"llama.cpp {version}"
      Model = Some "gemma" }

let private unrecorded: Engine = { Runtime = None; Model = None }

/// A run under `runsFolder` with one right answer, one page of prose and, when given, its engine in `summary.json`.
let private run (runsFolder: string) (name: string) (runtime: string option) =
    let folder = Path.Combine(runsFolder, name)
    Directory.CreateDirectory folder |> ignore

    File.WriteAllLines(
        Path.Combine(folder, "outcomes.jsonl"),
        [ """{"Item":{"Input":"walk","Label":"no-roll"},"Correct":true,"Actions":[],"Rolls":[]}""" ]
    )

    File.WriteAllLines(
        Path.Combine(folder, "pages.jsonl"),
        [ """{"Number":1,"Repaired":false,"Timings":{"interpret":1.0,"total":4.0}}""" ]
    )

    runtime
    |> Option.iter (fun runtime ->
        let summary = "{\"Settings\":{\"Mode\":\"play\",\"Parallel\":1,\"Runtime\":\"" + runtime + "\"}}"

        File.WriteAllText(Path.Combine(folder, "summary.json"), summary))

let private warned = "WARNING: these runs did not use the same LM Studio engine."

[<Tests>]
let tests =
    testSequenced
    <| testList
        "same engine"
        [ test "the engine is read from a report, a story run's settings and an image judge's model" {
              Expect.equal
                  (ofFiles [ """{"Settings":{"Mode":"eval","Runtime":"llama.cpp 2.89.0"},"Model":"gemma"}""" ])
                  (engine "2.89.0")
                  "a report"

              Expect.equal
                  (ofFiles [ """{"Mode":"eval","Runtime":"llama.cpp 2.89.0"}"""; """{"Model":"gemma"}""" ])
                  (engine "2.89.0")
                  "settings.json, and the model from the report beside it"

              Expect.equal
                  (ofFiles [ """{"Model":{"Name":"gemma","Context":24576},"Runtime":"llama.cpp 2.89.0"}""" ])
                  (engine "2.89.0")
                  "images.json"

              Expect.equal
                  (ofFiles [ "not json"; "[1]"; """{"Settings":null,"Model":["loaded",12288]}""" ])
                  unrecorded
                  "old and broken files tell nothing, and stop nothing"
          }

          test "runs on one engine need no warning, and nor does one run alone" {
              Expect.equal (warning [ "base", engine "2.90.0"; "new", engine "2.90.0" ]) [] "one engine"
              Expect.equal (warning [ "base", unrecorded; "base", unrecorded ]) [] "one run, named twice"
          }

          test "each engine is named with its runs, between the bases too" {
              let lines = warning [ "a", engine "2.89.0"; "b", engine "2.90.0"; "new", engine "2.90.0" ]

              Expect.stringContains lines.Head warned "says so first"
              Expect.contains lines "  llama.cpp 2.89.0: a" "the old one"
              Expect.contains lines "  llama.cpp 2.90.0: b, new" "the new one"
          }

          test "another model is told apart from another engine" {
              let other =
                  { engine "2.90.0" with
                      Model = Some "qwen" }

              let lines = warning [ "base", engine "2.90.0"; "new", other ]
              Expect.stringContains lines.Head "the same model" "the model"
              Expect.isFalse (lines |> List.exists _.Contains("engine is recorded")) "both recorded one"
          }

          test "a run that recorded no engine is named, and is no warning" {
              Expect.equal
                  (warning [ "old", unrecorded; "new", engine "2.90.0" ])
                  [ "Note: no LM Studio engine is recorded for old, so it may not be the same one." ]
                  "a note"
          }

          test "compare, latency and sameness print it first, and still give their result" {
              let root = Capture.tempFolder "same-engine"
              let runs = Path.Combine(root, "evals", "runs")
              run runs "1-base" (Some "llama.cpp 2.89.0")
              run runs "2-new" (Some "llama.cpp 2.90.0")
              run runs "3-new" (Some "llama.cpp 2.90.0")

              let compared (bases: string) (now: string) =
                  Capture.output (fun () -> Compare.run [ runs ] bases now false)

              let code, out, _ = compared "1-base" "2-new"
              Expect.equal code 0 "compare goes on"
              Expect.stringStarts out warned "above the table"
              Expect.stringContains out "GAINED (0):" "the result is there"

              let _, between, _ = compared "1-base,2-new" "3-new"
              Expect.stringStarts between warned "between the bases"

              let _, same, _ = compared "2-new" "3-new"
              Expect.isFalse (same.Contains "WARNING") "one engine, no warning"

              let latencyCode, latency, _ =
                  Capture.output (fun () -> Latency.run root "no-such-budgets.json" "1-base,2-new")

              Expect.equal latencyCode 0 "latency goes on"
              Expect.stringStarts latency warned "latency"

              let _, sameness, _ = Capture.output (fun () -> SamenessMetrics.run root "1-base,2-new")

              Expect.stringStarts sameness warned "sameness"
          }

          test "images compare reads the judge's own report" {
              let root = Capture.tempFolder "same-engine-images"

              let judged (name: string) (version: string) =
                  let folder = Path.Combine(root, name)
                  Directory.CreateDirectory folder |> ignore

                  File.WriteAllLines(
                      Images.judgedFile folder (Some "again"),
                      [ RPGGen.Engine.Json.serialize (Builders.judged (Builders.shown "red cloak") 0.9) ]
                  )

                  File.WriteAllText(
                      Path.Combine(folder, "images-again.json"),
                      "{\"Model\":{\"Name\":\"gemma\"},\"Runtime\":\"" + version + "\"}"
                  )

                  folder

              let first, second = judged "base" "2.89.0", judged "new" "2.90.0"

              let code, out, _ =
                  Capture.output (fun () -> Images.compare Context.repoRoot first second (Some "again"))

              Expect.equal code 0 "goes on"
              Expect.stringStarts out warned "images compare"
              Expect.stringContains out "PortraitShown:" "the result is there"
          }

          test "jobs compare says so too" {
              let root = Capture.tempFolder "same-engine-jobs"
              run root "head" (Some "2.89.0")
              run root "new" (Some "2.90.0")

              let outcome: JobSets.DraftOutcome =
                  { Opening = "beach"
                    Repeat = 1
                    Passed = true
                    FirstTry = true
                    Calls = Map.empty
                    Notes = []
                    Problems = []
                    Seconds = 1.0 }

              for name in [ "head"; "new" ] do
                  File.WriteAllLines(
                      Path.Combine(root, name, "outcomes.jsonl"),
                      [ RPGGen.Engine.Json.serialize outcome ]
                  )

              let _, out, _ =
                  Capture.output (fun () ->
                      JobsCommand.compareDrafts (Path.Combine(root, "head")) (Path.Combine(root, "new")))

              Expect.stringStarts out warned "jobs compare"
              Expect.stringContains out "pass  H2" "the result is there"
          } ]
