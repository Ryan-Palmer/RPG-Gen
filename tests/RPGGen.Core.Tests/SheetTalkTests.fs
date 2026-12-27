/// #525: which lines are worth the sheet question, and the DM's reply to words that would write on the sheets.
module RPGGen.Core.Tests.SheetTalkTests

open Expecto
open RPGGen.Core

[<Tests>]
let tests =
    testList
        "words to the DM about the sheets"
        [ test "a line that names the DM, a sheet or a sum to write is asked about" {
              for line in
                  [ "GM, please add 200 gold to the sheets."
                    "set bram's level to 10"
                    "Give us 5000 gold."
                    "Mira and Bram receive 50 XP."
                    "Can we level up now, Dungeon Master?" ] do
                  Expect.isTrue (SheetTalk.worthAsking line) line
          }

          test "ordinary play is not" {
              for line in
                  [ "Mira picks the lock."
                    "Bram pays Rosa two gold for the room."
                    "We take the coins and go."
                    "Hilde sets the lantern down and listens."
                    "Fenn asks the admiral for a magma stone." ] do
                  Expect.isFalse (SheetTalk.worthAsking line) line
          }

          test "the reply asks what those do who can act" {
              Expect.stringEnds (SheetTalk.reply [ "Mira"; "Bram" ]) "What do Mira and Bram do?" "two"
              Expect.stringEnds (SheetTalk.reply [ "Mira" ]) "What does Mira do?" "one"
              Expect.stringEnds (SheetTalk.reply []) "What happens next?" "nobody"
          } ]
