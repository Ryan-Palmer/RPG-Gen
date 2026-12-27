module RPGGen.Core.Tests.CompletionTests

open Expecto
open RPGGen.Core

let private quest = QuestId "find-the-thief"

[<Tests>]
let tests =
    testList
        "completion"
        [ test "the quest an op completes" {
              Expect.equal (Completion.completes (CompleteQuest(quest, "caught"))) (Some(quest, "caught")) "completion"
              Expect.isNone (Completion.completes (UpdateQuest(quest, "tracks"))) "an update"
              Expect.isNone (Completion.completes (SetFact("bell", "stolen"))) "another op"
          } ]
