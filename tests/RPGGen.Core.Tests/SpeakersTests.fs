/// The quoted lines of a page and who may speak them (#46, docs/design/npc-voices.md): what counts as speech, the
/// question's answer words, and that anything unsure, or a party member's, is the narrator's.
module RPGGen.Core.Tests.SpeakersTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private said (narration: string) = Speakers.quotes narration |> List.map (Speakers.text narration)

let private person (name: string) =
    { (Seq.head world.Characters.Values) with
        Id = CharacterId(Slug.ofName name)
        Name = name }

let private odds (word: string) (chance: float) =
    Some(Map [ word, chance; (if word = "0" then "1" else "0"), 1.0 - chance ])

[<Tests>]
let tests =
    testList
        "Speakers"
        [ test "the party's own lines are what the player wrote in quotation marks (#658)" {
              let lines = Replies.playersLines [ "Osbert" ]

              Expect.equal
                  (lines
                      "\"He's done for...\" said Mira. 'Well, isn't that a shame.' Tobin looks at the dogs' bowl. \u201cYou take his legs\u201d, she adds.")
                  [ "He's done for..."; "Well, isn't that a shame."; "You take his legs" ]
                  "double, single and curly marks; an apostrophe makes none"

              Expect.isEmpty
                  (lines "Mira looks for the 'Blue Door' by the dogs' yard.")
                  "a word quoted for its own sake"

              Expect.equal
                  (lines
                      "\"Your gold,\" says Mira to the barkeep. \"Here you are,\" says the barkeep. Osbert says: \"Take more!\" \"Gladly,\" says Mira.")
                  [ "Your gold,"; "Gladly," ]
                  "what the player writes for others is left out"

              Expect.equal
                  (lines "Mira tells the barkeep, \"Hands up!\"")
                  [ "Hands up!" ]
                  "spoken to somebody, not by them"
          }

          test "a slip in the marks of a typed line is put right, and nothing else is touched (#672)" {
              for typed, mended in
                  [ "'Get lost, buddy!\" shouted Mira, toward the noise.",
                    "\"Get lost, buddy!\" shouted Mira, toward the noise."

                    "\"Get lost, buddy!' shouted Mira.", "\"Get lost, buddy!\" shouted Mira."

                    "\"It is going for it\" said Mira. We must be close\". They look around.",
                    "\"It is going for it\" said Mira. \"We must be close\". They look around."

                    "\"Osbert.....\" I...I'm sure I know that name\" said Mira.",
                    "\"Osbert.....\" \"I...I'm sure I know that name\" said Mira."

                    "\"Osbert!\" said Mira. \"I know it\". \"It rings a bell\" said Bram\"",
                    "\"Osbert!\" said Mira. \"I know it\". \"It rings a bell\" said Bram"

                    "We are here!\" says Bram.", "\"We are here!\" says Bram." ] do
                  Expect.equal (Cues.mendQuotes typed) mended typed

              for typed in
                  [ "Mira says \"I said 'no!' to him\" and leaves."
                    "\"Well, isn't that a shame.\" Tobin looks at the dogs' bowl."
                    "'Go.' says Mira. \"Now!\" says Bram."
                    "Mira looks for the 'Blue Door'."
                    "\"Hello there, says Mira"
                    "We climb." ] do
                  Expect.equal (Cues.mendQuotes typed) typed "as it was"
          }

          test "speech is what ends in a stop, a comma or a dash; straight and curly marks alike" {
              Expect.equal
                  (said
                      "\"Go home,\" she says. They call him \"criminal\" here.\n\n\u201cNo bell\u2014\u201d he begins.")
                  [ "\"Go home,\""; "\u201cNo bell\u2014\u201d" ]
                  "two lines of speech"
          }

          test "a paragraph with a mark that has no pair has no speech; the next one still does" {
              Expect.equal
                  (said "\"Go home, she says. \"Now!\" he adds.\n\"Wait.\"")
                  [ "\"Wait.\"" ]
                  "the sure paragraph only"
          }

          test "beasts do not talk, and people of one name and the same pronouns count once (#345)" {
              let wolf =
                  { person "Grey Wolf" with
                      StatBlock = Some "wolf" }

              let first = person "Smuggler"

              Expect.equal
                  (Speakers.talkers [ wolf; first; person "Smuggler 2"; person "Tam" ] |> List.map _.Name)
                  [ "Smuggler"; "Tam" ]
                  "who can be asked about"

              let she =
                  { person "Smuggler 2" with
                      Pronouns = Some Pronouns.She }

              Expect.equal
                  (Speakers.talkers [ first; she ] |> List.map _.Name)
                  [ "Smuggler"; "Smuggler 2" ]
                  "a voice each"
          }

          test "the answer words are numbers, then 0; nothing is asked with only the party there, or a crowd over nine" {
              let party = [ CharacterId "mira" ]
              let mira, tam = person "Mira", person "Tam"

              Expect.equal
                  (Speakers.words party [ mira; tam ])
                  (Some [ "1", Some mira; "2", Some tam; "0", None ])
                  "a number each"

              Expect.isNone (Speakers.words party [ mira ]) "only the party"
              Expect.isSome (Speakers.words [] [ mira ]) "a hero with a voice of their own (#654)"
              Expect.isNone (Speakers.words party []) "nobody"
              Expect.isNone (Speakers.words party (List.init 10 (fun index -> person $"Guard {index}"))) "ten people"
          }

          test "a voice needs both orders sure; a party member, 0 and a missing answer are the narrator" {
              let party = [ CharacterId "mira" ]
              let tam = person "Tam"
              let words = Expect.wantSome (Speakers.words party [ person "Mira"; tam ]) "asked"
              let verdict = Speakers.verdict party words
              Expect.equal (verdict [ odds "2" 0.9; odds "2" 0.8 ]) (Some tam) "Tam in both"
              Expect.isNone (verdict [ odds "2" 0.9; odds "2" 0.6 ]) "one order unsure"
              Expect.isNone (verdict [ odds "2" 0.9; None ]) "one order unanswered"
              Expect.isNone (verdict [ odds "1" 0.9; odds "1" 0.9 ]) "a party member"
              Expect.isNone (verdict [ odds "0" 0.9; odds "0" 0.9 ]) "someone else"
          }

          test "a man or a woman, only from the words straight after the quote" {
              let sounds (narration: string) = Speakers.sounds narration (Speakers.quotes narration).Head
              Expect.equal (sounds "\"Go,\" he grunts.") (Some Pronouns.He) "he"
              Expect.equal (sounds "\"Go,\" she says.") (Some Pronouns.She) "she"
              Expect.equal (sounds "\"Go.\" the man calls.") (Some Pronouns.He) "the man"
              Expect.equal (sounds "\"Go,\" her voice cracks.") (Some Pronouns.She) "her voice"

              for narration, why in
                  [ "\"Sit,\" Maren says to Bram, and he sits.", "the listener, later"
                    "\"Go,\" the Warden tells her.", "the listener"
                    "\"Go,\" the Warden grunts, his voice low.", "after a name: not sure enough"
                    "\"Go,\" her brother says.", "her brother is no woman"
                    "\"Go,\" the manservant says.", "a longer word"
                    "\"Who goes there?\" She draws her blade.", "a new sentence"
                    "\"Go.\"", "nothing after" ] do
                  Expect.isNone (sounds narration) why
          } ]
