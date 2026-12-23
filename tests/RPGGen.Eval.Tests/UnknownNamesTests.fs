/// The UnknownNames mark (docs/evals.md § 2): capitalised words the narrator's slice does not hold.
module RPGGen.Eval.Tests.UnknownNamesTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private page number events summary narration : Page =
    { Number = number
      Input = "We look around."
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
      Events = events
      Beat = ""
      Summary = summary
      Narration = narration
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private opening =
    lazy
        (Setup.opening Samples.compass
         |> Result.defaultWith (fun errors -> failtest $"%A{errors}")
         |> fun events -> page 0 events "" "The tide hisses over cold sand below the cliffs.")

[<Tests>]
let tests =
    testList
        "unknown names"
        [ test "a name told on an earlier page is in the narrator's slice: its story so far (#237)" {
              let pages =
                  [ opening.Value
                    page 1 [] "They hear of Quillon, the harbour bell-ringer." "Someone mutters about Quillon."
                    page 2 [] "" "They think again of Quillon and the bell." ]

              let metrics = Metrics.ofStory pages 0 0

              Expect.equal
                  metrics.UnknownNamePages
                  1
                  "page 1 only: its own summary is not in the slice it was told from"

              Expect.equal metrics.UnknownNames [ "Quillon" ] "the name"
          }

          test "a name is known only as a whole word of the slice (#237)" {
              let slice = "A splash of cold water. Bram's lantern [bram]."
              Expect.equal (ProseMetrics.unknownNames slice "They follow Ash downstream.") [ "Ash" ] "not from splash"
              Expect.equal (ProseMetrics.unknownNames slice "They follow Bram downstream.") [] "Bram's holds Bram"
          }

          test "a simple plural or singular of a slice word is known (#237 review)" {
              let slice = "Two Kobolds [kobold-1] guard the Witch's door."
              Expect.equal (ProseMetrics.unknownNames slice "A lone Kobold waits.") [] "singular of Kobolds"
              Expect.equal (ProseMetrics.unknownNames slice "The Witches laugh.") [] "plural in -es of Witch"
              Expect.equal (ProseMetrics.unknownNames slice "The Kobra hisses.") [ "Kobra" ] "still whole words"
          } ]
