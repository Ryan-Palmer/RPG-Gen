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

          test "who speaks to the DM" {
              for line in
                  [ "DM, is that goblin dead?"
                    "Hey DM, that was great."
                    "can we have less fighting please dm"
                    "Out of character: how long is this tale?"
                    "Narrator, who was the woman at the well?"
                    "Please could the dungeon master use shorter paragraphs?" ] do
                  Expect.isTrue (SheetTalk.speaksToDm [] line) line

              for line in
                  [ "I will wait for the narrator to describe what happens."
                    "Mira asks the storyteller for a tale."
                    "Bram says \"Narrator, more ale!\""
                    "/check insight DM"
                    "How far is it to the tower?" ] do
                  Expect.isFalse (SheetTalk.speaksToDm [] line) line

              // The word that names somebody who is here is theirs; "DM" is nobody's.
              let here = [ "The Blind Storyteller"; "Oswin, dungeon master of the old gaol" ]
              Expect.isFalse (SheetTalk.speaksToDm here "Storyteller, who built the tower?") "a storyteller is here"
              Expect.isFalse (SheetTalk.speaksToDm here "Dungeon master, open the cell!") "so is a dungeon master"
              Expect.isTrue (SheetTalk.speaksToDm here "Narrator, who built the tower?") "no narrator is"
              Expect.isTrue (SheetTalk.speaksToDm here "DM, does the storyteller lie?") "the DM all the same"
          }

          test "the question in a line is told from the act" {
              let parts line = SheetTalk.parts [] line |> Option.map (fun put -> put.Question, put.Act, put.ActFirst)

              Expect.equal
                  (parts
                      "DM, hang on: wasn't he down a moment ago? Is he still lying there?\"Twelve gold? You're the one in the mud.\" Bram kicks the blade away.")
                  (Some(
                      "DM, hang on: wasn't he down a moment ago? Is he still lying there?",
                      Some "\"Twelve gold? You're the one in the mud.\" Bram kicks the blade away.",
                      false
                  ))
                  "asked first"

              Expect.equal
                  (parts "Bram strikes the wolf. Dungeon master, does anybody see? Is it dead?")
                  (Some("Dungeon master, does anybody see? Is it dead?", Some "Bram strikes the wolf.", true))
                  "asked after the act"

              for line in
                  [ "Hey DM, Mira cast Light and you had her swing a book. Does she still have both slots?"
                    "DM, Mira grabs the rope and jumps. Does she make it? Bram follows her."
                    "DM, Bram pushes the door open. He goes in first."
                    "Bram drinks the potion. GM, put the hit points back on please."
                    "Mira asks Tam where the boat is. Bram waits." ] do
                  Expect.isNone (SheetTalk.parts [] line) line
          }

          test "the reply asks what those do who can act" {
              Expect.stringEnds (SheetTalk.reply [ "Mira"; "Bram" ]) "What do Mira and Bram do?" "two"
              Expect.stringEnds (SheetTalk.reply [ "Mira" ]) "What does Mira do?" "one"
              Expect.stringEnds (SheetTalk.reply []) "What happens next?" "nobody"
          } ]
