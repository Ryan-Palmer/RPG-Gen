/// #253 (docs/design/npc-agents.md): the addressed person's line reaches the page word for word, its schema offers
/// only its own things, and its memory is the pages it was present for.
module RPGGen.Engine.Tests.NpcTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

/// The deltas through the replacer, then the end of the stream: the shown text and how many marks were placed.
let private streamed (says: string) (deltas: string list) =
    let shown, state =
        deltas
        |> List.fold
            (fun (shown: string list, state) delta ->
                let text, state = Npc.feed says state delta
                text :: shown, state)
            ([], Npc.placing)

    String.concat "" (List.rev shown) + Npc.finish state, state.Placed

[<Tests>]
let tests =
    testList
        "the addressed person speaks (#253)"
        [ test "the mark is replaced by the quoted line, split across deltas or not" {
              let whole, placed = streamed "Not today." [ "Tam spits. <<LINE>> He turns away." ]
              Expect.equal whole "Tam spits. “Not today.” He turns away." "whole mark"
              Expect.equal placed 1 "placed once"

              let split, _ = streamed "Not today." [ "Tam spits. <"; "<LI"; "NE"; ">> He turns away." ]
              Expect.equal split whole "split mark"
          }

          test "no mark reaches the reader: a second is dropped, an unfinished one is shown as written" {
              let twice, placed = streamed "No." [ "<<LINE>> and <<LINE>>." ]
              Expect.equal twice "“No.” and ." "the second mark dropped"
              Expect.equal placed 2 "both counted"
              let unfinished, none = streamed "No." [ "A sigh <<LI" ]
              Expect.equal unfinished "A sigh <<LI" "held text shown at the end"
              Expect.equal none 0 "nothing placed"
          }

          test "without the mark the line is kept if written, else put after the first paragraph" {
              let written, fell = Npc.settle "Old Tam" "Not today." 0 "Tam spits. \"Not today,\" he says."
              Expect.isFalse fell "already there word for word"
              Expect.equal written "Tam spits. \"Not today,\" he says." "unchanged"

              let placed, fellBack = Npc.settle "Old Tam" "Not today." 0 "Tam spits.\n\nThe tide turns."
              Expect.isTrue fellBack "fell back"

              Expect.equal
                  placed
                  "Tam spits.\n\nOld Tam says, “Not today.”\n\nThe tide turns."
                  "after the first paragraph"
          }

          test "an offer is the op it stands for" {
              let world = Evolve.empty

              Expect.equal
                  (Npc.offerOp world (CharacterId "old-tam") (Npc.GiveItem(ItemId "fishing-knife", MemberId "mira")))
                  (TransferItem(ItemId "fishing-knife", Destination "mira"))
                  "a gift"

              Expect.equal
                  (Npc.offerOp world (CharacterId "old-tam") (Npc.Promise(500, None, "the compass")))
                  (PromiseReward(CharacterId "old-tam", 500, None, "the compass"))
                  "a promise"
          }

          test "the speaker's schema offers the people here and nobody" {
              let schema = Schema.speakerReply [ "old-tam"; "corvo" ] NpcPrompts.nobody
              Expect.stringContains schema "\"enum\":[\"old-tam\",\"corvo\",\"nobody\"]" "ids then nobody"
          } ]
