/// How alike pages are across worlds (#381; docs/evals.md "Sameness").
module RPGGen.Eval.Tests.SamenessTests

open Expecto
open RPGGen.Core
open RPGGen.Eval
open RPGGen.Tests

let private page (beat: string) (narration: string) (events: Event list) : Page =
    { Blank.page 1 with
        Beat = beat
        Narration = narration
        Events = events }

[<Tests>]
let tests =
    testList
        "sameness"
        [ test "image words drop grammar and join a plural to its singular" {
              Expect.equal
                  (SamenessMetrics.imageWords "The shadows and a shadow crossed the glass.")
                  [| "shadow"; "shadow"; "crossed"; "glass" |]
                  "words"
          }

          test "a word counts by its lowest share over the worlds, so one world's own words are not house words" {
              let found =
                  SamenessMetrics.sameness
                      [ "Coast", page "" "Heavy surf." []
                        "Coast", page "" "Heavy surf again." []
                        "City", page "" "A heavy gondola." []
                        "City", page "" "Quiet bells." [] ]

              Expect.equal found.HouseWords[0] { Word = "heavy"; Share = 0.5 } "heavy: all of one, half of the other"
              Expect.isFalse (found.HouseWords |> List.exists (fun entry -> entry.Word = "surf")) "surf: one world only"
          }

          test "a new favourite takes the old one's place" {
              let found =
                  SamenessMetrics.sameness [ "Coast", page "" "Brittle surf." []; "City", page "" "Brittle bells." [] ]

              Expect.equal (found.HouseWords |> List.map _.Word) [ "brittle" ] "chosen from the pages"
              Expect.equal found.HouseRate 500.0 "two uses in four words"
          }

          test "dark endings, length against what happened, and the beat kept" {
              let found =
                  SamenessMetrics.sameness
                      [ "Coast", page "Mira finds a silver key." "Mira lifts the key. Something waits in the dark." []
                        "Coast", page "Bram laughs." "The dark lifts. Bram laughs." [ LoreAdded "one"; LoreAdded "two" ] ]

              Expect.equal found.DarkEndings 0.5 "only the last sentence counts"
              Expect.equal (found.QuietWords, found.BusyWords) (9.0, 5.0) "words by events"
              // "mira", "key" of "mira", "find", "silver", "key"; then both words of the second beat.
              Expect.equal found.BeatKept 0.75 "the mean of a half and all"
          }

          test "a dark ending: the last sentence after a spoken line, and whole words only" {
              let dark narration = (SamenessMetrics.sameness [ "Coast", page "" narration [] ]).DarkEndings

              Expect.equal (dark "Something waits. \"Go.\" Tam smiled.") 0.0 "the spoken line ends a sentence"
              Expect.equal (dark "Tam smiled. The mist closed in.") 1.0 "mist"
              Expect.equal (dark "It was an unmistakable bloom, hard to avoid.") 0.0 "words inside other words"
              Expect.equal (dark "He was mistaken.") 0.0 "not mist"
          }

          test "a house word dropped from the beat is not the beat dropped" {
              let found = SamenessMetrics.sameness [ "Coast", page "A heavy key falls." "The key falls." [] ]

              Expect.equal found.BeatKept 1.0 "key and falls are kept"
          }

          test "a spoken line does not count for length" {
              let found =
                  SamenessMetrics.sameness
                      [ "Coast", page "" "Tam nods. \"Go by the mill,\" Tam said." []
                        "Coast", page "" "Tam nods. “Go by the mill,” Tam said." [] ]

              Expect.equal found.QuietWords 4.0 "Tam nods, Tam said"
          }

          test "no pages" { Expect.equal (SamenessMetrics.sameness []).HouseShare 0.0 "nothing to share" } ]
