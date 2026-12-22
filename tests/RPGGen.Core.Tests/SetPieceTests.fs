/// Set pieces (#254, docs/design/set-pieces.md): which of a page's actions count as an attempt.
module RPGGen.Core.Tests.SetPieceTests

open Expecto
open RPGGen.Core

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"

let private die =
    { Faces = [ 9 ]
      Kept = 9
      Modifier = 0
      Total = 9
      Advantage = Normal }

let private action who kind =
    { Actor = who
      Intent = "acts"
      Kind = kind }

let private check = SkillCheck Performance

[<Tests>]
let tests =
    testList
        "set pieces: attempts"
        [ test "a refusal, a rest and a stranger's act are none; a failed roll is one that cannot meet a part" {
              let rolled success = Checked(mira, check, 15, die, success)

              let played =
                  [ action mira (NoRoll "speaks"), [ Unrolled mira ]
                    action mira (Impossible "no wings"), [ Refused(mira, "no wings") ]
                    action bram (TakeRest ShortRest), [ Unrolled bram ]
                    action (CharacterId "old-tam") (NoRoll "waves"), [ Unrolled(CharacterId "old-tam") ]
                    action mira (Check("dance", check, Medium, Normal, None)), [ rolled true ]
                    action mira (Check("dance", check, Medium, Normal, None)), [ rolled false ] ]

              Expect.equal
                  (SetPieces.attempts [ mira; bram ] played |> List.map _.CameOff)
                  [ true; true; false ]
                  "three attempts, the last one failed"
          }

          test "a spell comes off unless everyone it aims at saves against it" {
              let cast = action mira (Cast(SpellId "charm-person", []))
              let save success = Checked(CharacterId "old-tam", SavingThrow Wisdom, 13, die, success)
              let cameOff rolls = (SetPieces.attempts [ mira ] [ cast, rolls ]).Head.CameOff
              Expect.isFalse (cameOff [ save true ]) "saved"
              Expect.isTrue (cameOff [ save false ]) "failed the save"
              Expect.isTrue (cameOff [ save true; save false ]) "one of two failed"
          } ]
