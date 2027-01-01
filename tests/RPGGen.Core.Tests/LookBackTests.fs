/// Which older pages a question to the DM brings back (docs/design/looks-back.md).
module RPGGen.Core.Tests.LookBackTests

open Expecto
open RPGGen.Core

let private page number narration : Page =
    { Number = number
      Input = ""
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
      Beat = ""
      Summary = ""
      Narration = narration
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

/// Forty pages on the road, with what a few of them tell in place of it.
let private story told =
    [ for number in 0..40 ->
          page
              number
              (told
               |> List.tryFind (fst >> (=) number)
               |> Option.map snd
               |> Option.defaultValue "Bram walks along the road. The rain falls.") ]

let private lintel =
    "Bram wiped the mud from the old lintel. A hare was carved into it, running from nine hounds."

let private found told question = LookBack.passages (story told) question |> List.map _.Page

[<Tests>]
let tests =
    testList
        "a question looks back"
        [ test "the page that told of it is found, in its own words" {
              let passages = LookBack.passages (story [ 4, lintel ]) "What was carved on the old lintel?"
              Expect.equal passages [ { Page = 4; Words = lintel } ] "the page, whole"
          }

          test "an ending does not hide a word" {
              Expect.equal (found [ 4, lintel ] "Were there any carvings of hounds?") [ 4 ] "carving, hounds"
              Expect.equal (found [ 4, lintel ] "What of Bram's lintels?") [ 4 ] "lintels"
          }

          test "a question of common words alone brings nothing" {
              for question in
                  [ "Where are we now, and who is with us?"
                    "Does the rain fall on the road?"
                    "What did Bram do?"
                    "" ] do
                  Expect.isEmpty (found [ 4, lintel ] question) question
          }

          test "what no page told brings nothing" {
              Expect.isEmpty (found [ 4, lintel ] "Who forged the crown?") "no crown"
          }

          test "the latest page is not sent twice" {
              Expect.isEmpty (found [ 40, lintel ] "What was carved on the lintel?") "the DM has it whole"
          }

          test "the page with more of the question comes before one with less, and three at most" {
              let told =
                  [ 3, "A lintel lay in the ditch."
                    9, lintel
                    12, "Nobody spoke of the lintel."
                    15, "The lintel was gone." ]

              Expect.equal (found told "What was carved on the lintel, a hare?") [ 9 ] "the carving"

              Expect.equal
                  (LookBack.passages (story told) "Tell us of the lintel" |> List.length)
                  LookBack.mostPages
                  "three of the four"
          }

          test "a long page gives the paragraphs that tell, whole" {
              let filler = String.replicate 40 "The wind blew over the grey fields. "
              let passages = LookBack.passages (story [ 4, $"{filler}\n\n{lintel}\n\n{filler}" ]) "And the lintel?"
              Expect.equal passages [ { Page = 4; Words = lintel } ] "its paragraph alone"
          }

          test "a story of one page has nothing to look back on" {
              Expect.isEmpty (LookBack.passages [ page 0 lintel ] "the lintel?") "one page"
              Expect.isEmpty (LookBack.passages [] "the lintel?") "none"
          } ]
