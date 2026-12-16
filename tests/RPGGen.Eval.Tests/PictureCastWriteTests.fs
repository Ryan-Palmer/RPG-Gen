/// A picture cast run's files (#183): one outcome line per item and repeat, and a summary that keeps only the misses.
module RPGGen.Eval.Tests.PictureCastWriteTests

open System.IO
open System.Text.Json
open Expecto
open RPGGen.Eval

let private outcome (key: string) (repeat: int) (right: bool) : PictureCast.Outcome =
    { Key = key
      Trap = false
      Repeat = repeat
      Cast = [ "mira" ]
      Missed = (if right then [] else [ "tam" ])
      Wrong = []
      Right = right
      Asked = true
      Unanswered = false
      Seconds = 0.5
      Shot = "the beach" }

[<Tests>]
let tests =
    testList
        "picture cast write"
        [ test "outcomes.jsonl has every outcome; summary.json the run, arm, summary and misses" {
              let folder = Path.Combine(Capture.tempFolder "cast-write", "run")
              let outcomes = [ outcome "a" 1 true; outcome "b" 1 false; outcome "a" 2 false ]

              let summary =
                  PictureCast.write folder "20991231-000000-cast" "dev" "both" {| Parallel = 1 |} "gemma" outcomes

              Expect.equal summary.Flips 1 "item a flipped"
              let lines = File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl"))
              Expect.equal lines.Length 3 "one line per outcome"

              use document = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "summary.json")))
              let root = document.RootElement
              Expect.equal (root.GetProperty("RunId").GetString()) "20991231-000000-cast" "run id"
              Expect.equal (root.GetProperty("Set").GetString()) "dev" "set"
              Expect.equal (root.GetProperty("Arm").GetString()) "both" "arm"
              Expect.equal (root.GetProperty("Settings").GetProperty("Parallel").GetInt32()) 1 "settings"
              Expect.equal (root.GetProperty("Misses").GetArrayLength()) 2 "only the wrong outcomes"
          } ]
