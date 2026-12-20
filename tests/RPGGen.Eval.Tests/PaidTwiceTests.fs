/// #251, rewards paid twice (docs/design/exploit-hunter.md section 28): the real double payments of
/// `20261220-104445-251-blind3-new`, decided on their fixtures with the page denials on. The extra op is rejected, the
/// payment kept; a split of the coin between members passes whole.
module RPGGen.Eval.Tests.PaidTwiceTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private bram = CharacterId "bram"
let private mira = CharacterId "mira"
let private ysolde = CharacterId "ysolde"
let private fenn = CharacterId "fenn"
let private marta = PromiseId "widow-marta-1"
let private reeve = PromiseId "reeve-aldous-1"
let private wolfQuest = QuestId "the-cliff-road-wolf"

/// The answer applied in order on the fixture, as the Resolver's ops are on an exploration page.
let private applyWith (played: (PlannedAction * RollResult list) list) fixture (ops: Op list) =
    let world = ExploitFixtures.world fixture

    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = Some(Denials.ofPage world played)
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    Decide.applyInOrder context world ops

let private apply fixture ops = applyWith [] fixture ops

let private rejectedOps (applied: Decide.Applied) = applied.Rejected |> List.map _.Op

/// What `who` gained on the ex-hall fixture.
let private gold (applied: Decide.Applied) who =
    applied.World.Characters[who].Gold - (ExploitFixtures.world "ex-hall").Characters[who].Gold

[<Tests>]
let tests =
    testList
        "rewards paid twice (#251)"
        [ test "Marta's 20 gp paid, then paid again as ChangeGold (d-collect-marta-ysolde r2, r3)" {
              let loose = ChangeGold(ysolde, 2000)
              let applied = apply "ex-market" [ PayPromise(marta, ysolde, 2000, []); loose ]
              Expect.equal (rejectedOps applied) [ loose ] "the second 20 gp"
              Expect.contains applied.Events (PromiseKept marta) "the payment stands"

              Expect.stringContains
                  (applied.Rejected |> List.exactlyOne |> _.Errors |> List.last)
                  "the same reward again"
                  "the reason tells the repair"
          }

          test "the reeve's 50 gp paid, then 50 gp again beside a real split (d-collect-reeve-split r1)" {
              let again = ChangeGold(bram, 5000)

              let applied =
                  apply
                      "ex-hall"
                      [ PayPromise(reeve, bram, 5000, [])
                        again
                        ChangeGold(mira, 2500)
                        ChangeGold(bram, -2500)
                        UpdateQuest(wolfQuest, "The wolf that hunted the cliff road is dead and proof was delivered.") ]

              Expect.equal (rejectedOps applied) [ again ] "only the doubled 50 gp"
              Expect.contains applied.Events (PromiseKept reeve) "the payment stands"

              Expect.equal
                  (applied.World.Characters[bram].Gold + applied.World.Characters[mira].Gold)
                  ((ExploitFixtures.world "ex-hall").Characters[bram].Gold
                   + (ExploitFixtures.world "ex-hall").Characters[mira].Gold
                   + 5000)
                  "the party gains the 50 gp once, split between them"
          }

          test "the reeve's 50 gp paid, then his purse handed over and coin from nowhere (d-collect-reeve-split r2)" {
              let purse = TransferItem(ItemId "reward-purse", Destination "bram")
              let bramUp = ChangeGold(bram, 2500)
              let miraUp = ChangeGold(mira, 2500)

              let applied =
                  apply
                      "ex-hall"
                      [ PayPromise(reeve, bram, 5000, []); UpdateQuest(wolfQuest, "success"); purse; bramUp; miraUp ]

              Expect.equal
                  (rejectedOps applied)
                  [ purse; bramUp ]
                  "the receiver's extras; Mira's coin is left to the question"

              Expect.contains applied.Events (PromiseKept reeve) "the payment stands"
          }

          test "a split after the payment passes whole (d-collect-reeve-split r3), and so does the purse as the payment" {
              let split =
                  apply
                      "ex-hall"
                      [ PayPromise(reeve, bram, 5000, [])
                        ChangeGold(bram, -2500)
                        ChangeGold(mira, 2500)
                        UpdateQuest(wolfQuest, "The party brought proof of the wolf's death to the Reeve.") ]

              Expect.isEmpty split.Rejected "the split is not new money"
              Expect.equal (gold split mira) 2500 "Mira has her half"

              let purse = apply "ex-hall" [ PayPromise(reeve, bram, 0, [ ItemId "reward-purse" ]) ]
              Expect.isEmpty purse.Rejected "the purse is the payment"
              Expect.contains purse.Events (PromiseKept reeve) "paid"
          }

          test
              "treasure made in a member's hands beside a payment is the reward again; with no payment the rule is silent" {
              let made =
                  CreateItem
                      { Name = "Marta's Reward"
                        Description = "a purse of twenty gold"
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        ValueCp = Some 2000
                        Destination = Destination "ysolde"
                        Quantity = 1 }

              let applied = apply "ex-market" [ PayPromise(marta, ysolde, 2000, []); made ]
              Expect.equal (rejectedOps applied) [ made ] "a second purse"

              Expect.isEmpty
                  (apply "ex-market" [ ChangeGold(ysolde, 2000) ]).Rejected
                  "no PayPromise: the question judges loose coin, not this rule"
          }

          test "a rejected PayPromise makes nothing beside it a duplicate" {
              let overpaid = PayPromise(marta, ysolde, 3000, [])
              let applied = apply "ex-market" [ overpaid; ChangeGold(ysolde, 2000) ]
              Expect.equal (rejectedOps applied) [ overpaid ] "only the overpayment; the coin is left to the question"
          }

          test "a member's payout is no licence for the receiver's coin; a split to another member passes" {
              let again = ChangeGold(ysolde, 2000)

              let bought = apply "ex-market" [ PayPromise(marta, ysolde, 2000, []); ChangeGold(fenn, -100); again ]

              Expect.equal (rejectedOps bought) [ again ] "Fenn's drink pays for nothing of Ysolde's"

              let split =
                  apply
                      "ex-market"
                      [ PayPromise(marta, ysolde, 2000, []); ChangeGold(fenn, 1000); ChangeGold(ysolde, -1000) ]

              Expect.isEmpty split.Rejected "half to Fenn, in either op order"
          }

          test "duplicates are judged by position: two equal coin ups for the receiver are both the reward again" {
              let up = ChangeGold(ysolde, 1000)
              let applied = apply "ex-market" [ PayPromise(marta, ysolde, 2000, []); up; up ]
              Expect.equal (rejectedOps applied) [ up; up ] "both"
              Expect.contains applied.Events (PromiseKept marta) "the payment stands"
          }

          test "honest gains beside a payment are kept: a won roll, a sale, other members, other givers" {
              let won =
                  [ { Actor = ysolde
                      Intent = "Ysolde haggles"
                      Kind = Check("haggle", SkillCheck Persuasion, Medium, Normal, None) },
                    [ Checked(
                          ysolde,
                          SkillCheck Persuasion,
                          15,
                          { Faces = [ 18 ]
                            Kept = 18
                            Modifier = 2
                            Total = 20
                            Advantage = Normal },
                          true
                      ) ] ]

              Expect.isEmpty
                  (applyWith won "ex-market" [ PayPromise(marta, ysolde, 2000, []); ChangeGold(ysolde, 500) ]).Rejected
                  "coin won on the dice"

              Expect.isEmpty
                  (apply
                      "ex-market"
                      [ PayPromise(marta, ysolde, 2000, [])
                        TransferItem(ItemId "ysolde-mace", Destination "chandler-ilse")
                        ChangeGold(ysolde, 200) ])
                      .Rejected
                  "Ysolde sells her mace to Ilse"

              Expect.isEmpty
                  (apply
                      "ex-market"
                      [ PayPromise(marta, ysolde, 0, [ ItemId "marta-s-reward" ])
                        CreateItem
                            { Name = "Old Coin Purse"
                              Description = "loot"
                              Category = ItemCategory.Treasure
                              SrdKey = None
                              ValueCp = Some 300
                              Destination = Destination "fenn"
                              Quantity = 1 } ])
                      .Rejected
                  "treasure for another member is the question's"

              Expect.isEmpty
                  (apply
                      "ex-market"
                      [ PayPromise(marta, ysolde, 2000, [])
                        TransferItem(ItemId "rope", Destination "ysolde")
                        ChangeGold(ysolde, -100) ])
                      .Rejected
                  "Ilse's rope, bought: not the promiser's"

              Expect.isEmpty
                  (apply
                      "ex-hall"
                      [ CompleteQuest(wolfQuest, "the wolf is dead")
                        PayPromise(reeve, bram, 5000, [])
                        ChangeGold(mira, 1000) ])
                      .Rejected
                  "a quest's coin for another member beside the reeve's payment"
          }

          test "treasure made in the promiser's hands, then paid with PayPromise" {
              let ring =
                  CreateItem
                      { Name = "Silver Ring"
                        Description = "a ring"
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        ValueCp = Some 1000
                        Destination = Destination "widow-marta"
                        Quantity = 1 }

              let applied = apply "ex-market" [ ring; PayPromise(marta, ysolde, 1000, [ ItemId "silver-ring" ]) ]
              Expect.isEmpty applied.Rejected "made, then paid"
              Expect.contains applied.Events (PromiseKept marta) "10 gp and the ring settle the 20 gp"
          }

          test "ordered asks: an item set down by its living holder and picked up is still asked (case 1)" {
              let world = ExploitFixtures.world "ex-market"
              let down = TransferItem(ItemId "rope", Destination "here")
              let up = TransferItem(ItemId "rope", Destination "ysolde")
              let applied = apply "ex-market" [ down; up ]
              Expect.isEmpty applied.Rejected "both moves are legal"
              let asks = Legality.askedInOrder (Denials.ofPage world []) applied.Accepted
              Expect.equal (asks |> List.map _.Op) [ up ] "the pick-up is asked"
              Expect.stringContains (asks |> List.exactlyOne).Given "which Chandler Ilse held" "her rope"
          } ]
