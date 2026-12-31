module RPGGen.Core.Tests.CompletionTests

open Expecto
open RPGGen.Core

let private odds yes no = Some(Map [ "YES", yes; "NO", no ])
let private quest = QuestId "find-the-thief"

[<Tests>]
let tests =
    testList
        "completion"
        [ test "only a CompleteQuest is asked about" {
              Expect.equal (Completion.completes (CompleteQuest(quest, "caught"))) (Some(quest, "caught")) "completion"
              Expect.isNone (Completion.completes (UpdateQuest(quest, "tracks"))) "an update"
              Expect.isNone (Completion.completes (SetFact("bell", "stolen"))) "another op"
          }

          test "a page on which nothing could be done ends no quest" {
              let act kind =
                  { Actor = CharacterId "hilde"
                    Intent = "Hilde feels stronger."
                    Kind = kind }

              let boast = act (Impossible "A level is no act.")
              let ending = CompleteQuest(quest, "success")
              let note = SetFact("camp", "cold")

              let without actions ops =
                  Completion.withoutDeed
                      { Evolve.empty with
                          Party = [ CharacterId "hilde" ] }
                      actions
                      ops

              Expect.equal (without [ boast; boast ] [ ending; note ]) [ note ] "only the end goes"

              for actions, ops in
                  [ [ boast; act (NoRoll "She looks over the bodies.") ], [ ending ]
                    [], [ ending ]
                    [ boast
                      { boast with
                          Actor = CharacterId "joss" } ],
                    [ ending ]
                    [ boast ], [ ending; ChangeGold(CharacterId "hilde", 50) ]
                    [ boast ], [ ending; TransferItem(ItemId "bell", Destination "oda") ]
                    [ boast ], [ ending; PayPromise(PromiseId "reeve-1", CharacterId "hilde", 60, []) ] ] do
                  Expect.equal (without actions ops) ops $"%A{ops}"
          }

          test "kept open, the outcome becomes a progress note" {
              Expect.equal
                  (Completion.keepOpen (CompleteQuest(quest, "tracks by the nets")))
                  (UpdateQuest(quest, "tracks by the nets"))
                  "note"

              Expect.equal
                  (Completion.keepOpen (SetFact("bell", "stolen")))
                  (SetFact("bell", "stolen"))
                  "other ops kept"
          }

          test "NO must win every order by the threshold; any missing odds let the completion stand" {
              Expect.isTrue (Completion.notMet [ odds 0.0 1.0; odds 0.1 0.9 ]) "confident in both orders"
              Expect.isFalse (Completion.notMet [ odds 0.0 1.0; odds 0.4 0.6 ]) "one order unsure"
              Expect.isFalse (Completion.notMet [ odds 0.0 1.0; None ]) "missing odds"
              Expect.isFalse (Completion.notMet [ odds 0.0 0.3; odds 0.0 0.3 ]) "too little mass"
              Expect.isFalse (Completion.notMet []) "no orders"
          } ]
