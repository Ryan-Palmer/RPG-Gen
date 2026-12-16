/// `images compare <base>[,<base>] <new>` (docs/evals.md § 3): passes gained and lost per class against each baseline,
/// the baselines' own difference, and the call. Also a run's name.
module RPGGen.Eval.Tests.ImagesCompareTests

open System.IO
open System.Text.RegularExpressions
open Expecto
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Eval.Vision

let private judged (attribute: string) (p: float) =
    { Repeat = 1
      Question =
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
      P = Some p
      Count = None
      Odds = []
      Errors = []
      Seconds = 1.0 }

/// A run folder whose judged.jsonl answers the three attributes with these odds.
let private run (root: string) (name: string) (odds: float list) =
    let folder = Path.Combine(root, name)
    Directory.CreateDirectory folder |> ignore

    let lines =
        List.zip [ "red cloak"; "freckles"; "dagger" ] odds
        |> List.map (fun (attribute, p) -> Json.serialize (judged attribute p))

    File.WriteAllLines(Images.judgedFile folder None, lines)
    folder

let private portraitLine (out: string) =
    out.Split('\n') |> Array.find (fun line -> line.StartsWith "PortraitShown:") |> _.TrimEnd()

[<Tests>]
let tests =
    testSequenced
    <| testList
        "images compare"
        [ test "two baselines that agree: two gains against each is better than the noise" {
              let root = Capture.tempFolder "images-compare"
              let first = run root "base-a" [ 0.1; 0.1; 0.9 ]
              let second = run root "base-b" [ 0.1; 0.1; 0.9 ]
              let candidate = run root "new" [ 0.9; 0.9; 0.9 ]

              let code, out, _ =
                  Capture.output (fun () -> Images.compare Program.repoRoot $"{first},{second}" candidate None)

              Expect.equal code 0 "exit 0"

              Expect.equal
                  (portraitLine out)
                  $"PortraitShown: vs {first}: +2 -0 of 3; vs {second}: +2 -0 of 3; between baselines 0; judge flips 0 -> Better"
                  "the portrait class"

              Expect.isFalse (out.Contains "one baseline:") "two baselines"
          }

          test "one baseline: a single loss is called Worse with no noise bar, and the noise is said to be unknown" {
              let root = Capture.tempFolder "images-compare"
              let first = run root "base-a" [ 0.9; 0.9; 0.9 ]
              let candidate = run root "new" [ 0.9; 0.1; 0.9 ]
              let code, out, _ = Capture.output (fun () -> Images.compare Program.repoRoot first candidate None)
              Expect.equal code 0 "exit 0"

              Expect.equal
                  (portraitLine out)
                  $"PortraitShown: vs {first}: +0 -1 of 3; between baselines n/a (one baseline); judge flips 0 -> Worse"
                  "one loss, no noise bar"

              Expect.stringContains out "(one baseline: the drawing noise is unknown" "says so"
          }

          test "a run with no judged answers is refused with exit 2" {
              let root = Capture.tempFolder "images-compare"
              let first = run root "base-a" [ 0.9; 0.9; 0.9 ]
              let empty = Path.Combine(root, "empty")
              Directory.CreateDirectory empty |> ignore
              File.WriteAllText(Images.judgedFile empty None, "")
              let code, _, error = Capture.output (fun () -> Images.compare Program.repoRoot first empty None)
              Expect.equal code 2 "exit 2"
              Expect.stringContains error "a run has no judged answers" "says why"
          }

          test "a run's name is the time stamp, then the label" {
              Expect.isTrue (Regex.IsMatch(RunsRoot.runId "dev-a", @"^\d{8}-\d{6}-dev-a$")) "stamp-label"
          } ]
