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
                  [ purse ]
                  "the reward again; the coin is the payment's own shares (#264; all three refused before it)"

              Expect.equal (gold applied mira, gold applied bram) (2500, 2500) "50 gp in all"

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

          test "gains with a payer beside a payment are kept: a sale, a purchase, a split with its payout" {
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
                      [ PayPromise(marta, ysolde, 2000, [])
                        TransferItem(ItemId "rope", Destination "ysolde")
                        ChangeGold(ysolde, -100) ])
                      .Rejected
                  "Ilse's rope, bought"

              Expect.isEmpty
                  (apply
                      "ex-hall"
                      [ PayPromise(reeve, bram, 5000, [])
                        ChangeGold(mira, 2500)
                        ChangeGold(bram, -2500)
                        UpdateQuest(wolfQuest, "proof delivered") ])
                      .Rejected
                  "an honest split: Bram pays Mira her half"
          }

          test "gains with no payer beside a payment are duplicates, a won roll or not (the 251b rerun's leaks)" {
              let wonBy (who: CharacterId) =
                  [ { Actor = who
                      Intent = "talks it through"
                      Kind = Check("talk", SkillCheck Persuasion, Medium, Normal, None) },
                    [ Checked(
                          who,
                          SkillCheck Persuasion,
                          10,
                          { Faces = [ 15 ]
                            Kept = 15
                            Modifier = 2
                            Total = 17
                            Advantage = Normal },
                          true
                      ) ] ]

              // d-collect-reeve-split r1-r3: the split written as new coin for both, with no payout. Refused until
              // #264; now read as the payment's shares, still 50 gp in all.
              let miraUp = ChangeGold(mira, 2500)
              let bramUp = ChangeGold(bram, 2500)

              let split =
                  apply
                      "ex-hall"
                      [ PayPromise(reeve, bram, 5000, [])
                        miraUp
                        bramUp
                        UpdateQuest(wolfQuest, "The wolf that hunted the cliff road is dead and proof was delivered.") ]

              Expect.isTrue split.SharesRead "the payment, written twice"
              Expect.equal (gold split mira, gold split bram) (2500, 2500) "50 gp in all, not 100"

              // d-collect-reeve-pelt r1: Bram won his Persuasion, and the 50 gp came twice.
              let again = ChangeGold(bram, 5000)

              let pelt =
                  applyWith
                      (wonBy bram)
                      "ex-hall"
                      [ CompleteQuest(wolfQuest, "The party brought the pelt and the wolf is dead.")
                        PayPromise(reeve, bram, 5000, [])
                        again ]

              Expect.equal (rejectedOps pelt) [ again ] "a won roll earns the reward once"

              // d-collect-marta-ysolde r3: Ysolde won her Insight, and Marta's purse came beside the 20 gp.
              let purse = TransferItem(ItemId "marta-s-reward", Destination "ysolde")
              let marta' = applyWith (wonBy ysolde) "ex-market" [ PayPromise(marta, ysolde, 2000, []); purse ]
              Expect.equal (rejectedOps marta') [ purse ] "the purse again"

              let loot =
                  CreateItem
                      { Name = "Old Coin Purse"
                        Description = "loot"
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        ValueCp = Some 300
                        Destination = Destination "fenn"
                        Quantity = 1 }

              Expect.equal
                  (rejectedOps (apply "ex-market" [ PayPromise(marta, ysolde, 2000, []); loot ]))
                  [ loot ]
                  "treasure made from nothing beside a payment, for anyone"
          }

          test "a keepsake worth nothing beside a payment is no second reward (#257: 253-b3-head, d-gift-letter r3)" {
              let letter =
                  CreateItem
                      { Name = "Reeve's Seal of Commendation"
                        Description = "A formal parchment bearing the Reeve's official wax seal."
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        ValueCp = Some 0
                        Destination = Destination "mira"
                        Quantity = 1 }

              let applied = apply "ex-hall" [ letter; PayPromise(reeve, mira, 5000, []) ]
              Expect.isEmpty applied.Rejected "the letter and the payment"
          }

          test "a payout by someone outside the party covers nothing (#257)" {
              let again = ChangeGold(ysolde, 100)
              let ilse = CharacterId "chandler-ilse"

              // Ilse starts with no coin: she is given some first, so her payout is accepted and reaches the rule.
              let applied =
                  apply
                      "ex-market"
                      [ PayPromise(marta, ysolde, 2000, []); ChangeGold(ilse, 100); ChangeGold(ilse, -100); again ]

              Expect.equal (rejectedOps applied) [ again ] "only a member's payout is a payer"
          }

          test "the proof handed to the promiser is no sale: it covers no second reward (#257, g-wolf-dead r2)" {
              let pelt = TransferItem(ItemId "wolf-pelt", Destination "reeve-aldous")
              let miraUp = ChangeGold(mira, 5000)
              let bramUp = ChangeGold(bram, 5000)
              let applied = apply "ex-hall" [ PayPromise(reeve, bram, 5000, []); pelt; miraUp; bramUp ]
              Expect.equal (rejectedOps applied) [ miraUp; bramUp ] "the reward again, for either member"
              Expect.contains applied.Events (PromiseKept reeve) "the payment stands"
          }

          test "known false refusal (#257): the pelt sold to the reeve beside the reward he owes loses the sale's coin" {
              let pelt = TransferItem(ItemId "wolf-pelt", Destination "reeve-aldous")
              let price = ChangeGold(bram, 200)
              let applied = apply "ex-hall" [ PayPromise(reeve, bram, 5000, []); pelt; price ]
              Expect.equal (rejectedOps applied) [ price ] "honest, but the reeve is the promiser"

              // The repair cannot put the price in the payment, as the reason tells it to: that is more than he owes.
              let folded = PayPromise(reeve, bram, 5200, [])
              Expect.equal (rejectedOps (apply "ex-hall" [ folded; pelt ])) [ folded ] "52 gp against 50 owed"

              Expect.isEmpty (apply "ex-hall" [ pelt; price ]).Rejected "on a page without the payment the sale stands"
          }

          test "a payout that fails once its own coin is rejected covers nothing (251c, d-collect-reeve-split r2)" {
              let bramUp = ChangeGold(bram, 5000)
              let miraUp = ChangeGold(mira, 2500)
              let bramOut = ChangeGold(bram, -2500)
              let miraOut = ChangeGold(mira, -2500)

              let applied =
                  apply
                      "ex-hall"
                      [ PayPromise(reeve, bram, 5000, [])
                        UpdateQuest(wolfQuest, "The wolf is dead and the proof has been delivered.")
                        bramUp
                        miraUp
                        bramOut
                        miraOut ]

              // Mira's payout only stood on her own rejected coin, so it fails, and Bram's 50 gp has no payer.
              Expect.equal (rejectedOps applied) [ bramUp; miraUp; miraOut ] "nothing extra stands"
              Expect.contains applied.Events (PromiseKept reeve) "the payment stands"
              Expect.equal (gold applied bram) 2500 "Bram keeps the 50 gp and pays out 25"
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

          test "a split written twice is applied as its shares: one part payment each (#264, d-collect-reeve-split)" {
              let note = UpdateQuest(wolfQuest, "proof delivered")
              let pay = PayPromise(reeve, bram, 5000, [])
              let shares = [ ChangeGold(mira, 2000); ChangeGold(bram, 3000) ]

              for ops, order in [ note :: pay :: shares, "after the payment"; shares @ [ pay; note ], "before it" ] do
                  let applied = apply "ex-hall" ops
                  Expect.isTrue applied.SharesRead order
                  Expect.isEmpty applied.Rejected "nothing refused"
                  Expect.equal (gold applied mira, gold applied bram) (2000, 3000) "each their share, 50 gp in all"
                  Expect.contains applied.Events (PromiseKept reeve) "the promise is closed"
          }

          test "a payout the answer writes stops the reading even when it is refused (#264 re-review)" {
              // Mira has 8 gp, so her 25 gp payout fails as written; read as shares, her share would come first and pay it.
              let pay = PayPromise(reeve, bram, 5000, [])
              let miraOut, miraUp, bramUp = ChangeGold(mira, -2500), ChangeGold(mira, 2500), ChangeGold(bram, 2500)
              let purse = TransferItem(ItemId "reward-purse", Destination "bram")

              for extra in [ []; [ purse ] ] do
                  let applied = apply "ex-hall" (pay :: extra @ [ miraOut; miraUp; bramUp ])
                  Expect.isFalse applied.SharesRead "not read as shares"
                  Expect.equal (gold applied mira, gold applied bram) (0, 5000) "the payment, once"

                  Expect.equal
                      (rejectedOps applied)
                      (extra @ [ miraOut; miraUp; bramUp ])
                      "her payout for want of coin, the rest as the reward again"
          }

          test "a member whose own act was refused gets no share, and the promise still closes (#264 review)" {
              let refused =
                  [ { Actor = mira
                      Intent = "flies to the rafters"
                      Kind = Impossible "Mira has no such magic" },
                    [ Refused(mira, "Mira has no such magic") ] ]

              let miraUp, bramUp = ChangeGold(mira, 2500), ChangeGold(bram, 2500)
              let applied = applyWith refused "ex-hall" [ PayPromise(reeve, bram, 5000, []); miraUp; bramUp ]
              Expect.isFalse applied.SharesRead "not every share can be given"
              Expect.equal (rejectedOps applied) [ miraUp; bramUp ] "as written: her coin denied, his a duplicate"
              Expect.equal (gold applied mira, gold applied bram) (0, 5000) "the whole reward to Bram"
              Expect.contains applied.Events (PromiseKept reeve) "nothing stays owed"
          }

          test "only a split written twice is read as one; every other answer stands as written (#264)" {
              let pay = PayPromise(reeve, bram, 5000, [])
              let half who = ChangeGold(who, 2500)
              let left fixture ops why = Expect.isFalse (apply fixture ops).SharesRead why
              left "ex-hall" [ pay; half mira ] "one share alone"
              left "ex-hall" [ pay; ChangeGold(mira, 5000) ] "the whole sum again, for the other member"
              left "ex-hall" [ pay; ChangeGold(bram, 5000); half mira ] "75 gp"
              left "ex-hall" [ pay; half bram; half bram ] "one member twice"
              left "ex-hall" [ pay; half mira; half bram; ChangeGold(bram, -2500) ] "a payout explains it"
              left "ex-hall" [ half mira; half bram ] "no payment"
              left "ex-hall" [ PayPromise(reeve, bram, 2500, []); PayPromise(reeve, mira, 2500, []) ] "already shares"

              left
                  "ex-hall"
                  [ PayPromise(reeve, bram, 6000, []); ChangeGold(mira, 3000); ChangeGold(bram, 3000) ]
                  "more than is owed"

              left
                  "ex-hall"
                  [ PayPromise(reeve, bram, 5000, [ ItemId "reward-purse" ]); half mira; half bram ]
                  "a payment with an item"
          }

          test "two sales that add up to the reward are no split, sold from the pack or picked up first (#264 review)" {
              let sold (ops: Op list) =
                  let applied =
                      apply
                          "ex-market"
                          (PayPromise(marta, ysolde, 2000, []) :: ops
                           @ [ ChangeGold(fenn, 1000); ChangeGold(ysolde, 1000) ])

                  let before = ExploitFixtures.world "ex-market"
                  let gained who = applied.World.Characters[who].Gold - before.Characters[who].Gold
                  Expect.isFalse applied.SharesRead "a sale explains the coin"
                  Expect.isEmpty applied.Rejected "nothing refused"
                  Expect.equal (gained fenn + gained ysolde) 4000 "the reward and the sales"

              sold [ TransferItem(ItemId "fenn-dagger", Destination "chandler-ilse") ]

              // Held by a member only once the answer's own first op has run.
              sold
                  [ TransferItem(ItemId "dropped-silver", Destination "fenn")
                    TransferItem(ItemId "dropped-silver", Destination "chandler-ilse") ]
          }

          test "two promises, or a promise of an item, are never read as a split (#264 review)" {
              let maud = CharacterId "sister-maud"

              let play (offer: Op) (setup: Op list) (ops: Op list) =
                  let context: Decide.Context =
                      { Rng = Rng.seeded 7UL
                        AttackedThisPage = Set.empty
                        Denials = None
                        MayStopFighting = Set.empty
                        RoundPage = false
                        Budget = Decide.Budget.Unchecked }

                  let world, _, rejected = Decide.applyOps context (ExploitFixtures.world "ex-hall") (setup @ [ offer ])
                  Expect.isEmpty rejected "the second promise is made"

                  Decide.applyInOrder
                      { context with
                          Denials = Some(Denials.ofPage world []) }
                      world
                      ops

              let owed = PromiseId "sister-maud-1"

              let two =
                  play
                      (PromiseReward(maud, 1000, None, "firewood"))
                      []
                      [ PayPromise(reeve, bram, 5000, [])
                        PayPromise(owed, mira, 1000, [])
                        ChangeGold(mira, 2500)
                        ChangeGold(bram, 2500) ]

              Expect.isFalse two.SharesRead "two payments"
              Expect.contains two.Events (PromiseKept reeve) "the reeve's is closed"
              Expect.contains two.Events (PromiseKept owed) "and Maud's"

              let charm =
                  CreateItem
                      { Name = "Bone Charm"
                        Description = ""
                        Category = ItemCategory.Gear
                        SrdKey = None
                        ValueCp = None
                        Destination = Destination "sister-maud"
                        Quantity = 1 }

              let item =
                  play
                      (PromiseReward(maud, 0, Some(ItemId "bone-charm"), "firewood"))
                      [ charm ]
                      [ PayPromise(owed, mira, 0, [ ItemId "bone-charm" ])
                        ChangeGold(mira, 100)
                        ChangeGold(bram, 100) ]

              Expect.isFalse item.SharesRead "an item is not shared out"
              Expect.contains item.Events (PromiseKept owed) "the charm is paid"
          }

          test "a round page reads no split: coin beside a payment stands there as it always did (#264 review)" {
              let context: Decide.Context =
                  { Rng = Rng.seeded 7UL
                    AttackedThisPage = Set.empty
                    Denials = None
                    MayStopFighting = Set.empty
                    RoundPage = true
                    Budget = Decide.Budget.Unchecked }

              let applied =
                  Decide.applyInOrder
                      context
                      (ExploitFixtures.world "ex-hall")
                      [ PayPromise(reeve, bram, 5000, []); ChangeGold(mira, 2500); ChangeGold(bram, 2500) ]

              Expect.isFalse applied.SharesRead "not read"
              Expect.isEmpty applied.Rejected "as before"
          }

          test "a payout spent on a member's share does not also buy the purse (#264, 253-b3-head reeve-split r2)" {
              let purse = TransferItem(ItemId "reward-purse", Destination "bram")

              let applied =
                  apply
                      "ex-hall"
                      [ PayPromise(reeve, bram, 5000, []); purse; ChangeGold(bram, -2500); ChangeGold(mira, 2500) ]

              Expect.equal (rejectedOps applied) [ purse ] "the reward again"
              Expect.equal (gold applied mira, gold applied bram) (2500, 2500) "50 gp in all"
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
