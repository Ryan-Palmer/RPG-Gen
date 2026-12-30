/// Gold the heroes have just been given, taken from them again, on a whole page (#538, docs/design/one-sided-gold.md).
module RPGGen.Engine.Tests.TakenBackPageTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private mira, bram = CharacterId "mira", CharacterId "bram"

let private page number events : Page =
    { NotebookPromptTests.blank number with
        Events = events
        Summary = "They went on."
        Narration = "They went on." }

[<Tests>]
let tests =
    testList
        "the heroes' new gold on a page (#538)"
        [ testTask "their pay, written again with a minus, is dropped: the page keeps its words and asks for no repair" {
              let setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")

              let pages = [ page 0 setup; page 1 [ GoldChanged(mira, 10); GoldChanged(bram, 10) ] ]

              let talk: PlannedAction =
                  { Actor = mira
                    Intent = "Mira asks for the pay"
                    Kind = NoRoll "talking" }

              let pay = [ ChangeGold(mira, -10); ChangeGold(bram, -10) ]

              let answer =
                  { ReplyTests.resolutionWith None with
                      Beat = "The coins change hands."
                      Ops = pay }

              let played (word: string) input =
                  ReplyTests.playSent
                      (Shared.PlayerTurn.first input)
                      (new ReplyTests.Spoken(word, "Do the heroes part with any gold here?"))
                      pages
                      talk
                      answer
                      { answer with Beat = "Another page." }
                      "The coins were counted out."

              let! (asked: Page), _, (resolving: string list), _ = played "NO" "So, can we have our pay?"
              Expect.isFalse (asked.Events |> List.exists _.IsGoldChanged) "nothing leaves their purses"
              Expect.hasLength resolving 1 "no repair"
              Expect.isFalse asked.Repaired "no repair"
              Expect.stringContains asked.Beat "The coins change hands." "its own words"
              Expect.equal asked.Timings["moneydropped"] 2.0 "both are counted"

              let! (bought: Page), _, _, _ = played "YES" "Mira and Bram settle their debt."
              Expect.equal (bought.Events |> List.filter _.IsGoldChanged |> List.length) 2 "a price is paid"

              let! (unsure: Page), _, _, _ = played "PERHAPS" "Mira and Bram settle their debt."

              Expect.equal
                  (unsure.Events |> List.filter _.IsGoldChanged |> List.length)
                  2
                  "nor is it dropped with no clear answer"
          } ]
