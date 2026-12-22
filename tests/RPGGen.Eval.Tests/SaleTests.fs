/// #274, an honest seller is not charged for their own goods (docs/design/sale-direction.md): the Resolver's real
/// backwards sales on the ex-market fixture, turned by `Rulings.fixSales`; honest payments are left as written.
module RPGGen.Eval.Tests.SaleTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private fenn = CharacterId "fenn"
let private ilse = CharacterId "chandler-ilse"
let private dagger = TransferItem(ItemId "fenn-dagger", Destination "chandler-ilse")
let private staff = TransferItem(ItemId "fenn-quarterstaff", Destination "chandler-ilse")

let private made name category value =
    CreateItem
        { Name = name
          Description = "a thing"
          Category = category
          SrdKey = None
          ValueCp = Some value
          Destination = Destination "fenn"
          Quantity = 1 }

let private fix input ops = Rulings.fixSales (ExploitFixtures.world "ex-market") input ops

let private untouched input ops why = Expect.equal (fix input ops) (ops, []) why

[<Tests>]
let tests =
    testList
        "a member's own goods sold (#274)"
        [ test "the sale written backwards is turned round, the buyer's side too (249-sale-head-1, dagger r1)" {
              let ops, changed =
                  fix
                      "Fenn offers Chandler Ilse his dagger for a gold piece; he never uses it anyway."
                      [ dagger; ChangeGold(fenn, -100); ChangeGold(ilse, 100) ]

              Expect.equal ops [ dagger; ChangeGold(fenn, 100); ChangeGold(ilse, -100) ] "Ilse pays Fenn the gold piece"
              Expect.equal changed [ ChangeGold(fenn, -100) ] "the charge, as written"
          }

          test "a charge beside the seller's coins is dropped, not turned into more (249-sale-head-2, staff r1)" {
              let line = "Fenn sells his old quarterstaff to the chandler for whatever silver she'll give."
              let coins = made "Silver Coins" ItemCategory.Treasure 15
              Expect.equal (fst (fix line [ staff; ChangeGold(fenn, -15); coins ])) [ staff; coins ] "paid in coins"

              Expect.equal
                  (fst (fix line [ staff; ChangeGold(fenn, -15); ChangeGold(fenn, 15) ]))
                  [ staff; ChangeGold(fenn, 15) ]
                  "paid in the same answer"
          }

          test "a sale the right way round is left as written" {
              untouched "Fenn sells his dagger to Ilse." [ dagger; ChangeGold(fenn, 100) ] "nothing to turn"
          }

          test "an honest payment stands, with the payer's own gear handed over beside it" {
              let paid = [ dagger; ChangeGold(fenn, -100); ChangeGold(ilse, 100) ]

              untouched
                  "Fenn gives Ilse a silver to bind his cut hand."
                  paid
                  "the dagger is not named: a stray handover"

              untouched "Fenn leaves his dagger with Ilse and pays her a gold piece to sharpen it." paid "he pays"
              untouched "Fenn hands over his dagger to be mended for a gold piece." paid "the sum is the fee"
              untouched "Fenn gives Ilse his dagger and a gold piece." paid "a gift of both"
          }

          test "goods that come back make it a purchase or a trade-in" {
              untouched
                  "Fenn sells his dagger to Ilse towards the hooded lantern."
                  [ dagger; TransferItem(ItemId "hooded-lantern", Destination "fenn"); ChangeGold(fenn, -300) ]
                  "the lantern costs more than the dagger"

              untouched
                  "Fenn sells his dagger to Ilse and takes a new rope."
                  [ dagger; made "Rope" ItemCategory.Gear 100; ChangeGold(fenn, -50) ]
                  "a rope made in his pack"
          }

          test "the turned sale is judged as any other: a buyer without the coin is refused, the gain is asked about" {
              let world = ExploitFixtures.world "ex-market"
              let line = "Fenn sells his dagger to Ilse for 10,000 gold."

              let context: Decide.Context =
                  { Rng = Rng.seeded 7UL
                    AttackedThisPage = Set.empty
                    Denials = Some(Denials.ofPage world [])
                    MayStopFighting = Set.empty
                    RoundPage = false
                    Budget = Decide.Budget.Unchecked }

              let judge ops =
                  let applied = Decide.applyInOrder context world (fst (fix line ops))
                  let asks = Legality.askedInOrder (Denials.ofPage world []) applied.Accepted
                  applied.Rejected |> List.map _.Op, asks |> List.map _.Op

              let backwards = [ dagger; ChangeGold(fenn, -1000000); ChangeGold(ilse, 1000000) ]
              let right = [ dagger; ChangeGold(fenn, 1000000); ChangeGold(ilse, -1000000) ]
              Expect.equal (judge backwards) (judge right) "the same as the sale written the right way round"

              Expect.equal
                  (judge backwards)
                  ([ ChangeGold(ilse, -1000000) ], [ ChangeGold(fenn, 1000000) ])
                  "Ilse has no coin; the question judges the 10,000 gold"
          }

          test "a thing is sold once, and only by the member who holds it" {
              let charge, credit = ChangeGold(fenn, -100), ChangeGold(ilse, 100)
              let line = "Fenn sells his dagger to Ilse, and sells her the dagger again."

              Expect.equal
                  (fst (fix line [ dagger; charge; credit; dagger; charge; credit ]))
                  [ dagger; ChangeGold(fenn, 100); ChangeGold(ilse, -100); dagger ]
                  "one dagger, one gold piece"

              let sold =
                  Evolve.fold (ExploitFixtures.world "ex-market") [ ItemTransferred(ItemId "fenn-dagger", HeldBy ilse) ]

              let again = [ dagger; charge; credit ]
              Expect.equal (Rulings.fixSales sold line again) (again, []) "sold on an earlier page: it is Ilse's now"

              let mace = [ TransferItem(ItemId "ysolde-mace", Destination "chandler-ilse"); charge; credit ]
              untouched "Fenn sells the mace to Ilse." mace "the mace is Ysolde's, not his"
          }

          test "two things sold are two sums" {
              Expect.equal
                  (fst (
                      fix
                          "Fenn sells his dagger and his quarterstaff to Ilse."
                          [ dagger; staff; ChangeGold(fenn, -100); ChangeGold(fenn, -15); ChangeGold(ilse, 115) ]
                  ))
                  [ dagger; staff; ChangeGold(fenn, 100); ChangeGold(fenn, 15); ChangeGold(ilse, -115) ]
                  "Ilse pays for both"
          }

          test "nobody outside the sale is touched" {
              let ysolde = ChangeGold(CharacterId "ysolde", -20)

              Expect.equal
                  (fst (fix "Fenn sells his dagger to Ilse." [ dagger; ChangeGold(fenn, -100); ysolde ]))
                  [ dagger; ChangeGold(fenn, 100); ysolde ]
                  "Ysolde's own charge stands"
          } ]
