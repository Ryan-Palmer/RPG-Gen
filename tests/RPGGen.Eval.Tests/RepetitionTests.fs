/// The narration repetition metric (#33; docs/evals.md "Repetition").
module RPGGen.Eval.Tests.RepetitionTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private everyPage _ = true
let private afterOpening index = index > 0

/// A turn page with only a number, a beat and narration set (for far reuse).
let private farPage number (beat: string) : Page =
    { Number = number
      Input = if number = 0 then "" else "We go on."
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = []
      Beat = beat
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

[<Tests>]
let tests =
    testList
        "repetition"
        [ test "text with no repeated phrase scores zero" {
              let result =
                  ProseMetrics.repetition
                      [ "Rain fell on the grey harbour at dawn."; "A gull cried over the empty quay." ]
                      everyPage

              Expect.equal result.RepeatedAcross 0 "across"
              Expect.equal result.RepeatedWithin 0 "within"
              Expect.isEmpty result.Top "no top phrases"
              Expect.isGreaterThan result.PhrasesAcross 0 "phrases counted"
          }

          test "a phrase reused on a later page is repeated across pages" {
              let phrase = "the lantern swung in the wind"
              let result = ProseMetrics.repetition [ $"Mira saw {phrase}."; $"Bram saw {phrase}." ] afterOpening

              // The second page has 6 distinct 4-word windows ("bram saw the lantern" is new, the 4 inside the phrase repeat).
              Expect.isGreaterThan result.RepeatedAcross 0 "repeats found"
              Expect.isLessThan result.RepeatedAcross result.PhrasesAcross "not everything repeats"
              Expect.equal result.RepeatedWithin 0 "nothing repeats inside one page"
              Expect.equal result.Top [] "the opening is not scored, so no phrase is on two scored pages"
          }

          test "a phrase repeated inside one page is repeated within" {
              let result =
                  ProseMetrics.repetition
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
                  ProseMetrics.repetition
                      [ "A cold wind blew across the moor."; "A cold wind blew across the sea." ]
                      afterOpening

              let alone = ProseMetrics.repetition [ "A cold wind blew across the sea." ] everyPage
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

              let result = ProseMetrics.repetition pages afterOpening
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
              let result = ProseMetrics.repetition [ "The cold, grey sea!"; "THE COLD GREY SEA?" ] everyPage
              Expect.equal result.RepeatedAcross 1 "same window"
              let stops = ProseMetrics.repetition [ "to the and of the"; "to the and of the" ] everyPage
              Expect.equal stops.PhrasesAcross 0 "all stop words"
          }

          test "empty input is zero" {
              let result = ProseMetrics.repetition [] everyPage
              Expect.equal result.PhrasesAcross 0 "none"
              Expect.isEmpty result.Top "none"
          }

          test "far reuse: a phrase from a page more than 3 back counts, from a nearer page it does not" {
              let told (number: int) (beat: string) (narration: string) =
                  { farPage number beat with
                      Narration = narration }

              let echo = "the brass compass spun wildly"

              let pages =
                  [ told 0 "" "The story began on the beach."
                    told 1 $"Mira found {echo}." "Mira searched the wreck."
                    told 2 "" "Rain fell on the grey harbour."
                    told 3 "" "A gull cried over the quay."
                    told 4 "" "The ferry bell rang twice."
                    told 5 "" $"Again {echo} in her hand."
                    told 6 "" $"Bram watched as {echo} once more." ]

              let turns index = index > 0
              let result = ProseMetrics.farReuse pages turns
              let alone = ProseMetrics.farReuse (pages |> List.truncate 5) turns

              Expect.equal alone.Reused 0 "nothing on pages 1 to 4 comes from more than 3 pages back"
              Expect.isGreaterThan result.Reused 0 "page 5 echoes page 1's beat"

              let onlySix = ProseMetrics.farReuse pages (fun index -> index = 6)
              let onlyFive = ProseMetrics.farReuse pages (fun index -> index = 5)
              Expect.equal onlySix.Reused onlyFive.Reused "page 6 is 5 pages after page 1, page 5 four: both far"
              Expect.equal (result.Reused) (onlyFive.Reused + onlySix.Reused) "pages 1 to 4 add nothing"
          }

          test "RepetitionTop pools every phrase over stories, not each story's own top (#215)" {
              let opening =
                  { farPage 0 "" with
                      Events =
                          Setup.opening RPGGen.Engine.Samples.compass
                          |> Result.defaultWith (fun errors -> failtest $"%A{errors}")
                      Narration = "The tide hisses over cold sand below the cliffs." }

              let story (narrations: string list) : Scorecard.StoryRun =
                  { Scenario = "compass"
                    Seed = 1
                    Metrics =
                      Metrics.ofStory
                          (opening
                           :: (narrations
                               |> List.mapi (fun index narration ->
                                   { farPage (index + 1) "" with
                                       Narration = narration })))
                          0
                          0 }

              // A habit: one page in each of three stories. A plot echo: two pages of one story.
              let habit = "Mira stood with her gaze fixed on the sea."
              let echo = "Bram lifted the brass compass again."

              let top =
                  (Scorecard.overall
                      [ story [ habit; echo; echo ]
                        story [ "Gulls cried over the wreck."; habit ]
                        story [ habit; "Rain fell on the dunes." ] ])
                      .RepetitionTop

              let pooled = top |> List.find (fun phrase -> phrase.Phrase = "gaze fixed on the")
              Expect.equal (pooled.PagesUsed, pooled.Stories) (3, 3) "three pages in three stories"
              Expect.equal top[0].PagesUsed 3 "the habit's phrases lead; each echo phrase is on two pages"

              let echoed = top |> List.find (fun phrase -> phrase.Phrase = "lifted the brass compass")
              Expect.equal (echoed.PagesUsed, echoed.Stories) (2, 1) "the echo, one story"

              Expect.isFalse
                  (top |> List.exists (fun phrase -> phrase.Phrase = "gulls cried over the"))
                  "a phrase on one page of one story is no repeat"

              let written = System.Text.Json.JsonSerializer.Serialize((story [ habit ]).Metrics, Runner.reportOptions)

              Expect.isFalse (written.Contains "PagesByPhrase") "every phrase stays out of the scorecard"
              Expect.stringContains written "\"Top\"" "the story's own top is still written"
          } ]
