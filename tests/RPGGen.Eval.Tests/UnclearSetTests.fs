/// The unclear-line sets and their score (#297, UnclearSet), without a model.
module RPGGen.Eval.Tests.UnclearSetTests

open System.IO
open Expecto
open RPGGen.Eval

let private item id asks given : UnclearSet.Item =
    { Id = id
      Shape = "one"
      Fixture = "wolves-fight"
      Input = "words"
      Asks = asks
      Given = given }

let private outcome item repeat asked : UnclearSet.Outcome =
    { Item = item
      Repeat = repeat
      Asked = asked
      Nobody = false
      QuestionSeconds = 0.0
      Error = None }

[<Tests>]
let tests =
    testList
        "unclear lines"
        [ test "every set loads, its heroes can act in its fixtures, and no id is used twice" {
              for set in [ "unclear-tuning"; "unclear-blind"; "unclear-blind2"; "unclear-blind3"; "orders" ] do
                  let items = UnclearSet.items (Path.Combine(Context.repoRoot, "evals", "labelled")) set
                  Expect.isNonEmpty items set
                  Expect.isEmpty (items |> List.collect UnclearSet.problems) set
                  Expect.equal (items |> List.distinctBy _.Id |> List.length) items.Length $"{set}: ids"
          }

          test "a hero who is down is never one to ask about" {
              Expect.equal (UnclearSet.able "wolves-down") [ "bram" ] "Mira is down"
          }

          test "one needless question in any repeat counts; a line that gives nobody an act is caught in most repeats" {
              let clear = item "clear" [] [ "mira"; "bram" ]
              let half = item "half" [ "bram" ] [ "mira" ]
              let vague = item "vague" [ "mira"; "bram" ] []

              let summary =
                  UnclearSet.summarise
                      [ outcome clear 1 []
                        outcome clear 2 []
                        outcome clear 3 [ "bram" ]
                        outcome half 1 []
                        outcome half 2 []
                        outcome half 3 []
                        outcome vague 1 [ "mira"; "bram" ]
                        { outcome vague 2 [ "mira" ] with
                            Nobody = true
                            QuestionSeconds = 0.4 }
                        outcome vague 3 []
                        { outcome vague 4 [] with
                            Error = Some "no answer" } ]

              Expect.equal (summary.Needless.Hits, summary.Needless.Of) (1, 2) "needless"
              Expect.equal summary.NeedlessIds [ "clear" ] "which"

              Expect.equal
                  (summary.Caught.Hits, summary.Caught.Of)
                  (0, 1)
                  "caught: the half-covered line does not count"

              Expect.equal summary.MissedIds [ "vague" ] "asked about both in one repeat of three"
              Expect.equal summary.NobodyIds [ "vague" ] "read as giving nobody an act, once"
              Expect.equal summary.Errors 1 "errors apart"
          }

          test "a fight orders item guards by its labels: no-order is asked about, any other label is not" {
              let orders: FightOrders.Item =
                  { Fixture = "wolves-down"
                    Input = "Bram stands over Mira."
                    Labels = [ "kind:bram:attack"; "no-order:mira" ] }

              let item = UnclearSet.ofOrders "dev" 0 orders
              Expect.equal (item.Asks, item.Given) ([], [ "bram" ]) "Mira is down, so nobody asks about her"
          } ]
