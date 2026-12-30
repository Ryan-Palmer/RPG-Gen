module RPGGen.Core.Tests.EarlyPayTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private reeve, maud, bram =
    CharacterId "reeve-aldous", CharacterId "sister-maud", CharacterId "bram"

let private bounty = PromiseId "reeve-aldous-1"

let private hall =
    let made, _ = apply world [ npc "Reeve Aldous" (Some "commoner"); npc "Sister Maud" (Some "commoner") ]

    let promise =
        { Id = bounty
          From = reeve
          Amount = 50
          Item = None
          For = "killing the wolf"
          Made = made.Clock
          Open = true }

    { made with Promises = [ promise ] }

let private paid = KeepPromise(bounty, true, [])

let private held asked words ops = EarlyPay.promises hall asked words ops

[<Tests>]
let tests =
    testList
        "a promise paid while the party deals with somebody else (#412)"
        [ test "the reeve does not pay because Maud tends a wound" {
              let words = "Bram gives Sister Maud a gold to bandage his side."
              let ops = [ TendWound(HealerId "sister-maud", bram, bram, 1); paid ]
              Expect.equal (held (Some maud) words ops) [ bounty ] "held"
              Expect.equal (EarlyPay.without [ bounty ] ops) ([ ops.Head ], [ paid ]) "the care stays"
              Expect.stringContains (EarlyPay.told hall [ bounty ]) "Reeve Aldous pays nothing" "told"
          }

          test "any doubt leaves the payment" {
              let words = "Bram gives Sister Maud a gold to bandage his side."

              for asked, said, ops, why in
                  [ None, words, [ paid ], "nobody is asked"
                    Some reeve, words, [ paid ], "the giver is asked"
                    Some maud, "Bram asks her to bandage him.", [ paid ], "nobody is named"
                    Some maud, "Maud binds Bram while Aldous counts out the coin.", [ paid ], "the giver is named"
                    Some maud, "Bram asks Maud for salve and tells them the wolf is dead.", [ paid ], "what it is for"
                    Some maud, "Bram asks Sister Maud for the bounty.", [ paid ], "a stand-in"
                    Some maud, "Maud, give us our pay.", [ paid ], "a stand-in with other words"
                    Some maud, words, [ paid; ChangeGold(reeve, -50) ], "his coin moves beside it"
                    Some maud, words, [ paid; ChangeGold(bram, 50) ], "a hero gains coin beside it"
                    Some maud, words, [ paid; CompleteQuest(QuestId "wolf", "Done.") ], "a quest ends" ] do
                  Expect.isEmpty (held asked said ops) why
          } ]
