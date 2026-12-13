/// The rulings set (#181): every item is scored and asked, and the answer its label stands for reaches that label
/// through the real Core rulings, so the question arm can score every item.
module RPGGen.Eval.Tests.RulingsSetTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private items =
    lazy (RulingsSet.load (System.IO.Path.Combine(Program.repoRoot, "evals", "labelled", "rulings.json")))

/// The answer a label stands for.
let private answerFor (item: RulingsSet.Item) =
    match item.Ruling, item.Label with
    | "contest", "Grappled" -> ContestAnswer Grapple
    | "contest", "Prone" -> ContestAnswer ShoveDown
    | "contest", _ -> ContestAnswer NoHold
    | "drink", label -> DrinkAnswer(label = "drink")
    | "stabilise", "none" -> TendAnswer None
    | "stabilise", id -> TendAnswer(Some(CharacterId id))
    | _, label -> CureAnswer(label = "cure")

[<Tests>]
let tests =
    testList
        "rulings set"
        [ test "every item is scored and its question asked" {
              Expect.isEmpty (RulingsSet.problems items.Value) "no problems"
              Expect.equal items.Value.Length 43 "43 items"
          }

          test "play asks contest, drink and stabilise, never cure (Ryan, 12 Dec)" {
              for item in items.Value do
                  let world = Fixtures.world item.Fixture
                  let asked = (RPGGen.Engine.Pipeline.rulingQuestion world item.Action).IsSome
                  Expect.equal asked (item.Ruling <> "cure") item.Action.Intent

                  Expect.isTrue
                      (RPGGen.Engine.Pipeline.rulingQuestionWith true world item.Action).IsSome
                      $"--cure asks it: {item.Action.Intent}"
          }

          test "the label's answer reaches the label on every item" {
              for item in items.Value do
                  Expect.equal (RulingsSet.ruled (Some(answerFor item)) item) item.Label item.Action.Intent
          }

          test "the words' baseline: every plain item right, every tricky one wrong but #172's six" {
              // The six tricky items #172 fixed in the words (docs/design/rulings-questions.md section 3).
              let fixed172 =
                  set
                      [ "Bram grapples the wolf with his free hand."
                        "Bram grabs the wolf before it can escape."
                        "Bram tackles the wolf so it cannot slip away."
                        "Mira doesn't wait and drinks her potion."
                        "Mira does not hesitate and drinks her potion."
                        "Without hesitation Mira drinks her potion." ]

              let outcomes = RulingsSet.wordsOnly items.Value
              let right (outcome: RulingsSet.Outcome) = outcome.Words = outcome.Item.Label
              let ofKind kind = outcomes |> List.filter (fun outcome -> outcome.Item.Kind = kind)
              Expect.allEqual (ofKind "plain" |> List.map right) true "plain"

              for outcome in ofKind "tricky" do
                  Expect.equal (right outcome) (fixed172.Contains outcome.Item.Input) outcome.Item.Input

              Expect.equal (RulingsSet.summarise outcomes).All.Words 30 "30 of 43 (docs/design/rulings-questions.md)"
          }

          test "an unclear answer falls back to the words" {
              let item = items.Value |> List.find (fun item -> item.Ruling = "drink" && item.Kind = "tricky")

              let ask _ _ = task { return Some([ None; None ], None, []) }

              let outcomes = (RulingsSet.run ask [ item ] 1 ignore).Result
              Expect.equal outcomes.Head.Question outcomes.Head.Words "the words decide"
              Expect.isTrue outcomes.Head.Asked "asked"
              Expect.equal (RulingsSet.summarise outcomes).All.Unclear 1 "counted as unclear"
          } ]
