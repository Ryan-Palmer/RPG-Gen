/// `latency <run>[,<run>...]` (#34, #173): which folders it reads, which it skips and why, and its exit codes.
module RPGGen.Eval.Tests.LatencyRunTests

open System.IO
open Expecto
open RPGGen.Eval

let private page (number: int) (total: float) =
    $$"""{"Number":{{number}},"Repaired":false,"Timings":{"interpret":1.0,"total":{{total}}""" + "}}"

/// A folder under `runsFolder` with two turn pages and the given mode files.
let private folder (runsFolder: string) (name: string) (files: (string * string) list) =
    let path = Path.Combine(runsFolder, name)
    Directory.CreateDirectory path |> ignore
    File.WriteAllLines(Path.Combine(path, "pages.jsonl"), [ page 0 1.0; page 1 4.0; page 2 6.0 ])

    for file, text in files do
        File.WriteAllText(Path.Combine(path, file), text)

    path

let private noBudgets = "no-such-budgets.json"

[<Tests>]
let tests =
    testSequenced
    <| testList
        "latency run"
        [ test "a missing run is refused with exit 2" {
              let root = Capture.tempFolder "latency-run"
              let runsFolder = Path.Combine(root, "evals", "runs")
              let code, out, error = Capture.output (fun () -> Latency.run root noBudgets "nowhere")
              Expect.equal code 2 "exit 2"
              Expect.stringContains error "no such run" "says which"
              Expect.equal out "" "no table"
          }

          test "a story folder (no mode files) is play mode: its turn pages make the table" {
              let root = Capture.tempFolder "latency-run"
              let runsFolder = Path.Combine(root, "evals", "runs")
              folder runsFolder "story" [] |> ignore
              let code, out, error = Capture.output (fun () -> Latency.run root noBudgets "story")
              Expect.equal code 0 "exit 0"
              Expect.equal error "" "nothing skipped"
              Expect.stringContains out "Latency over story:" "names the run"
              Expect.stringContains out "| Stage | Pages | p50 | p95 | Budget (p95) | |" "a table"
          }

          test "eval-mode and unfinished runs are skipped with the reason; none left is exit 2" {
              let root = Capture.tempFolder "latency-run"
              let runsFolder = Path.Combine(root, "evals", "runs")
              folder runsFolder "eval" [ "settings.json", """{"Parallel":2}""" ] |> ignore
              folder runsFolder "unfinished" [ "log.txt", "" ] |> ignore

              let code, out, error = Capture.output (fun () -> Latency.run root noBudgets "eval, unfinished")

              Expect.equal code 2 "exit 2"
              Expect.equal out "" "no table"
              Expect.stringContains error "skipped eval: it ran at parallel 2 (eval mode)" "eval mode"
              Expect.stringContains error "skipped unfinished: it has no settings.json or scorecard.json" "unfinished"
              Expect.stringContains error "no run left at parallel 1" "none left"
          }

          test "a play-mode run is kept beside a skipped one; a full path works as well as a name" {
              let root = Capture.tempFolder "latency-run"
              let runsFolder = Path.Combine(root, "evals", "runs")
              let play = folder runsFolder "play" [ "settings.json", """{"Parallel":1}""" ]

              folder runsFolder "old" [ "scorecard.json", """{"Settings":{"Parallel":2}}""" ] |> ignore

              let code, out, error = Capture.output (fun () -> Latency.run root noBudgets $"{play},old")
              Expect.equal code 0 "exit 0"
              Expect.stringContains error "skipped old: it ran at parallel 2 (eval mode)" "old scorecard read"
              Expect.stringContains out "Latency over play:" "only the play run"
          } ]
