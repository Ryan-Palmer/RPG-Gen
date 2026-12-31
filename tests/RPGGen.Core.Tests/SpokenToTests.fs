/// A hero who is only spoken to in a fight (docs/design/spoken-to.md).
module RPGGen.Core.Tests.SpokenToTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"

let private act actor kind : PlannedAction =
    { Actor = actor
      Intent = "acts"
      Kind = kind }

let private blow = act miraId (Attack(CharacterId "wolf", None))
let private check = act bramId (Check("a try", SkillCheck Perception, Medium, Normal, None))
let private asked input orders = SpokenTo.asks world input orders |> List.map _.Id

[<Tests>]
let tests =
    testList
        "only spoken to"
        [ test "asked when a named hero has a soft order beside another's, in words with speech" {
              for input in
                  [ "Mira strikes the wolf. \"Bram, mind your footing!\""
                    "Mira strikes and tells Bram to take heart."
                    "mira hits it. nice one bram, that was close"
                    "bram, watch out. mira hits it" ] do
                  for soft in [ check; act bramId (Dodge "ducks"); act bramId (NoRoll "nods") ] do
                      Expect.equal (asked input [ blow; soft ]) [ bramId ] input
          }

          test "never asked" {
              let said = "Mira strikes. \"Bram, shoot him!\""
              Expect.isEmpty (asked said [ blow; { blow with Actor = bramId } ]) "a blow is his act"
              Expect.isEmpty (asked said [ blow; check; { blow with Actor = bramId } ]) "or one of two is"
              let pleads = act bramId (Check("yield", SkillCheck Persuasion, Medium, Normal, None))
              Expect.isEmpty (asked "Bram calls on it to yield while Mira strikes." [ blow; pleads ]) "his own plea"

              for words in
                  [ "Bram tells Mira that the goblin favours its left leg."
                    "Bram, grinning, tells Mira to take heart."
                    "Bram just lowers his sword and tells Mira to breathe."
                    "\"Let's be sensible,\" says Bram." ] do
                  Expect.isEmpty (asked words [ blow; check ]) $"the one who speaks: {words}"

              for words in
                  [ "Mira strikes and tells Bram she loves these fights."
                    "Mira strikes and grumbles to Bram that this is the last time." ] do
                  Expect.isNonEmpty (asked words [ blow; check ]) $"the one spoken to: {words}"

              Expect.isEmpty (asked said [ check ]) "nobody else acts"
              Expect.isEmpty (asked "Mira strikes and shouts." [ blow; check ]) "he is not named"
              Expect.isEmpty (asked "Mira strikes while Bram looks for a way out." [ blow; check ]) "nobody speaks"
          }

          test "only a clear NONE in both orders" {
              let odds none = Some(Map [ "NONE", none; "ACT", 1.0 - none ])
              Expect.isTrue (SpokenTo.isOnlySpokenTo [ odds 0.95; odds 0.92 ]) "sure"
              Expect.isFalse (SpokenTo.isOnlySpokenTo [ odds 0.95; odds 0.8 ]) "one in doubt"
              Expect.isFalse (SpokenTo.isOnlySpokenTo [ odds 0.95; None ]) "no answer"
          } ]
