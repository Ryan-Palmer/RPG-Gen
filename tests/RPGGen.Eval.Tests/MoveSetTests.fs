/// The who-moved sets (#391, MoveSet): the frozen files load, and the marks W1 to W9 count what the design says.
module RPGGen.Eval.Tests.MoveSetTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Eval

let private set name = MoveSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", name + ".json"))

let private item (id: string) (who: string) (where: string option) (movedTo: string option) : MoveSet.Item =
    { Id = id
      Here = "Beach"
      HereIs = "Shingle."
      Exits = [ "Cave" ]
      Party = [ "Mira"; "Bram" ]
      Earlier = []
      Input = "x"
      Beat = "x"
      Made = [ "Ferry" ]
      MovedTo = movedTo
      ByQuestion = false
      Who = who
      Where = where }

let private outcome (item: MoveSet.Item) (repeat: int) (choice: string) : MoveSet.Outcome =
    { Item = item
      Repeat = repeat
      Check =
        { Words = [ "HERE"; "GONE" ]
          Odds = [ Some(Map [ "HERE", 0.6; "GONE", 0.3 ]) ]
          Heroes = None
          WhereWords = None
          WhereOdds = None
          Choice = choice
          Moved = false }
      Right = MoveSet.after item choice = MoveSet.truth item
      Seconds = 1.0 }

let private pair (ratio: Stats.Ratio) = ratio.Hits, ratio.Of

[<Tests>]
let tests =
    testList
        "who-moved sets (#391)"
        [ test "the frozen sets load, with ids of their own and labels that parse" {
              for name, size in [ "who-tune", 372; "who-gate", 320; "who-blind", 60 ] do
                  let items = set name
                  Expect.equal items.Length size name
                  Expect.isEmpty (items |> List.collect MoveSet.problems) $"{name}: no problems"
                  Expect.equal (items |> List.distinctBy _.Id |> List.length) size $"{name}: ids unique"
          }

          test "an item is asked as the app would ask it" {
              let question = MoveSet.question (item "a" "ALL" (Some "Cave") (Some "Cave"))
              Expect.equal (question.Walking |> List.map snd) [ "Mira"; "Bram" ] "the heroes"
              Expect.equal question.Moved (Some(LocationId "Cave", "Cave")) "the state's own move"

              Expect.equal
                  (question.Places |> List.map (fun (word, _, name) -> word, name))
                  [ "ONE", "Ferry"; "TWO", "Cave" ]
                  "made, then the ways out"
          }

          test "the state after a choice, and where a found move goes" {
              let still, moved = item "a" "ALL" (Some "Cave") None, item "b" "ALL" (Some "ROAD") (Some "Cave")
              Expect.equal (MoveSet.after still "STAY") MoveSet.Together "left alone: as it was"
              Expect.equal (MoveSet.after moved "STAY") MoveSet.Moved "left alone: as it was"
              Expect.equal (MoveSet.after moved "BACK") MoveSet.Together "taken out"
              let asked = { moved with ByQuestion = true }
              Expect.isNone (MoveSet.question asked).Moved "a move the old question made is not the answer's"
              Expect.equal (MoveSet.before asked) MoveSet.Moved "the state of that day had it"
              Expect.equal (MoveSet.after asked "STAY") MoveSet.Together "nobody makes it now"
              Expect.equal (MoveSet.after still "ALONE Bram") (MoveSet.Alone "Bram") "one hero"
              Expect.equal (MoveSet.after still "ENTER Cave") MoveSet.Moved "found"
              Expect.isTrue (MoveSet.placed still "ENTER Cave") "the readers' place"
              Expect.isFalse (MoveSet.placed still "NEW") "not theirs"
              Expect.isTrue (MoveSet.placed moved "NEW") "on the road"
              let far = item "c" "ALL" (Some "Far Isle") None
              Expect.isTrue (MoveSet.placed far "NEW") "a place that was not offered"
          }

          test "each mark counts its own items, by most of the repeats" {
              let quiet = item "quiet" "NOBODY" None None
              let undone = item "undone" "NOBODY" None (Some "Cave")
              let missed = item "missed" "ALL" (Some "Cave") None
              let kept = item "kept" "ALL" (Some "Cave") (Some "Cave")
              let one = item "one" "Bram" (Some "Cave") (Some "Cave")

              let summary =
                  MoveSet.summarise
                      [ outcome quiet 1 "NEW"
                        outcome quiet 2 "STAY"
                        outcome quiet 3 "STAY"
                        outcome undone 1 "BACK"
                        outcome missed 1 "ENTER Cave"
                        outcome kept 1 "ALONE Mira"
                        outcome one 1 "ALONE Bram" ]

              Expect.equal (pair summary.NewFalseMoves) (0, 1) "W1: one of three is not most"
              Expect.equal (pair summary.FalseLines) (1, 4) "W2: the line on kept"
              Expect.equal (pair summary.TrueMovesLost) (1, 1) "W3"
              Expect.equal (pair summary.MissedMovesFound) (1, 1) "W4"
              Expect.equal (pair summary.OneHeroRight) (1, 1) "W5"
              Expect.equal (pair summary.FalseMovesUndone) (1, 1) "W6"
              Expect.equal (pair summary.Right) (4, 5) "W7"
              Expect.equal (pair summary.RightBefore) (2, 5) "today"
              Expect.equal (pair summary.FoundMovesPlaced) (1, 1) "W9"
              Expect.equal (pair summary.FalseMoves) (0, 3) "W8"
              Expect.equal summary.Wrong.Length 1 "the one wrong item is named"
              Expect.floatClose Accuracy.medium summary.LeastMass 0.9 "the least mass"
          } ]
