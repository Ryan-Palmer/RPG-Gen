module RPGGen.Core.Tests.CausesTests

open Expecto
open RPGGen.Core

let private mira = CharacterId "mira"
let private odds fear alarm anger = Some(Map [ "FEAR", fear; "ALARM", alarm; "ANGER", anger ])

[<Tests>]
let tests =
    testList
        "causes (#281)"
        [ test "only Poisoned and Frightened on a party member are asked about" {
              Expect.equal
                  (Causes.askedAbout [ mira ] (AddCondition(mira, Poisoned, None)))
                  (Some(mira, Poisoned))
                  "Poisoned"

              Expect.isNone
                  (Causes.askedAbout [ mira ] (AddCondition(CharacterId "wolf", Frightened, None)))
                  "someone else"

              Expect.isNone (Causes.askedAbout [ mira ] (AddCondition(mira, Prone, None))) "Prone"
              Expect.isNone (Causes.askedAbout [ mira ] (RemoveCondition(mira, Frightened))) "taking one away"
          }

          test "dropped only when the other answers hold the threshold together in both orders" {
              let noCause = Causes.noCause Frightened
              Expect.isTrue (noCause [ odds 0.1 0.5 0.4; odds 0.2 0.8 0.0 ]) "alarm and anger together"
              Expect.isFalse (noCause [ odds 0.1 0.5 0.4; odds 0.5 0.5 0.0 ]) "one order is not sure"
              Expect.isFalse (noCause [ odds 0.0 0.9 0.1; None ]) "missing odds keep it"
              Expect.isFalse (noCause [ odds 0.0 0.3 0.1; odds 0.0 0.9 0.1 ]) "too little mass keeps it"
              Expect.isFalse (noCause []) "nothing asked"
          } ]
