/// The latency report (#34): percentiles, which keys are stages, time to first text, and the budget mark.
module RPGGen.Eval.Tests.LatencyTests

open System
open System.IO
open Expecto
open RPGGen.Eval
open RPGGen.Eval.Latency

let private timed number repaired (timings: (string * float) list) =
    { Story = "story"
      Number = number
      Repaired = repaired
      Timings = Map.ofList timings }

let private row (name: string) (rows: Row list) = rows |> List.find (fun row -> row.Stage = name)

[<Tests>]
let tests =
    testList
        "latency"
        [ test "percentiles: empty is NaN, one value is itself, between ranks interpolates" {
              Expect.isTrue (Double.IsNaN(Stats.percentile 0.95 [])) "empty"
              Expect.equal (Stats.percentile 0.95 [ 4.0 ]) 4.0 "one value"
              Expect.equal (Stats.median [ 3.0; 1.0; 2.0 ]) 2.0 "median of three, unsorted"
              Expect.floatClose Accuracy.high (Stats.percentile 0.95 [ 1.0 .. 21.0 ]) 20.0 "rank 19 of 0..20"
              Expect.floatClose Accuracy.high (Stats.percentile 0.95 [ 0.0; 10.0 ]) 9.5 "between two values"
          }

          test "time to first text is everything before narrate, then narrate's first token" {
              let page = timed 1 false [ "total", 5.21; "narrate", 0.95; "narrate_first", 0.19 ]
              Expect.floatClose Accuracy.high (firstText page |> Option.get) 4.45 "5.21 - 0.95 + 0.19"

              let withCast = timed 1 false [ "total", 5.61; "cast", 0.4; "narrate", 0.95; "narrate_first", 0.19 ]

              Expect.floatClose
                  Accuracy.high
                  (firstText withCast |> Option.get)
                  4.45
                  "the cast question follows the text"

              let withSetting =
                  timed 1 false [ "total", 6.11; "cast", 0.4; "setting", 0.5; "narrate", 0.95; "narrate_first", 0.19 ]

              Expect.floatClose
                  Accuracy.high
                  (firstText withSetting |> Option.get)
                  4.45
                  "and so does the setting question"

              let sides = rows Map.empty [ timed 1 false [ "rollcheck", 0.3; "setting", 0.5 ] ]

              Expect.floatClose
                  Accuracy.high
                  (row "Side questions" sides).P50
                  0.3
                  "which is no side question before the text"

              Expect.isNone
                  (firstText (timed 1 false [ "total", 5.0; "narrate", 1.0; "narrate_first", 0.0 ]))
                  "0.0 means not measured"
          }

          test "counts are not stages; side questions sum; repair reads only on repaired pages" {
              let pages =
                  [ timed
                        1
                        false
                        [ "resampled", 3.0; "restadded", 1.0; "rollcheck", 0.3; "objects", 0.5; "repair", 0.0 ]
                    timed 2 true [ "rollcheck", 0.0; "objects", 0.0; "repair", 2.0 ] ]

              let report = rows Map.empty pages
              Expect.isFalse (report |> List.exists (fun row -> row.Stage = "resampled")) "a count is no row"
              Expect.equal (row "Side questions" report).Pages 2 "both pages"
              Expect.floatClose Accuracy.high (row "Side questions" report).P95 0.76 "0.0 and 0.8"
              Expect.equal (row "Repair" report).Pages 1 "only the repaired page"
              Expect.equal (row "Repair" report).P50 2.0 "its seconds"
              Expect.equal (row "Picture" report).Pages 0 "no picture readings"
          }

          test "the chronicle and the notebook are stages, read on the pages that carry them (#34)" {
              let pages =
                  [ timed 1 false [ "total", 5.0; "chronicle", 2.0 ]
                    timed 2 false [ "total", 5.0; "chronicle", 4.0; "plot", 2.0 ]
                    timed 3 false [ "total", 5.0 ] ]

              let report = rows Map.empty pages

              for name, count, p50 in [ "Chronicle", 2, 3.0; "Notebook", 1, 2.0 ] do
                  Expect.equal (row name report).Pages count $"{name} pages"
                  Expect.floatClose Accuracy.high (row name report).P50 p50 $"{name} p50"
          }

          test "a stage is over budget when its p95 is above the budget; no readings or no budget is never over" {
              let pages = [ for seconds in 1.0 .. 10.0 -> timed 1 false [ "interpret", seconds; "resolve", seconds ] ]
              let report = rows (Map [ "Interpret", 9.0; "Resolve", 10.0; "Picture", 1.0 ]) pages
              Expect.isTrue (row "Interpret" report).Over "p95 9.55 > 9.0"
              Expect.isFalse (row "Resolve" report).Over "p95 9.55 <= 10.0"
              Expect.isFalse (row "Picture" report).Over "no readings"
              Expect.isFalse (row "Narrate" report).Over "no budget"

              Expect.stringContains
                  (table [ "run" ] report)
                  "| Interpret | 10 | 5.5 | 9.5 | 9.0 | **over budget** |"
                  "marked"
          }

          test "a run folder's lines and a story folder's picture and voice lines read; the opening is left out" {
              let folder = Capture.tempFolder "latency"

              File.WriteAllLines(
                  Path.Combine(folder, "pages.jsonl"),
                  [ """{"Number":0,"Repaired":false,"Timings":{"narrate":1.0,"total":1.1}}"""
                    """{"Number":1,"Repaired":true,"Events":[],"Timings":{"interpret":1.5,"repair":1.2,"total":6.0}}"""
                    "" ]
              )

              File.WriteAllLines(
                  Path.Combine(folder, "pictures.jsonl"),
                  [ """{"Number":1,"Image":"pages/1.png","Timings":{"picture":12.0}}""" ]
              )

              File.WriteAllLines(
                  Path.Combine(folder, "voice.jsonl"),
                  [ """{"Number":1,"Audio":"voice/1.wav","Timings":{"voice":8.0,"voice-first":0.4}}""" ]
              )

              let pages = load folder
              Expect.equal (pages |> List.map _.Number) [ 1 ] "turn pages only"
              let page = pages.Head
              Expect.isTrue page.Repaired "repaired"

              Expect.equal
                  page.Timings
                  (Map
                      [ "interpret", 1.5
                        "repair", 1.2
                        "total", 6.0
                        "picture", 12.0
                        "voice", 8.0
                        "voice-first", 0.4 ])
                  "page, picture and voice timings"

              Expect.equal ((row "Page then picture" (rows Map.empty pages)).P50) 18.0 "total + picture"
          }

          test "a run's pages.jsonl line names its story by scenario and seed" {
              let line =
                  """{"Page":{"Number":3,"Repaired":false,"Timings":{"total":4.0}},"Scenario":"bell-passive","Seed":2}"""

              let page = parseLine "run" line |> Option.get
              Expect.equal page.Story "run/bell-passive/s2" "story"
              Expect.equal page.Number 3 "number"
              Expect.equal page.Timings (Map [ "total", 4.0 ]) "timings"
          }

          test "the budgets file keeps numbers and skips the note" {
              let path = Path.GetTempFileName()

              try
                  File.WriteAllText(path, """{ "about": "a note", "Interpret": 2.5, "Whole page": 10.5 }""")
                  Expect.equal (budgets path) (Map [ "Interpret", 2.5; "Whole page", 10.5 ]) "numbers only"
                  Expect.equal (budgets (path + ".missing")) Map.empty "missing file: no budgets"
              finally
                  File.Delete path
          }

          test "a scorecard's recorded parallel is read; none, an old scorecard and junk read as parallel 1 (#170)" {
              let written settings = Text.Json.JsonSerializer.Serialize {| RunId = "r"; Settings = settings |}

              Expect.equal (parallelOf (Some(written (ModelGuard.recorded ModelGuard.Eval)))) 2 "eval mode"
              Expect.equal (parallelOf (Some(written (ModelGuard.recorded ModelGuard.Play)))) 1 "play mode"
              Expect.equal (parallelOf None) 1 "a story folder has no scorecard"
              Expect.equal (parallelOf (Some """{"RunId":"old"}""")) 1 "before the field"
              Expect.equal (parallelOf (Some "nonsense")) 1 "unreadable"
          }

          test "runs not at parallel 1, or of unknown mode, are split off with the reason (#170, #173)" {
              let slots = Map [ "play", Ok 1; "eval", Ok 2; "old", Ok 1; "unfinished", Error "not known" ]

              Expect.equal
                  (split (fun folder -> slots[folder]) [ "play"; "eval"; "old"; "unfinished" ])
                  ([ "play"; "old" ], [ "eval", "it ran at parallel 2 (eval mode)"; "unfinished", "not known" ])
                  "eval-mode and unknown runs skipped"
          }

          test
              "a folder's mode: settings.json first, then the scorecard; an unfinished run without either is unknown (#173)" {
              let settings mode =
                  Some(Text.Json.JsonSerializer.Serialize(ModelGuard.recorded mode, Runner.reportOptions))

              let scorecard mode =
                  Some(
                      Text.Json.JsonSerializer.Serialize(
                          {| Settings = ModelGuard.recorded mode |},
                          Runner.reportOptions
                      )
                  )

              let files settingsFile scorecardFile runLog =
                  { Settings = settingsFile
                    Scorecard = scorecardFile
                    RunLog = runLog }

              Expect.equal
                  (parallelOfFiles (files (settings ModelGuard.Eval) None true))
                  (Ok 2)
                  "an unfinished eval-mode run, read from settings.json"

              Expect.equal
                  (parallelOfFiles (files (settings ModelGuard.Play) None true))
                  (Ok 1)
                  "an unfinished play-mode run"

              Expect.equal
                  (parallelOfFiles (files None (scorecard ModelGuard.Eval) true))
                  (Ok 2)
                  "a finished run without settings.json"

              Expect.equal
                  (parallelOfFiles (files None (Some """{"RunId":"old"}""") true))
                  (Ok 1)
                  "a finished run from before 11 Dec"

              Expect.isError (parallelOfFiles (files None None true)) "an unfinished run with no mode record"
              Expect.equal (parallelOfFiles (files None None false)) (Ok 1) "a story folder from the Server"
              Expect.isError (parallelOfFiles (files (Some "{}") None true)) "settings.json without Parallel"
          } ]
