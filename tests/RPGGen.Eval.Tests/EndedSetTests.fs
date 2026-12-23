/// The ended-facts sets (#394): how a line's end is scored, and the marks.
module RPGGen.Eval.Tests.EndedSetTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private line from by : EndedSet.Line =
    { Fact = None
      Text = "The tide is rising."
      Told = 1
      Replaced = None
      Scored = true
      EndedFrom = from
      EndedBy = by }

let private off page : EndedSet.Outcome =
    { Story = "R"
      Repeat = 1
      Page = page
      Judged =
        [ { Line = Ended.LoreLine "The tide is rising."
            Odds = []
            Ended = true } ]
      Problem = None
      Seconds = 0.5
      Before = 100.0
      After = 80.0 }

[<Tests>]
let tests =
    testList
        "ended sets"
        [ test "a line's end is scored from the earlier reader's page to three after the later's" {
              let scored page = EndedSet.verdict [ off page ] (line (Some 10) (Some 12))

              Expect.equal
                  (List.map scored [ 9; 10; 15; 16 ])
                  [ EndedSet.TakenEarly; EndedSet.InTime; EndedSet.InTime; EndedSet.Late ]
                  "by page"

              Expect.equal (EndedSet.verdict [] (line (Some 10) (Some 12))) EndedSet.Missed "never taken off"
              Expect.equal (EndedSet.verdict [ off 9 ] (line None None)) EndedSet.TakenTrue "still true"
              Expect.equal (EndedSet.verdict [] (line None None)) EndedSet.Kept "kept"
          }

          test "a line taken off too early counts among those taken off while true" {
              let verdicts = EndedSet.TakenEarly :: EndedSet.InTime :: List.replicate 50 EndedSet.Kept
              let marks = EndedSet.marks verdicts [ off 40 ]
              Expect.equal (marks |> List.map _.Passed) [ true; true; true; true; true ] "1 in 50, half in time"

              let two = EndedSet.marks (EndedSet.TakenTrue :: verdicts) [ off 40 ]
              Expect.isFalse two[1].Passed "2 in 51"
          }

          test "the gate set holds the counts the design's marks are read on" {
              let lines = EndedSet.load Context.repoRoot "gate" |> List.collect _.Lines |> List.filter _.Scored

              let ended = lines |> List.filter _.EndedBy.IsSome |> List.length
              Expect.equal (ended, lines.Length - ended) (56, 165) "ended and never"
          } ]
