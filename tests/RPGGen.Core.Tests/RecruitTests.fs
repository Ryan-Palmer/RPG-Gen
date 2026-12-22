module RPGGen.Core.Tests.RecruitTests

open Expecto
open RPGGen.Core

let private odds word share =
    Recruit.words
    |> List.map (fun other -> other, (if other = word then share else (1.0 - share) / 2.0))
    |> Map.ofList
    |> Some

[<Tests>]
let tests =
    testList
        "asking someone to join (#224)"
        [ test "a tier needs both orders clear; any doubt is the middle one" {
              let read = Recruit.tier
              Expect.equal (read [ odds "READY" 0.9; odds "READY" 0.9 ]) Recruit.Eager "eager"
              Expect.equal (read [ odds "BOUND" 0.9; odds "BOUND" 0.9 ]) Recruit.Unwilling "unwilling"
              Expect.equal (read [ odds "READY" 0.9; odds "READY" 0.7 ]) Recruit.Persuadable "one order unsure"
              Expect.equal (read [ odds "READY" 0.9; None ]) Recruit.Persuadable "no odds"
              Expect.equal (read []) Recruit.Persuadable "a failed call"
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
