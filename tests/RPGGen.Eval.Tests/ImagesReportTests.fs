/// The image judge's report (docs/evals.md § 3): repeats, the metric ranges over them, Ryan's calibration when the
/// run has some, and the drawing times.
module RPGGen.Eval.Tests.ImagesReportTests

open System
open Expecto
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Eval.Vision

let private source (runId: string) : Images.Source =
    { Folder = "."
      RunId = runId
      Root = Store.StoriesRoot "."
      Stories = []
      SheetsFolder = "."
      Prefix = id }

let private portraitQuestion (attribute: string) =
    { Scenario = "s"
      Story = "s"
      Image = "portraits/mira.png"
      Page = None
      Character = Some "mira"
      Name = Some "Mira"
      Attribute = Some attribute
      Control = false
      Kind = Shown
      Asked = []
      Answers = [] }

let private judged (repeat: int) (attribute: string) (p: float) (seconds: float) =
    { Repeat = repeat
      Question = portraitQuestion attribute
      P = Some p
      Count = None
      Odds = []
      Errors = []
      Seconds = seconds }

let private drawn (timings: (string * float) list) (gpu: int) (error: string option) : ImageSheets.Drawn =
    { Scenario = "s"
      Story = "s"
      Page = 1
      Image = None
      Prompt = ""
      Seed = 0UL
      Cast = []
      Portraits = []
      Timings = Map.ofList timings
      GpuBefore = gpu
      GpuAfter = Some(gpu + 100)
      WordsOnCpu = None
      Error = error }

/// Repeat 1 passes both portrait attributes; repeat 2 only the first.
let private lines =
    [ judged 1 "red cloak" 0.9 1.0
      judged 1 "freckles" 0.8 2.0
      judged 2 "red cloak" 0.9 3.0
      judged 2 "freckles" 0.2 4.0 ]

let private drawing =
    [ drawn [ "page", 10.0 ] 1000 None
      drawn [ "page", 20.0; "portrait-mira", 5.0 ] 3000 None
      drawn [] 2000 (Some "ComfyUI failed") ]

let private report (runId: string) = Images.report Context.repoRoot (source runId) None lines drawing "gemma"

let private pair (ratio: Stats.Ratio) = ratio.Hits, ratio.Of

[<Tests>]
let tests =
    testList
        "images report"
        [ test "repeats are scored apart, and each metric's range runs over them" {
              let report = report "20991231-000000-no-such-run"
              Expect.equal report.Repeats 2 "two repeats"
              Expect.equal report.QuestionsPerRepeat 2 "two questions"
              Expect.equal report.Judged "judged" "the default judged file"

              Expect.equal (report.ByRepeat |> List.map (_.PortraitChecklist >> pair)) [ (2, 2); (1, 2) ] "per repeat"

              let range = report.Range |> List.find (fun row -> row.Metric = "PortraitChecklist")
              Expect.equal (range.Min, range.Max) (0.5, 1.0) "lowest and highest"

              let unasked = report.Range |> List.find (fun row -> row.Metric = "CastAccurate (headline)")
              Expect.isTrue (Double.IsNaN unasked.Min && Double.IsNaN unasked.Max) "no data: NaN"

              Expect.equal report.SecondsPerQuestion.P50 2.5 "median seconds a question"
              Expect.isNone report.Calibration "no calibration for this run"
          }

          test "drawing times by stage, the most GPU memory, and failed pictures" {
              let drawingReport = (report "20991231-000000-no-such-run").Drawing
              Expect.equal (drawingReport.Page.P50, drawingReport.Page.Count) (15.0, 2) "page"
              Expect.equal (drawingReport.Portrait.P50, drawingReport.Portrait.Count) (5.0, 1) "portraits"
              Expect.equal drawingReport.Free.Count 0 "no free pictures"
              Expect.equal (drawingReport.GpuMiBBefore, drawingReport.GpuMiBAfter) (3000, 3100) "most memory"
              Expect.equal drawingReport.Failed 1 "failed"
          }

          test "a run Ryan labelled carries its calibration" {
              Expect.isSome (report "20261209-161932-img-base-a").Calibration "calibrated run"
          }

          test "no control asked: n/a only in a planted-faults run, not usable elsewhere (#236)" {
              let folder = Capture.tempFolder "images-report-design"

              let atFolder =
                  { source "20991231-000000-no-such-run" with
                      Folder = folder }

              let usable () = (Images.report Context.repoRoot atFolder None lines drawing "gemma").Majority.Usable
              Expect.equal (usable ()) NotUsable "an ordinary set (a subset, a one-character story) that asked none"
              Expect.equal (Images.judgeExit (usable ()) None) 1 "exits 1"
              IO.File.WriteAllText(IO.Path.Combine(folder, "faults.json"), "{}")
              Expect.equal (usable ()) NoControls "faults.json in the run folder: none by design"
              Expect.equal (Images.judgeExit (usable ()) None) 0 "exits 0"
          }

          test "no repeats: no ranges" { Expect.isEmpty (Images.ranges []) "empty" } ]
