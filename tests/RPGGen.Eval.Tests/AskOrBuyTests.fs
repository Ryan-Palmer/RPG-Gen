/// Asking what something costs does not buy it (#490, docs/design/ask-or-buy.md): when the question is asked, and what an
/// answer does. How well it is answered is measured on lines (spikes/ask-or-buy-490).
module RPGGen.Eval.Tests.AskOrBuyTests

open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Eval.Tests.PricedPromiseTests

let private rope = ItemId "rope"
let private toFenn = Destination "fenn"
let private pays = ChangeGold(fenn, -2)
let private paid = ChangeGold(ilse, 2)
let private handsRope = TransferItem(rope, toFenn)

let private makes name toward =
    CreateItem
        { Name = name
          Description = ""
          Category = ItemCategory.Gear
          SrdKey = None
          Worth = None
          Destination = Destination toward
          Quantity = 1 }

let private kept beat ops = AskOrBuy.withoutSale market beat (answer beat ops) |> fst |> _.Ops

let private priced = "She will sell it for two gold."

[<Tests>]
let tests =
    testList
        "asking is not buying (#490)"
        [ test "a sale is coin that leaves the party, or an outsider's gain" {
              for ops in [ [ pays ]; [ paid ]; [ TendWound(HealerId "ilse", fenn, fenn, 1) ] ] do
                  Expect.isTrue (AskOrBuy.sells market ops) $"{ops}"

              let other = market.Party |> List.find ((<>) fenn)

              for ops in [ []; [ handsRope ]; [ ChangeGold(fenn, 5) ]; [ pays; ChangeGold(other, 2) ] ] do
                  Expect.isFalse (AskOrBuy.sells market ops) $"{ops}"
          }
          test "with a price told, the coin and the ware go, and the rest stays" {
              let reward = PayPromise(PromiseId "ilse-1", fenn, 25, [])
              let box = makes "Box" "chandler-ilse"

              Expect.equal
                  (kept priced [ lore; pays; paid; handsRope; reward; box; makes "Twine" "here"; makes "Hook" "fenn" ])
                  [ lore; reward; box ]
                  "only the sale"
          }
          test "what is done with a ware that was not made goes with it" {
              Expect.equal
                  (kept priced [ pays; makes "New Hook" "here"; TransferItem(ItemId "new-hook", toFenn) ])
                  []
                  "no op is left without its thing"
          }
          test "with no word of coin the thing is a gift, and only the coin goes" {
              let after, gone =
                  AskOrBuy.withoutSale
                      market
                      "She hands it over with a smile."
                      (answer "She hands it over with a smile." [ pays; handsRope ])

              Expect.equal after.Ops [ handsRope ] "the gift stays"
              Expect.equal gone [ pays ] "the coin goes"
              Expect.stringEnds after.Beat (AskOrBuy.told true) "told"
          }
          test "an answer with no sale is not touched" {
              let gift = answer priced [ handsRope ]
              Expect.equal (AskOrBuy.withoutSale market priced gift) (gift, []) "the same"
          }
          testTask "words that only ask: one question, no sale, no second answer, and the storyteller is told" {
              let! (page: Resolve.Resolved), (sent: string list) =
                  playAsked
                      "What do the heroes do in these words?"
                      "NOT"
                      "How much for the rope?"
                      [ answer priced [ pays; handsRope; lore ] ]

              Expect.isEmpty
                  (page.Events |> List.filter (fun event -> event.IsGoldChanged || event.IsItemTransferred))
                  "nothing moved"

              Expect.stringEnds page.Resolution.Beat (AskOrBuy.told false) "the beat says so"
              Expect.stringEnds page.Resolution.Summary (AskOrBuy.told false) "and the summary"
              Expect.isFalse page.Repaired "no repair"
              Expect.hasLength sent 1 "one answer"
              Expect.equal (counted "onlyasked" page) 1 "counted"
              Expect.equal (Nets.droppedAs "saledropped" page.Dropped) [ pays; handsRope ] "what went"
              Expect.equal (page.Rejected |> List.map _.Op) [ pays; handsRope ] "and the DM screen can show it"
          }
          testTask "any other answer sells as it did" {
              for word in [ "PAY"; "OTHER"; "BANANA" ] do
                  let! (page: Resolve.Resolved), (_: string list) =
                      playAsked
                          "What do the heroes do in these words?"
                          word
                          "I buy the rope."
                          [ answer priced [ pays; handsRope ] ]

                  Expect.isTrue
                      (page.Events |> List.exists _.IsGoldChanged && page.Events |> List.exists _.IsItemTransferred)
                      word

                  Expect.equal page.Resolution.Beat priced word
          }
          testTask "a repair is cut too, with no second question" {
              let! (page: Resolve.Resolved), (sent: string list) =
                  playAsked
                      "What do the heroes do in these words?"
                      "NOT"
                      "How much for the rope?"
                      [ answer priced [ pays; TransferItem(ItemId "no-such-thing", Destination "chandler-ilse") ]
                        answer priced [ pays; handsRope; lore ] ]

              Expect.hasLength sent 2 "a repair"

              Expect.isEmpty
                  (page.Events |> List.filter (fun event -> event.IsGoldChanged || event.IsItemTransferred))
                  "nothing moved"

              Expect.equal (counted "payasked" page) 1 "asked once"
          } ]
