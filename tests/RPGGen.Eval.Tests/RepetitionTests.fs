/// The narration repetition metric (#33; docs/evals.md "Repetition").
module RPGGen.Eval.Tests.RepetitionTests

open Expecto
open RPGGen.Eval

let private everyPage _ = true
let private afterOpening index = index > 0

[<Tests>]
let tests =
    testList
        "repetition"
        [ test "text with no repeated phrase scores zero" {
              let result =
                  Metrics.repetition
                      [ "Rain fell on the grey harbour at dawn."; "A gull cried over the empty quay." ]
                      everyPage

              Expect.equal result.RepeatedAcross 0 "across"
              Expect.equal result.RepeatedWithin 0 "within"
              Expect.isEmpty result.Top "no top phrases"
              Expect.isGreaterThan result.PhrasesAcross 0 "phrases counted"
          }

          test "a phrase reused on a later page is repeated across pages" {
              let phrase = "the lantern swung in the wind"
              let result = Metrics.repetition [ $"Mira saw {phrase}."; $"Bram saw {phrase}." ] afterOpening

              // The second page has 6 distinct 4-word windows ("bram saw the lantern" is new, the 4 inside the phrase repeat).
              Expect.isGreaterThan result.RepeatedAcross 0 "repeats found"
              Expect.isLessThan result.RepeatedAcross result.PhrasesAcross "not everything repeats"
              Expect.equal result.RepeatedWithin 0 "nothing repeats inside one page"
              Expect.equal result.Top [] "the opening is not scored, so no phrase is on two scored pages"
          }

          test "a phrase repeated inside one page is repeated within" {
              let result =
                  Metrics.repetition
                      [ "Rain fell. The old bridge creaked loudly. The old bridge creaked loudly again." ]
                      everyPage

              Expect.equal
                  result.RepeatedWithin
                  2
                  "two windows repeat (bridge creaked loudly / old bridge creaked / ...)"

              Expect.equal result.RepeatedAcross 0 "single page"
          }

          test "the opening counts as read but is not scored" {
              let withOpening =
                  Metrics.repetition
                      [ "A cold wind blew across the moor."; "A cold wind blew across the sea." ]
                      afterOpening

              let alone = Metrics.repetition [ "A cold wind blew across the sea." ] everyPage
              Expect.isGreaterThan withOpening.RepeatedAcross 0 "echoes the opening"
              Expect.equal alone.RepeatedAcross 0 "nothing before it"
              Expect.equal withOpening.PhrasesAcross alone.PhrasesAcross "only the second page is scored"
          }

          test "top phrases are on two or more scored pages, most pages first, ties alphabetical" {
              let pages =
                  [ "Opening words here."
                    "She heard the bells ring out. Later she wept."
                    "He heard the bells ring out. Later he slept."
                    "They heard the bells ring out." ]

              let result = Metrics.repetition pages afterOpening
              let phrases = result.Top |> List.map _.Phrase
              Expect.contains phrases "heard the bells ring" "shared by three pages"

              Expect.equal
                  (result.Top |> List.find (fun top -> top.Phrase = "heard the bells ring")).PagesUsed
                  3
                  "pages"

              Expect.equal
                  phrases
                  (phrases
                   |> List.sortBy id
                   |> List.sortBy (fun phrase -> -(result.Top |> List.find (fun top -> top.Phrase = phrase)).PagesUsed))
                  "ordered"
          }

          test "punctuation and case do not hide a repeat, and stop-word-only windows are ignored" {
              let result = Metrics.repetition [ "The cold, grey sea!"; "THE COLD GREY SEA?" ] everyPage
              Expect.equal result.RepeatedAcross 1 "same window"
              let stops = Metrics.repetition [ "to the and of the"; "to the and of the" ] everyPage
              Expect.equal stops.PhrasesAcross 0 "all stop words"
          }

          test "empty input is zero" {
              let result = Metrics.repetition [] everyPage
              Expect.equal result.PhrasesAcross 0 "none"
              Expect.isEmpty result.Top "none"
          } ]
