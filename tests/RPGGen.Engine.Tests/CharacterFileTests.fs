/// A character's file as a person writes it by hand (#582).
module RPGGen.Engine.Tests.CharacterFileTests

open System.Text
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private byHand =
    """{
  // my ranger
  "Hero": {
    "name": "Zoë Marsh",
    "Pronouns": "she/her",
    "Looks": "tall",
    "Class": "Ranger",
    "Array": { "Str": 12, "Dex": "15", "Con": 14, "Int": 8, "Wis": 13, "Cha": 10 },
    "Plus2": "dex",
    "Plus1": "Wisdom",
    "Skills": ["survival", "Animal Handling", "Stealth"],
  },
}"""

let private reason (text: string) = Expect.wantError (CharacterFile.read text) "not read"

[<Tests>]
let tests =
    testList
        "a character's file"
        [ test "what is plain is read as it is meant" {
              let hero = (Expect.wantOk (CharacterFile.read byHand) "read").Hero
              Expect.equal (hero.Name, hero.Class) ("Zoë Marsh", "ranger") "who"
              Expect.equal hero.Pronouns (Some Pronouns.She) "she/her"
              Expect.equal (hero.Concept, hero.Expertise) ("", []) "what is not there is empty"
              Expect.equal (hero.Plus2, hero.Plus1, hero.Array.Dex) (Dexterity, Wisdom, 15) "scores"
              Expect.equal hero.Skills [ Survival; AnimalHandling; Stealth ] "skills"
              Expect.isOk (Creation.pc hero) "and they can begin a tale"
          }

          test "pronouns as people write them" {
              for said, meant in
                  [ "she", Pronouns.She; "He", Pronouns.He; "they / them", Pronouns.They; "it", Pronouns.It ] do
                  let read = CharacterFile.read (byHand.Replace("she/her", said))
                  Expect.equal (read |> Result.map _.Hero.Pronouns) (Ok(Some meant)) said
          }

          test "the hero alone, without the braces around them" {
              let bare =
                  """{"Name":"Odo","Class":"fighter","Array":{"Str":15,"Dex":14,"Con":13,"Int":12,"Wis":10,"Cha":8},"Plus2":"Str","Plus1":"Con"}"""

              Expect.equal (CharacterFile.read bare |> Result.map _.Hero.Name) (Ok "Odo") "read"
          }

          test "what cannot be read is told with its line, in plain words" {
              let gap = reason (byHand.Replace("\"tall\",", "\"tall\""))
              Expect.stringStarts gap "line 7 cannot be read" "the line after the missing comma"

              for from, into, expected in
                  [ "she/her", "xe", "line 5: \"xe\" is none of she, he, they and it"
                    "survival", "juggling", "line 11: \"juggling\" is no skill"
                    "\"dex\"", "\"luck\"", "line 9: \"luck\" is no ability"
                    "\"Str\": 12, ", "", "line 8: the Array has no Str"
                    "\"Class\": \"Ranger\",", "", "there is no \"Class\""
                    "\"tall\"", "7", "line 6: Looks is words"
                    "survival", "dex", "line 11: \"dex\" is no skill"
                    "\"tall\"", "\"tall \\ud83d\"", "stands for no letter" ] do
                  Expect.stringContains (reason (byHand.Replace(from, into))) expected into

              for text in [ ""; "null"; "[]"; "{}"; "{ \"Hero\": "; "{\"Hero\":7}"; "{\"Hero\":{\"Skills\":[7]}}" ] do
                  let told = reason text

                  for word in [ "RPGGen"; "BytePosition"; "JSON"; "record"; "union" ] do
                      Expect.isFalse (told.Contains word) $"{text}: {told}"
          }

          test "a line in a comment is not the one at fault, and the app's own field comes before one like it" {
              let text = byHand.Replace("// my ranger", "// \"Pronouns\": \"she\"").Replace("she/her", "xe")
              Expect.stringStarts (reason text) "line 5" "the real one"

              let twice = byHand.Replace("\"name\": \"Zoë Marsh\"", "\"Name\": \"Zoë\", \"name\": \"a note\"")
              Expect.equal (CharacterFile.read twice |> Result.map _.Hero.Name) (Ok "Zoë") "Name"
          }

          test "the curly apostrophe of an old Windows file" {
              let bytes = Encoding.Latin1.GetBytes(byHand.Replace("Zoë Marsh", "O\u0092Neil"))

              Expect.equal
                  (CharacterFile.read (CharacterFile.textOf bytes) |> Result.map _.Hero.Name)
                  (Ok "O’Neil")
                  "kept"
          }

          test "a file in the old Windows encoding keeps its accents" {
              for encoding in [ Encoding.Latin1; Encoding.UTF8; Encoding.Unicode; Encoding.BigEndianUnicode ] do
                  let bytes = Array.append (encoding.GetPreamble()) (encoding.GetBytes byHand)
                  let read = CharacterFile.read (CharacterFile.textOf bytes)
                  Expect.equal (read |> Result.map _.Hero.Name) (Ok "Zoë Marsh") encoding.WebName
          }

          test "somebody to meet may have a name, a look and little else (#635)" {
              let file (meet: string) =
                  $"""{{ "Hero": {{ "Name": "Ilse", "Pronouns": "she", "Concept": "a baker", "Looks": "a tall woman in white" }}{meet} }}"""

              let ilse = Expect.wantOk (CharacterFile.read (file ", \"Meet\": true")) "read"
              Expect.isTrue (CharacterLibrary.hasNoSheet ilse) "no class"
              Expect.isEmpty (CharacterLibrary.faults ilse) "nothing to mend"
              Expect.equal (CharacterFile.read (Json.serialize ilse)) (Ok ilse) "the app's own file of her"
              Expect.isError (CharacterFile.read (file "")) "a hero needs a class"
              Expect.isError (CharacterFile.read (file ", \"Meet\": false")) "said outright"

              Expect.stringContains
                  (Expect.wantError (CharacterFile.read (file ", \"Meet\": \"maybe\"")) "refused")
                  "Meet is true or false"
                  "told"
          }

          test "the app's own file reads back whole" {
              let hero = (Expect.wantOk (CharacterFile.read byHand) "read").Hero

              for name in [ "Zoë \"the Eel\" Marsh"; "李 Wren" ] do
                  let kept: CharacterLibrary.LibraryCharacter =
                      { Hero = { hero with Name = name }
                        Talk = Some "slowly\nand low"
                        Voice = Some "droll\nand camp"
                        Meet = None
                        Portrait = None
                        From = None }

                  Expect.equal (CharacterFile.read (Json.serialize kept)) (Ok kept) name
          } ]
