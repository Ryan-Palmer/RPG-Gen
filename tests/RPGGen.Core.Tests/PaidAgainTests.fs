/// A reward that was paid is not paid again on a later page (#430, docs/design/paid-twice.md).
module RPGGen.Core.Tests.PaidAgainTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId, bramId, tamId = CharacterId "mira", CharacterId "bram", CharacterId "old-tam"

let private promised = fst (apply world [ PromiseReward(tamId, 20, None, "carrying his nets") ])

/// Old Tam has paid his 20 gold.
let private paid = fst (apply promised [ PayPromise(PromiseId "old-tam-1", miraId, 20, []) ])

let private coin = [ ChangeGold(miraId, 10); ChangeGold(bramId, 10) ]

let private judge (before: World) finished ops =
    let context =
        { ctx [ 4 ] with
            Denials =
                Some
                    { Denials.ofPage before [] with
                        Finished = finished } }

    Decide.applyInOrder context before ops

[<Tests>]
let tests =
    testList
        "a reward that is paid (#430)"
        [ test "asked about only when somebody here has paid, and the heroes get coin" {
              let sums world ops = PaidAgain.asked world ops |> List.map (fun (_, person, gold) -> person.Id, gold)

              Expect.equal (sums paid coin) [ tamId, 20 ] "he has paid"
              Expect.isEmpty (sums promised coin) "still owed"
              Expect.isEmpty (sums world coin) "nothing promised"
              Expect.isEmpty (sums paid [ SetFact("tide", "rising") ]) "no coin moves"
              let rich = Evolve.fold paid [ GoldChanged(miraId, 50) ]
              Expect.equal (sums rich [ ChangeGold(miraId, -20) ]) [ tamId, 20 ] "all of it goes to nobody"
              Expect.isEmpty (sums rich [ ChangeGold(miraId, -5) ]) "a drink or a tip"
              Expect.isEmpty (sums paid [ ChangeGold(miraId, 5) ]) "a small thing sold"

              let gone = Evolve.fold paid [ PartyMoved(world.PartyLocation, world.Party) ]
              Expect.isEmpty (sums gone coin) "the party has moved since"
          }

          test "a promise paid in part may still be paid; paid whole in two parts, it is paid" {
              let sums world = PaidAgain.asked world coin |> List.map (fun (_, person, gold) -> person.Id, gold)
              let promise = PromiseId "old-tam-1"


              let half = fst (apply promised [ PayPromise(promise, miraId, 10, []) ])
              Expect.isTrue half.Promises.Head.Open "half is still owed"
              Expect.isEmpty (sums half) "the other half may be paid"

              let whole = fst (apply half [ PayPromise(promise, bramId, 10, []) ])
              Expect.equal (sums whole) [ tamId, 20 ] "both halves are paid"
          }

          test "nothing is asked when the answer does more with worth, or more is owed" {
              let isAsked world ops = not (PaidAgain.asked world ops).IsEmpty
              let ledger = CompleteQuest(QuestId "ledger", "handed in")

              Expect.isTrue (isAsked paid (ChangeGold(tamId, -20) :: coin)) "his own side of it"
              Expect.isFalse (isAsked paid [ ChangeGold(miraId, -10); ChangeGold(bramId, 10) ]) "a share"

              Expect.isTrue
                  (isAsked paid [ ChangeGold(miraId, -9000); ChangeGold(bramId, 10) ])
                  "a share she has not got"

              Expect.isFalse (isAsked paid (ChangeGold(CharacterId "hanne", -20) :: coin)) "somebody else pays"

              let withLedger status =
                  Evolve.fold
                      paid
                      [ QuestStarted
                            { Id = QuestId "ledger"
                              Title = "The ledger"
                              Goal = "Bring back the ledger"
                              Notes = []
                              Status = status } ]

              Expect.isFalse (isAsked (withLedger QuestStatus.Active) (ledger :: coin)) "another job"

              Expect.isTrue
                  (isAsked (withLedger (QuestStatus.Completed "handed in")) (ledger :: coin))
                  "one that is over"

              Expect.isTrue
                  (isAsked paid (PayPromise(PromiseId "old-tam-1", miraId, 20, []) :: coin))
                  "a promise that is kept"

              Expect.isFalse (isAsked paid (PromiseReward(tamId, 5, None, "the rest") :: coin)) "a new promise"

              let own = paid.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy bramId)
              let toward target = TransferItem(own.Id, Destination target)
              Expect.isTrue (isAsked paid (toward "bram" :: coin)) "his own thing given to himself"

              Expect.isFalse (isAsked paid (toward "old-tam" :: coin)) "a sale"

              let proof =
                  Evolve.fold
                      paid
                      [ QuestStarted
                            { Id = QuestId "proof"
                              Title = own.Name
                              Goal = $"Bring the {own.Name}"
                              Notes = []
                              Status = QuestStatus.Active } ]

              Expect.isTrue (isAsked proof (toward "old-tam" :: coin)) "the quest's thing goes along with the coin"
              Expect.isTrue (isAsked paid (toward "mira" :: coin)) "a thing between heroes"

              let ware =
                  CreateItem
                      { Name = "Rope"
                        Description = "a coil of rope"
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "mira"
                        Quantity = 1 }

              Expect.isFalse (isAsked paid (ware :: coin)) "a purchase or a find"

              let owed = fst (apply paid [ PromiseReward(tamId, 7, None, "mending his boat") ])
              Expect.isFalse (isAsked owed coin) "he owes something else"

              let withGoal goal =
                  Evolve.fold
                      paid
                      [ QuestStarted
                            { Id = QuestId "nets"
                              Title = "The nets"
                              Goal = goal
                              Notes = []
                              Status = QuestStatus.Active } ]

              Expect.isTrue (isAsked (withGoal "Carry the nets for Old Tam for twenty gold") coin) "paid whole"
              Expect.isFalse (isAsked (withGoal "Carry the nets for Old Tam for forty gold") coin) "paid half"
              Expect.isFalse (isAsked (withGoal "Carry the nets for Old Tam for 20 gold each") coin) "paid to one"
          }

          test "the payer's side is refused with the coin, so that none is lost" {
              let why = PaidAgain.reason [ "Old Tam", 20 ]
              let rich = Evolve.fold paid [ GoldChanged(tamId, 50) ]
              let applied = judge rich (Some why) (ChangeGold(tamId, -20) :: coin)
              Expect.equal applied.Rejected.Length 3 "all three"

              let purse =
                  CreateItem
                      { Name = "Small Purse"
                        Description = "a purse of ten gold"
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        Worth = Some 10
                        Destination = Destination "mira"
                        Quantity = 1 }

              Expect.equal (judge rich (Some why) [ purse ]).Rejected.Length 1 "a repair's full purse"
              Expect.equal applied.World.Characters[tamId].Purse rich.Characters[tamId].Purse "his purse"
          }

          test "the coin is refused with the reason, and the rest of the answer stands" {
              let why = PaidAgain.reason [ "Old Tam", 20 ]
              let applied = judge paid (Some why) (SetFact("tide", "rising") :: coin)

              Expect.equal (applied.Rejected |> List.map _.Op) coin "the coin"
              Expect.equal (applied.Rejected |> List.collect _.Errors |> List.distinct) [ why ] "why"
              Expect.equal applied.World.Characters[miraId].Purse paid.Characters[miraId].Purse "her purse"
              Expect.isTrue (applied.World.Facts.ContainsKey "tide") "the fact"
          }

          test "a share between heroes stands in the repair, whatever the question said" {
              let why = PaidAgain.reason [ "Old Tam", 20 ]
              let share = [ ChangeGold(miraId, -5); ChangeGold(bramId, 5) ]
              Expect.isEmpty (judge paid (Some why) share).Rejected "it comes to nothing"

              // Mira has not that much, so the other half would be new gold.
              let poor = [ ChangeGold(miraId, -9000); ChangeGold(bramId, 9000) ]
              Expect.equal (judge paid (Some why) poor).Rejected.Length 2 "both halves"

              Expect.equal
                  (JobClosed.withoutTurnedBack paid.Party [ ChangeGold(miraId, 5) ] share)
                  share
                  "a share put right"

              Expect.isEmpty
                  (JobClosed.withoutTurnedBack paid.Party [ ChangeGold(miraId, 5) ] [ ChangeGold(miraId, -5) ])
                  "a refusal turned back"
          }

          test "a payer who has joined the party pays once too" {
              // The seam hunt's page (#593): she promised, joined, paid, and has nothing left.
              let joined =
                  { paid with
                      Party = paid.Party @ [ tamId ] }

              let purse = joined.Characters[tamId].Purse

              let ops =
                  [ ChangeGold(miraId, 40)
                    ChangeGold(bramId, 40)
                    ChangeGold(miraId, 40)
                    ChangeGold(tamId, -(purse + 40)) ]

              Expect.isFalse (PaidAgain.asked joined ops).IsEmpty "asked about"

              let applied = judge joined (Some(PaidAgain.reason [ "Old Tam", 20 ])) ops
              Expect.equal applied.Rejected.Length 4 "all four"
              Expect.equal applied.World.Characters[miraId].Purse joined.Characters[miraId].Purse "her purse"

              let rich = Evolve.fold joined [ GoldChanged(tamId, 50) ]

              Expect.isEmpty
                  (PaidAgain.asked rich [ ChangeGold(tamId, -5); ChangeGold(miraId, 5) ])
                  "a share from his own"
          }

          test "coin that the heroes lose to nobody is kept, by words that only speak of the pay" {
              let ops = [ ChangeGold(miraId, -10); ChangeGold(bramId, -10) ]
              let rich = Evolve.fold paid [ GoldChanged(miraId, 50); GoldChanged(bramId, 50) ]
              let small = [ ChangeGold(miraId, -1) ]
              Expect.isEmpty (judge rich (Some(PaidAgain.reason [ "Old Tam", 20 ])) small).Rejected "a round of drinks"
              let applied = judge rich (Some(PaidAgain.reason [ "Old Tam", 20 ])) ops
              Expect.equal (applied.Rejected |> List.map _.Op) ops "both"
              Expect.isEmpty (judge rich None ops).Rejected "other words: they may spend it"
          }

          test "coin turned round to the payer is no share" {
              let refused = [ ChangeGold(tamId, -20); ChangeGold(miraId, 20) ]

              Expect.isEmpty
                  (JobClosed.withoutTurnedBack paid.Party refused [ ChangeGold(miraId, -20); ChangeGold(tamId, 20) ])
                  "she does not pay it back"
          }

          test "the reason says how a share is written" {
              Expect.stringContains (PaidAgain.reason [ "Old Tam", 20 ]) "between the heroes" "both sides"
          }

          test "another job for the same giver, or another day, is not asked about" {
              let quest id goal =
                  QuestStarted
                      { Id = QuestId id
                        Title = id
                        Goal = goal
                        Notes = []
                        Status = QuestStatus.Active }

              let isAsked events = not (PaidAgain.asked (Evolve.fold paid events) coin).IsEmpty
              let nets = quest "nets" "Carry the nets for Old Tam for twenty gold"
              Expect.isTrue (isAsked [ nets ]) "the one job, paid"
              Expect.isTrue (isAsked [ quest "nets" "Carry the nets for Old Tam" ]) "the one job, no sum"
              Expect.isFalse (isAsked [ nets; quest "boat" "Find Old Tam's boat for ten gold" ]) "a second job, smaller"
              Expect.isFalse (isAsked [ quest "boat" "Find Old Tam's boat for ten gold" ]) "a job for another sum"
              Expect.isTrue (isAsked [ TimeAdvanced 1 ]) "a minute later"
              Expect.isFalse (isAsked [ TimeAdvanced 1440 ]) "the next day"
              Expect.isFalse (isAsked [ LongRestEnded paid.Clock ]) "a night's sleep"
          }

          test "words that ask for more, or for something else, leave the coin" {
              let applied = judge paid None coin
              Expect.isEmpty applied.Rejected "nothing refused"
              Expect.equal applied.World.Characters[miraId].Purse (paid.Characters[miraId].Purse + 10) "she has it"
          } ]
