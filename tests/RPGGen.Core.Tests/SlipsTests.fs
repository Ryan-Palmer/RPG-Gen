module RPGGen.Core.Tests.SlipsTests

open Expecto
open RPGGen.Core

let private odds slip struck fall = Some(Map [ "SLIP", slip; "STRUCK", struck; "FALL", fall ])
let private mira = CharacterId "mira"
let private bram = CharacterId "bram"

[<Tests>]
let tests =
    testList
        "slips"
        [ test "only bludgeoning Damage on someone no damaging Fall covers is asked about" {
              let bruise = Damage(mira, "slipped on the steps", Nuisance, Bludgeoning)
              let burn = Damage(mira, "the brazier", Nuisance, Fire)
              let askedAbout = Slips.askedAbout [ bruise; burn ]
              Expect.equal (askedAbout bruise) (Some mira) "bludgeoning"
              Expect.isNone (askedAbout burn) "fire is never asked about"
              Expect.isNone (askedAbout (SetFact("steps", "slick"))) "another op"
          }

          test "a damaging Fall covers its faller; a short one does not, and others are still asked about" {
              let bruise = Damage(mira, "the fall", Nuisance, Bludgeoning)
              let other = Damage(bram, "a falling stone", Deadly, Bludgeoning)

              Expect.isNone
                  (Slips.askedAbout [ Fall(mira, 30, "off the cliff"); bruise; other ] bruise)
                  "covered by a 30-foot fall"

              Expect.equal
                  (Slips.askedAbout [ Fall(mira, 30, "off the cliff"); bruise; other ] other)
                  (Some bram)
                  "someone else"

              Expect.equal
                  (Slips.askedAbout [ Fall(mira, 5, "off a wall"); bruise ] bruise)
                  (Some mira)
                  "a 5-foot fall does no damage"
          }

          test "SLIP must win every order by the threshold; any missing odds keep the Damage" {
              Expect.isTrue (Slips.onlySlipped [ odds 0.95 0.03 0.02; odds 0.8 0.1 0.1 ]) "confident in both orders"
              Expect.isFalse (Slips.onlySlipped [ odds 0.95 0.03 0.02; odds 0.5 0.4 0.1 ]) "one order unsure"
              Expect.isFalse (Slips.onlySlipped [ odds 0.95 0.03 0.02; None ]) "missing odds"
              Expect.isFalse (Slips.onlySlipped [ odds 0.3 0.0 0.0; odds 0.3 0.0 0.0 ]) "too little mass"
              Expect.isFalse (Slips.onlySlipped []) "no orders"
          } ]
