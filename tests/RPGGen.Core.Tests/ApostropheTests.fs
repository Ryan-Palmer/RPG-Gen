/// A curly apostrophe is the same letter as a straight one to every word matcher (#217).
module RPGGen.Core.Tests.ApostropheTests

open Expecto
open RPGGen.Core

[<Tests>]
let tests =
    testList
        "apostrophes"
        [ test "Pacing.words keeps a curly possessive whole" {
              Expect.equal (Pacing.words "Mira’s blade") [| "mira's"; "blade" |] "two words, apostrophe straightened"
          }

          test "Pacing.words gives the same words for both apostrophes" {
              let text = "Pip’s sword, don’t drop it, O’Hara said."
              Expect.equal (Pacing.words text) (Pacing.words (text.Replace('’', '\''))) "same words"
              Expect.contains (Pacing.words text) "don't" "contraction whole"
              Expect.contains (Pacing.words text) "o'hara" "name whole"
          }

          test "a quote mark alone is no word" {
              Expect.equal
                  (Pacing.words "she said ' hello ’ there")
                  [| "she"; "said"; "hello"; "there" |]
                  "no lone quotes"
          }

          test "phrases are the same under both apostrophes" {
              let text = "Mira’s blade can’t cut what Mira’s eyes won’t see"
              Expect.equal (Pacing.phrases text) (Pacing.phrases (text.Replace('’', '\''))) "same phrases"
          }

          test "nameKey ignores the kind of apostrophe" {
              Expect.equal (Names.nameKey "Sean O’Hara") (Names.nameKey "Sean O'Hara") "same key"
          }

          test "hasWord finds a name with either apostrophe, whichever the text or the word uses" {
              for word in [ "o'hara"; "o’hara" ] do
                  for text in [ "o'hara waves"; "o’hara waves"; "she thanks o’hara." ] do
                      Expect.isTrue (Cues.hasWord word text) $"{word} in {text}"
          }

          test "hasWord still needs a whole word" {
              Expect.isFalse (Cues.hasWord "pip" "the pipe’s end") "pip is not in pipe’s"
              Expect.isTrue (Cues.hasWord "pip" "pip’s blade") "pip in pip’s"
          }

          test "a master's name does not name the servant, and a short or accented name names its own (#582)" {
              let names name text = Cues.namesSomeone name (Slug.ofName name) text
              Expect.isFalse (names "Vane's Clerk" "I ask Vane what he wants") "Vane is somebody else"
              Expect.isTrue (names "Vane's Clerk" "I ask the clerk what Vane wants") "the clerk"
              Expect.isFalse (PlayersView.named "Vane’s Clerk" "Vane is here") "as written, too"
              Expect.isTrue (PlayersView.named "Bo" "Bo and Mira cross the bridge") "two letters"
              Expect.isFalse (PlayersView.named "Bo" "Bob crosses it") "a whole word"
              Expect.isTrue (PlayersView.named "Zoë" "Zoë and Mira cross the bridge") "an accent"
              Expect.isTrue (names "Zoë" "I follow zoë") "typed small"
              Expect.isTrue (PlayersView.named "Vane's Clerk" "Vane’s clerk sold the key") "the whole name, in any case"
              Expect.isTrue (names "Old Bo" "I ask Bo") "Old Bo is Bo"
              Expect.isFalse (names "Old Bo" "we climb the old tree") "and no old tree"
              Expect.isFalse (names "Al" "we buy two ales") "nor is Al an ale"
              Expect.isFalse (names "Old Man in Grey" "we sit in the inn") "a little word names nobody"
          }

          test "namesSomeone sees O’Hara however it is typed" {
              Expect.isTrue (Cues.namesSomeone "Sean O'Hara" "sean-o-hara" "I wave at sean o’hara") "curly in text"
              Expect.isTrue (Cues.namesSomeone "Sean O’Hara" "sean-o-hara" "I wave at Hara's friend") "curly in name"
          } ]
