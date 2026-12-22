module RPGGen.Core.Tests.RecruitTests

open Expecto
open RPGGen.Core

let private yes share = Some(Map [ "YES", share; "NO", 1.0 - share ])

let private read held drawn = Recruit.tier { Held = held; Drawn = drawn }

[<Tests>]
let tests =
    testList
        "asking someone to join (#224)"
        [ test "held or drawn, in both orders; both, neither and any doubt are the middle" {
              let sure, never = [ yes 0.9; yes 0.9 ], [ yes 0.1; yes 0.1 ]
              Expect.equal (read never sure) Recruit.Eager "drawn, not held"
              Expect.equal (read sure never) Recruit.Unwilling "held, not drawn"
              Expect.equal (read sure sure) Recruit.Persuadable "both"
              Expect.equal (read never never) Recruit.Persuadable "neither"
              Expect.equal (read never [ yes 0.9; yes 0.7 ]) Recruit.Persuadable "one order unsure"
              Expect.equal (read never [ yes 0.9; None ]) Recruit.Persuadable "no odds"
              Expect.equal (read [] []) Recruit.Persuadable "a failed call"
          }

          test "only a friend who is eager comes without a roll, and someone hostile is always hardest" {
              let unrolled =
                  [ for attitude in [ Friendly; Indifferent; Hostile ] do
                        for tier in [ Recruit.Eager; Recruit.Persuadable; Recruit.Unwilling ] do
                            if (Recruit.roll attitude tier).IsNone then
                                attitude, tier ]

              Expect.equal unrolled [ Friendly, Recruit.Eager ] "one case"
              Expect.equal (Recruit.roll Hostile Recruit.Eager) (Some(Hard, Disadvantage)) "hostile"
              Expect.equal (Recruit.roll Friendly Recruit.Unwilling) (Some(Hard, Disadvantage)) "a friend held back"
          } ]
