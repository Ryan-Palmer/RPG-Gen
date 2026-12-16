/// `images calibrate <run>` (the questions for Ryan, frozen once written) and `images calibrate <run> --threshold |
/// --sweep` (the judge's odds against Ryan's answers; docs/evals.md "A YES threshold in place of 0.5"). Each test has
/// its own repo root, so the tracked calibration files are never read or written.
module RPGGen.Eval.Tests.ImagesCalibrationTests

open System.IO
open Expecto
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Eval.Vision

let private question (attribute: string) (control: bool) =
    { Scenario = "s"
      Story = "s"
      Image = "portraits/mira.png"
      Page = None
      Character = Some "mira"
      Name = Some "Mira"
      Attribute = Some attribute
      Control = control
      Kind = Shown
      Asked = []
      Answers = [] }

let private judged (attribute: string) (control: bool) (p: float) =
    { Repeat = 1
      Question = question attribute control
      P = Some p
      Count = None
      Odds = []
      Errors = []
      Seconds = 1.0 }

let private item (run: string) (attribute: string) (answer: string) (control: bool) =
    { Run = run
      Scenario = "s"
      Story = "s"
      Image = "portraits/mira.png"
      Character = "mira"
      Name = "Mira"
      Attribute = attribute
      Answer = answer
      Control = Some control }

/// A repo root with no calibration yet, and a judged story folder (its name is the run id) inside it.
let private judgedRun () =
    let root = Capture.tempFolder "calibration"
    Directory.CreateDirectory(Path.Combine(root, "evals", "images")) |> ignore
    let run = "20991231-000000-cal"
    let folder = Path.Combine(root, run)
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, "story.json"), "{}")

    let lines =
        [ judged "red cloak" false 0.9
          judged "freckles" false 0.3
          judged "dagger" false 0.2
          judged "green boots" false 0.6
          judged "silver pendant" true 0.1 ]
        |> List.map Json.serialize

    File.WriteAllLines(Images.judgedFile folder None, lines)
    root, run, folder

/// Ryan: yes, yes, no, no on the four attributes, and no on the control.
let private answered (root: string) (run: string) =
    let items =
        [ item run "red cloak" "yes" false
          item run "freckles" "yes" false
          item run "dagger" "no" false
          item run "green boots" "no" false
          item run "silver pendant" "no" true ]

    File.WriteAllText(Images.calibrationFile root, Json.serialize items)

[<Tests>]
let tests =
    testSequenced
    <| testList
        "images calibration"
        [ test "at one threshold: agreement, the always-yes score, the control and the worst attributes" {
              let root, run, folder = judgedRun ()
              answered root run

              let code, out, error = Capture.output (fun () -> Images.calibrationReport root folder None (Some 0.5))

              Expect.equal code 0 $"exit 0 ({error})"
              let lines = out.Split('\n') |> Array.map _.TrimEnd()

              Expect.contains
                  lines
                  "0 of 5 calibration questions moved from a page to the portrait (portrait-only attributes); 5 stay."
                  "none moved"

              Expect.stringContains
                  out
                  "Ryan on the 1 control questions answered yes or no (right answer NO; not scored against the judge): yes on 0% (0/1)."
                  "the labeller's controls"

              Expect.contains lines "Always saying yes would score 50% (2/4) on Ryan's yes and no answers." "always yes"

              let row = lines |> Array.find (fun line -> line.StartsWith "t 0.50")
              Expect.stringStarts row "t 0.50  agreement 50% (2/4)" "2 of 4 agree at 0.50"
              Expect.stringContains out "Per attribute (worst first, threshold 0.50):" "worst attributes"
          }

          test "the sweep: one line per threshold, a pick or none, and the worst attributes at 0.50" {
              let root, run, folder = judgedRun ()
              answered root run
              let code, out, _ = Capture.output (fun () -> Images.calibrationReport root folder None None)
              Expect.equal code 0 "exit 0"
              let rows = out.Split('\n') |> Array.filter (fun line -> line.StartsWith "t ")
              Expect.equal rows.Length thresholdGrid.Length "every threshold"
              Expect.isTrue (out.Contains "\nPick " || out.Contains "\nNo pick:") "a pick or none"
              Expect.stringContains out "Per attribute at 0.50 (worst first, threshold 0.50):" "worst at 0.50"
          }

          test "refused with exit 2: no answers, answers for another draw, or a run not judged" {
              let root, run, folder = judgedRun ()
              let noAnswers, _, error = Capture.output (fun () -> Images.calibrationReport root folder None None)
              Expect.equal noAnswers 2 "no answers"
              Expect.stringContains error "no answers in" "says so"

              answered root "20990101-000000-other"
              let otherDraw, _, error = Capture.output (fun () -> Images.calibrationReport root folder None None)
              Expect.equal otherDraw 2 "another draw"
              Expect.stringContains error $"for another draw than {run}" "says so"

              File.WriteAllText(Images.judgedFile folder None, "")
              let unjudged, _, error = Capture.output (fun () -> Images.calibrationReport root folder None None)
              Expect.equal unjudged 2 "not judged"
              Expect.stringContains error "has not been judged" "says so"
          }

          test "calibrate writes the questions and their page once, then refuses to overwrite them" {
              let root, run, folder = judgedRun ()
              let code, out, _ = Capture.output (fun () -> Images.calibrate root folder None)
              Expect.equal code 0 "exit 0"
              Expect.stringContains out "questions written to" "says where"
              let items = Images.readCalibrationFile (Images.calibrationFile root) |> Result.defaultWith failwith
              Expect.isNonEmpty items "questions"
              Expect.all items (fun item -> item.Run = run && item.Answer = "") "for this run, unanswered"
              Expect.isTrue (File.Exists(Path.Combine(folder, "calibration.html"))) "the page"
              let again, _, error = Capture.output (fun () -> Images.calibrate root folder None)
              Expect.equal again 2 "frozen"
              Expect.stringContains error "exists (it is frozen" "says why"
          } ]
