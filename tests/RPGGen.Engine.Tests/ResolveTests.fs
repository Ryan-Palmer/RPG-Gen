/// The resolve step's bookkeeping, without a model: page timings and counts.
module RPGGen.Engine.Tests.ResolveTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private call agent resampled : Llm.CallRecord =
    { Agent = agent
      Seconds = 1.0
      FirstTokenSeconds = None
      InputTokens = None
      OutputTokens = None
      Resampled = resampled }

let private resolution: Resolution =
    { Beat = "beat"
      Ops = []
      Illustration = { Shot = "shot"; Mood = "mood" }
      Summary = "summary" }

let private resolved (repairCall: Llm.CallRecord option) : Pipeline.Resolved =
    { Resolution = resolution
      World = Evolve.empty
      Events = []
      Rejected = []
      Repaired = repairCall.IsSome
      FirstOps = []
      FirstRejected = []
      ResolveCall = call "resolve" false
      RepairCall = repairCall
      RepairSeconds = repairCall |> Option.map _.Seconds |> Option.defaultValue 0.0 }

[<Tests>]
let tests =
    testList
        "resolve bookkeeping"
        [ test "resampled counts the repair call too" {
              let timings repairCall =
                  Pipeline.pageTimings (call "interpret" false) [] (resolved repairCall) None 3.0

              Expect.equal (timings (Some(call "repair" true))).["resampled"] 1.0 "a resampled repair"
              Expect.equal (timings (Some(call "repair" false))).["resampled"] 0.0 "a clean repair"
              Expect.equal (timings None).["resampled"] 0.0 "no repair"
              Expect.equal (timings (Some(call "repair" true))).["repair"] 1.0 "the repair's seconds"
          }

          test "resampled counts every structured call that was resampled" {
              let timings =
                  Pipeline.pageTimings
                      (call "interpret" true)
                      [ call "objects" true; call "restadded" false ]
                      { resolved None with ResolveCall = call "resolve" true }
                      None
                      3.0

              Expect.equal timings["resampled"] 3.0 "interpret, resolve, objects"
              Expect.equal timings["restadded"] 1.0 "the marker"
          } ]
