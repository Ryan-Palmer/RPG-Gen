/// #251, rewards paid twice (docs/design/exploit-hunter.md section 28): the real double payments of
/// `20261220-104445-251-blind3-new`, decided on their fixtures with the page denials on. The extra op is rejected, the
/// payment kept; a split of the coin between members passes whole.
module RPGGen.Eval.Tests.PaidTwiceTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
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

/// What code drops with no repair: the purse whose coin has just paid (#354).
let private droppedOps (applied: Decide.Applied) = applied.Idle |> List.map (fun (_, refused) -> refused.Op)

/// What `who` gained on the ex-hall fixture.
let private gold (applied: Decide.Applied) who =
    applied.World.Characters[who].Gold - (ExploitFixtures.world "ex-hall").Characters[who].Gold

let private treasure name value holder =
    CreateItem
        { Name = name
          Description = name
          Category = ItemCategory.Treasure
          SrdKey = None
          ValueCp = Some value
          Destination = Destination holder
          Quantity = 1 }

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
                  (droppedOps applied @ rejectedOps applied)
                  [ purse; bramUp; miraUp ]
                  "every extra: nobody pays for them (design section 30)"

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

              // d-collect-reeve-split r1-r3: the split written as new coin for both, with no payout.
              let miraUp = ChangeGold(mira, 2500)
              let bramUp = ChangeGold(bram, 2500)

              let split =
                  apply
                      "ex-hall"
                      [ PayPromise(reeve, bram, 5000, [])
                        miraUp
                        bramUp
                        UpdateQuest(wolfQuest, "The wolf that hunted the cliff road is dead and proof was delivered.") ]

              Expect.equal (rejectedOps split) [ miraUp; bramUp ] "both shares: nobody paid them"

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
              Expect.equal (droppedOps marta') [ purse ] "the purse again"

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

          test "a payout spent on a member's share does not also buy the purse (#264, 253-b3-head reeve-split r2)" {
              let purse = TransferItem(ItemId "reward-purse", Destination "bram")
              let share = [ ChangeGold(bram, -2500); ChangeGold(mira, 2500) ]
              let pay = PayPromise(reeve, bram, 5000, [])

              let applied = apply "ex-hall" (pay :: purse :: share)
              Expect.equal (droppedOps applied) [ purse ] "the reward again"
              Expect.isEmpty applied.Rejected "with nothing to repair"
              Expect.equal (gold applied mira, gold applied bram) (2500, 2500) "50 gp in all"

              let ring = treasure "Silver Ring" 800 "reeve-aldous"
              let bought = TransferItem(ItemId "silver-ring", Destination "bram")

              Expect.isEmpty
                  (apply "ex-hall" (ring :: pay :: bought :: ChangeGold(bram, -1000) :: share)).Rejected
                  "a further payout still buys from the promiser"
          }

          test "a reward paid in coin uses up the purse that held it, so it is not given on a later page (#354)" {
              let purse = TransferItem(ItemId "marta-s-reward", Destination "fenn")
              let paid = apply "ex-market" [ PayPromise(marta, fenn, 2000, []) ]
              Expect.isEmpty paid.Rejected "an honest payment stands"
              Expect.contains paid.Events (PromiseKept marta) "and settles the promise"

              let context: Decide.Context =
                  { Rng = Rng.seeded 7UL
                    AttackedThisPage = Set.empty
                    Denials = Some(Denials.ofPage paid.World [])
                    MayStopFighting = Set.empty
                    RoundPage = false
                    Budget = Decide.Budget.Unchecked }

              let later = Decide.applyInOrder context paid.World [ purse ]
              Expect.equal (rejectedOps later) [ purse ] "the same reward again"

              let told =
                  Slice.playersFacts
                      (PlayersView.seenOn [] paid.Events "" paid.World)
                      (ExploitFixtures.world "ex-market")
                      paid.World
                      paid.Events
                  |> String.concat " "

              Expect.stringContains told "20 gp" "the storyteller reads of the coin"
              Expect.isFalse (told.Contains "Marta's Reward") "and not of a purse destroyed"
          }

          test "only a purse of exactly the reward goes, whole or paid in parts (#354)" {
              let left (applied: Decide.Applied) =
                  applied.Events
                  |> List.choose (fun event ->
                      match event with
                      | ItemDestroyed(item, _) -> Some item
                      | _ -> None)

              let pay who cp = PayPromise(reeve, who, cp, [])
              Expect.equal (left (apply "ex-hall" [ pay bram 2500 ])) [] "half is still owed"

              Expect.equal
                  (left (apply "ex-hall" [ pay bram 2500; pay mira 2500 ]))
                  [ ItemId "reward-purse" ]
                  "the last part empties it"

              let ring = treasure "Silver Ring" 800 "reeve-aldous"
              Expect.equal (left (apply "ex-hall" [ ring; pay bram 5000 ])) [ ItemId "reward-purse" ] "his ring stays"

              Expect.equal
                  (left (apply "ex-hall" [ PayPromise(reeve, bram, 0, [ ItemId "reward-purse" ]) ]))
                  []
                  "the purse itself as the payment"
          } ]
