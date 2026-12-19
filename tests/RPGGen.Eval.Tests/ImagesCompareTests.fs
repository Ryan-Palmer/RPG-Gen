/// `images compare <base>[,<base>...] <new>` (docs/evals.md § 3): passes gained and lost per class against each baseline,
/// the baselines' own difference, and the call. Also a run's name.
module RPGGen.Eval.Tests.ImagesCompareTests

open System.IO
open System.Text.RegularExpressions
open Expecto
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Eval.Vision

let private judged (repeat: int) (attribute: string) (p: float) =
    { Repeat = repeat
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

/// A run folder whose judged.jsonl answers the three attributes with these odds in each of `repeats` repeats.
let private runJudged (repeats: int) (root: string) (name: string) (odds: float list) =
    let folder = Path.Combine(root, name)
    Directory.CreateDirectory folder |> ignore

    let lines =
        [ for repeat in 1..repeats do
              for attribute, p in List.zip [ "red cloak"; "freckles"; "dagger" ] odds ->
                  Json.serialize (judged repeat attribute p) ]

    File.WriteAllLines(Images.judgedFile folder None, lines)
    folder

/// Judged twice, so the judge's flips are measured.
let private run = runJudged 2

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
                  Capture.output (fun () -> Images.compare Context.repoRoot $"{first},{second}" candidate None)

              Expect.equal code 0 "exit 0"

              Expect.equal
                  (portraitLine out)
                  $"PortraitShown: vs {first}: +2 -0 of 3; vs {second}: +2 -0 of 3; between baselines 0; judge flips 0 -> Better"
                  "the portrait class"

              Expect.isFalse (out.Contains "one baseline:") "two baselines"
          }

          test "one baseline: no call, since the drawing noise is unknown (#236)" {
              let root = Capture.tempFolder "images-compare"
              let first = run root "base-a" [ 0.9; 0.9; 0.9 ]
              let candidate = run root "new" [ 0.9; 0.1; 0.9 ]
              let code, out, _ = Capture.output (fun () -> Images.compare Context.repoRoot first candidate None)
              Expect.equal code 0 "exit 0"

              Expect.equal
                  (portraitLine out)
                  $"PortraitShown: vs {first}: +0 -1 of 3; between baselines n/a (one baseline); judge flips 0 -> n/a"
                  "one loss, no noise bar, no call"

              Expect.stringContains out "(one baseline: the drawing noise is unknown, so no call" "says so"
          }

          test "no run judged more than once: no call, since the judge's flips are unknown (#236)" {
              let root = Capture.tempFolder "images-compare"
              let first = runJudged 1 root "base-a" [ 0.1; 0.1; 0.9 ]
              let second = runJudged 1 root "base-b" [ 0.1; 0.1; 0.9 ]
              let candidate = runJudged 1 root "new" [ 0.9; 0.9; 0.9 ]

              let code, out, _ =
                  Capture.output (fun () -> Images.compare Context.repoRoot $"{first},{second}" candidate None)

              Expect.equal code 0 "exit 0"

              Expect.equal
                  (portraitLine out)
                  $"PortraitShown: vs {first}: +2 -0 of 3; vs {second}: +2 -0 of 3; between baselines 0; judge flips n/a (no run judged twice) -> n/a"
                  "no judge noise, no call"

              Expect.stringContains out "(no run judged more than once" "says so"
          }

          test "the docs' protocol: the second baseline judged once still gets a call" {
              let root = Capture.tempFolder "images-compare"
              let first = run root "base-a" [ 0.1; 0.1; 0.9 ]
              let second = runJudged 1 root "base-b" [ 0.1; 0.1; 0.9 ]
              let candidate = runJudged 1 root "new" [ 0.9; 0.9; 0.9 ]

              let _, out, _ =
                  Capture.output (fun () -> Images.compare Context.repoRoot $"{first},{second}" candidate None)

              Expect.stringEnds (portraitLine out) "judge flips 0 -> Better" "measured on the first baseline"
          }

          test "three baselines: the drawing noise is the largest net between any two" {
              let root = Capture.tempFolder "images-compare"
              let first = run root "base-a" [ 0.1; 0.1; 0.9 ]
              let second = run root "base-b" [ 0.1; 0.1; 0.9 ]
              let third = run root "base-c" [ 0.9; 0.9; 0.9 ]
              let candidate = run root "new" [ 0.9; 0.9; 0.9 ]

              let _, out, _ =
                  Capture.output (fun () -> Images.compare Context.repoRoot $"{first},{second},{third}" candidate None)

              Expect.stringContains
                  (portraitLine out)
                  "between baselines 2; judge flips 0 -> Noise"
                  "a and c differ by 2"
          }

          test "a run with no judged answers is refused with exit 2" {
              let root = Capture.tempFolder "images-compare"
              let first = run root "base-a" [ 0.9; 0.9; 0.9 ]
              let empty = Path.Combine(root, "empty")
              Directory.CreateDirectory empty |> ignore
              File.WriteAllText(Images.judgedFile empty None, "")
              let code, _, error = Capture.output (fun () -> Images.compare Context.repoRoot first empty None)
              Expect.equal code 2 "exit 2"
              Expect.stringContains error "a run has no judged answers" "says why"
          }

          test "a run's name is the time stamp, then the label" {
              Expect.isTrue (Regex.IsMatch(RunsRoot.runId "dev-a", @"^\d{8}-\d{6}-dev-a$")) "stamp-label"
          } ]
