/// The party-move set's summary (#182): false moves, left recall and destination over outcomes and over items by the
/// majority of their repeats, order flips and the least answer mass.
module RPGGen.Eval.Tests.MoveSummaryTests

open Expecto
open RPGGen.Engine
open RPGGen.Eval

let private item (id: string) (label: string) : MoveSet.Item =
    { Id = id
      Here = "beach"
      Input = "x"
      Beat = "x"
      Created = []
      Label = label }

let private yesNo = [ "YES"; "NO" ]
let private odds (yes: float) = Some(Map [ "YES", yes; "NO", 1.0 - yes ])

/// One outcome: the first question's odds in two orders, the where question's if asked, the choice and the scoring.
let private outcome
    (item: MoveSet.Item)
    (repeat: int)
    (first: float * float)
    (where: (float * float) option)
    (choice: string)
    (left: bool)
    (right: bool)
    : MoveSet.Outcome =
    { Item = item
      Repeat = repeat
      Check =
        { Words = yesNo
          Odds = [ odds (fst first); odds (snd first) ]
          GoneOdds = None
          WhereWords = where |> Option.map (fun _ -> yesNo)
          WhereOdds = where |> Option.map (fun (a, b) -> [ odds a; odds b ])
          Choice = choice
          Moved = choice <> "STAY" }
      Left = left
      LeftEveryOrder = left
      Right = right
      Seconds = 1.0 }

let private pair (ratio: Stats.Ratio) = ratio.Hits, ratio.Of

let private stay = item "stay-1" "stay"
let private moved = item "moved-1" "moved"
let private entered = item "enter-1" "enter:Cave"

/// stay-1: moved once in three repeats (an order flip on the false move); moved-1: left twice in two; enter-1: asked
/// where once (right, with a where flip), and once not asked (no place made).
let private outcomes =
    [ outcome stay 1 (0.1, 0.1) None "STAY" false true
      outcome stay 2 (0.6, 0.4) None "NEW" true false
      outcome stay 3 (0.2, 0.2) None "STAY" false true
      outcome moved 1 (0.9, 0.9) None "NEW" true true
      outcome moved 2 (0.8, 0.9) None "NEW" true true
      outcome entered 1 (0.9, 0.95) (Some(0.7, 0.3)) "ENTER Cave" true true
      outcome entered 2 (0.9, 0.9) None "NEW" true false ]

[<Tests>]
let tests =
    testList
        "move summary"
        [ test "outcome rates: right, by label class, false moves, left recall and destination" {
              let summary = MoveSet.summarise outcomes
              Expect.equal summary.Outcomes 7 "outcomes"
              Expect.equal (pair summary.Right) (5, 7) "right"

              Expect.equal
                  (summary.ByLabel |> List.map (fun (label, ratio) -> label, pair ratio))
                  [ "stay", (2, 3); "moved", (2, 2); "enter", (1, 2) ]
                  "enter:<name> is reported as enter"

              Expect.equal (pair summary.FalseMoves) (1, 3) "one stay outcome moved"
              Expect.equal (pair summary.FalseMovesEveryOrder) (1, 3) "by the every-order rule too"
              Expect.equal (pair summary.LeftRecall) (4, 4) "every move outcome left"
              Expect.equal (pair summary.Destination) (1, 1) "only the asked enter outcome counts"
          }

          test "item rates go by the majority of each item's repeats" {
              let summary = MoveSet.summarise outcomes
              Expect.equal (pair summary.FalseMoveItems) (0, 1) "1 of 3 repeats is not a majority"
              Expect.equal (pair summary.LeftRecallItems) (2, 2) "both move items left"
              Expect.equal (pair summary.DestinationItems) (1, 1) "the asked repeat was right"
          }

          test "order flips on either question, and the least mass seen" {
              let summary = MoveSet.summarise outcomes
              Expect.equal (pair summary.LeftFlips) (1, 7) "YES then NO on the false move"
              Expect.equal (pair summary.WhereFlips) (1, 1) "the where question flipped"
              Expect.floatClose Accuracy.high summary.LeastMass 1.0 "every order's odds sum to 1"
          }

          test "no outcomes: empty ratios and no least mass" {
              let summary = MoveSet.summarise []
              Expect.equal summary.Outcomes 0 "none"
              Expect.equal (pair summary.Right) (0, 0) "empty"
              Expect.isTrue (System.Double.IsNaN summary.LeastMass) "NaN"
          } ]
