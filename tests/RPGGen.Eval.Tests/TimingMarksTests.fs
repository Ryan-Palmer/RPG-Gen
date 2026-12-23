/// The story scorecard's stage timings (#153): a stage that did not run on a page has no seconds to report.
module RPGGen.Eval.Tests.TimingMarksTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private page number repaired (timings: (string * float) list) : Page =
    { Number = number
      Input = "We look around."
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = repaired
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = []
      Beat = ""
      Summary = ""
      Narration = "The tide hisses."
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.ofList timings }

let private opening =
    { page 0 false [] with
        Events = Setup.opening Samples.compass |> Result.defaultWith (fun errors -> failtest $"%A{errors}") }

[<Tests>]
let tests =
    testList
        "stage timings"
        [ test "repair seconds come from the pages that were repaired, not from every page (#153)" {
              // Pipeline writes "repair" = 0.0 on a page with no repair and at least 0.001 on one that ran.
              let pages =
                  [ opening
                    page 1 false [ "repair", 0.0; "resolve", 2.0 ]
                    page 2 true [ "repair", 3.0; "resolve", 2.0 ]
                    page 3 false [ "repair", 0.0; "resolve", 2.0 ]
                    page 4 true [ "repair", 5.0; "resolve", 2.0 ] ]

              let metrics = Metrics.ofStory pages 0 0
              Expect.equal metrics.Timings["repair"] [ 3.0; 5.0 ] "only the repaired pages"
              Expect.equal metrics.Timings["resolve"] [ 2.0; 2.0; 2.0; 2.0 ] "other stages keep every page"
          } ]
