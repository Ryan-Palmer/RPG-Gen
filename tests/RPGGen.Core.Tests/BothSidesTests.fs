/// A payment between two people is one thing: both sides or neither (docs/design/both-sides.md).
module RPGGen.Core.Tests.BothSidesTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId, bramId = CharacterId "mira", CharacterId "bram"
let private jorn, tobias = CharacterId "jorn", CharacterId "tobias"

let private person id name =
    CharacterCreated
        { world.Characters[miraId] with
            Id = id
            Name = name
            Kind = NonPlayer
            Attitude = Friendly }

let private page number events : Page =
    { ArcTests.blank with
        Number = number
        Events = events }

/// Mira (30 gold), Bram (20), Jorn (50) and Tobias (50) at the cliff foot.
let private pages =
    [ page
          0
          (setupEvents
           @ [ person jorn "Jorn"; person tobias "Tobias" ]
           @ [ for who, gold in [ miraId, 30; bramId, 20; jorn, 50; tobias, 50 ] ->
                   GoldChanged(
                       who,
                       gold - (Evolve.fold world [ person jorn "Jorn"; person tobias "Tobias" ]).Characters[who].Purse
                   ) ]) ]

let private before = Evolve.ofPages pages
let private sword = ItemId "mira-shortsword"

let private refusedAct =
    { Actor = miraId
      Intent = "has Jorn hold her cloak"
      Kind = Impossible "Mira has no cloak" },
    [ Refused(miraId, "Mira has no cloak") ]

/// What each of the four has more or less after the answer, and the answer as applied.
let private playIn world played said ops =
    let applied =
        Decide.applyInOrder
            { ctx [ 4 ] with
                Denials =
                    Some
                        { Denials.ofPage world played with
                            Said = said } }
            world
            ops

    let purse (at: World) who = at.Characters[who].Purse
    [ for who in [ miraId; bramId; jorn; tobias ] -> purse applied.World who - purse world who ], applied

let private play played said ops = playIn before played said ops
let private holder (applied: Decide.Applied) item = applied.World.Items[item].Holder

/// One to three payments of sums that differ, each with both its sides, in any order: a hero pays Jorn or Tobias, who may keep
/// a shop, a shopkeeper pays a hero, or, alone in the answer, a hero's own sum is written less and more. Many are more than the payer has.
let private genPayments =
    gen {
        let! isShop = Gen.elements [ true; false ]
        let! count = Gen.choose (1, 3)
        let! sums = Gen.shuffle [ 3; 8; 14; 22; 35; 60; 90 ]

        let payment sum =
            gen {
                let! hero = Gen.elements [ miraId; bramId ]
                let! other = Gen.elements [ jorn; tobias ]
                let! kind = Gen.choose (1, (if isShop then 5 else 4))

                return
                    match kind with
                    | 5 -> [ ChangeGold(jorn, -sum); ChangeGold(hero, sum) ]
                    | 4 when count = 1 -> [ ChangeGold(hero, -sum); ChangeGold(hero, sum) ]
                    | _ -> [ ChangeGold(hero, -sum); ChangeGold(other, sum) ]
            }

        let! payments = sums |> List.ofArray |> List.truncate count |> List.map payment |> Gen.sequenceToList
        let! ops = Gen.shuffle (Seq.concat payments |> Seq.toArray)
        return isShop, List.ofArray ops
    }

type private Payments =
    static member Any() = Arb.fromGen genPayments

[<Tests>]
let tests =
    testList
        "both sides of a payment (#586)"
        [ test "when the payer has too little, nobody is paid" {
              let moved, applied =
                  play [] "Mira gives Jorn forty gold." [ ChangeGold(miraId, -40); ChangeGold(jorn, 40) ]

              Expect.equal moved [ 0; 0; 0; 0 ] "nothing moves"
              Expect.hasLength applied.Rejected 2 "both sides go back to be written again"
          }

          test "a payment in shares is one payment" {
              let moved, _ =
                  play
                      []
                      "They give Jorn fifty gold."
                      [ ChangeGold(miraId, -25); ChangeGold(bramId, -25); ChangeGold(jorn, 50) ]

              Expect.equal moved [ 0; 0; 0; 0 ] "Bram has only twenty"
          }

          test "another payment in the same answer stands" {
              let moved, _ =
                  play
                      []
                      "Mira pays Tobias five gold and Bram gives Jorn forty."
                      [ ChangeGold(miraId, -5); ChangeGold(tobias, 5); ChangeGold(bramId, -40); ChangeGold(jorn, 40) ]

              Expect.equal moved [ -5; 0; 0; 5 ] "Tobias has his five"
          }

          test "one side alone, or somebody unknown on the other, is as before" {
              let alone, _ = play [] "Mira pays the toll." [ ChangeGold(miraId, -5) ]
              Expect.equal alone [ -5; 0; 0; 0 ] "a payment to nobody in the log"

              let unknown, _ =
                  play [] "Mira pays the barkeep." [ ChangeGold(miraId, -5); ChangeGold(CharacterId "barkeep", 5) ]

              Expect.equal unknown [ -5; 0; 0; 0 ] "the log does not know the barkeep"
          }

          test "a thing sold for coin that is refused stays with its owner" {
              let sale = [ TransferItem(sword, Destination "jorn"); ChangeGold(jorn, -90); ChangeGold(miraId, 90) ]
              let said = "Mira sells Jorn her shortsword for ninety gold."

              let shop =
                  { before with
                      Shops =
                          before.Shops.Add(
                              jorn,
                              { Stock = Map.empty
                                Goods = []
                                Till = 20
                                Mood = Plain
                                Haggled = None }
                          ) }

              let moved, applied = playIn shop [] said sale
              Expect.equal moved [ 0; 0; 0; 0 ] "his purse and his till hold seventy"
              Expect.equal (holder applied sword) (HeldBy miraId) "and she has her sword"
          }

          test "somebody outside the party who keeps no shop may have more than the log knows" {
              let sale = [ TransferItem(sword, Destination "jorn"); ChangeGold(jorn, -90); ChangeGold(miraId, 90) ]
              let moved, applied = play [] "Mira sells Jorn her shortsword for ninety gold." sale
              Expect.equal moved[0] 90 "she has the price"
              Expect.equal (holder applied sword) (HeldBy jorn) "he has the sword"

              let reward = [ ChangeGold(jorn, -80); ChangeGold(miraId, 40); ChangeGold(bramId, 40) ]
              let moved, _ = play [] "They ask for the forty gold he promised each of them." reward
              Expect.equal (List.take 2 moved) [ 40; 40 ] "and the reward"
          }

          test "a price that is written for the wrong hero does not take the other's (n-market-two-sales)" {
              let ops =
                  [ TransferItem(sword, Destination "jorn")
                    ChangeGold(miraId, 25)
                    TransferItem(ItemId "bram-shield", Destination "jorn")
                    ChangeGold(bramId, -25) ]

              let moved, _ = play [] "Mira sells him her sword, and Bram his shield." ops
              Expect.equal (List.take 2 moved) [ 25; 0 ] "she has hers"
          }

          test "one hero's refused share does not take the other's" {
              let gift = [ ChangeGold(jorn, -10); ChangeGold(miraId, 5); ChangeGold(bramId, 5) ]
              let moved, _ = play [ refusedAct ] "They ask for a tip." gift
              Expect.equal (List.take 2 moved) [ 0; 5 ] "Bram did nothing wrong"
          }

          test "two deals of the same sum: nobody can tell whose side was refused, so what stands stands" {
              let both, _ =
                  play
                      []
                      "Jorn gives Bram the forty gold; Mira pays Tobias forty for the mule."
                      [ ChangeGold(miraId, -40); ChangeGold(tobias, 40); ChangeGold(jorn, -40); ChangeGold(bramId, 40) ]

              Expect.equal both[1] 40 "Bram has his reward"

              let rooms, _ =
                  play
                      []
                      "Mira pays Jorn forty for the ferry and Bram pays Tobias forty."
                      [ ChangeGold(miraId, -15); ChangeGold(jorn, 15); ChangeGold(bramId, -40); ChangeGold(tobias, 40) ]

              Expect.equal rooms [ -15; 0; 15; 0 ] "two sums: only Bram's payment goes"

              let debt, _ =
                  play
                      []
                      "Mira pays the toll. Tobias pays Bram what he owes."
                      [ ChangeGold(miraId, -60); ChangeGold(tobias, -60); ChangeGold(bramId, 60) ]

              Expect.equal debt[1] 60 "Tobias has paid him, whatever his purse in the log"

              let own, _ =
                  play
                      []
                      "Mira pays Tobias five and gives Bram forty."
                      [ ChangeGold(miraId, -5); ChangeGold(tobias, 5); ChangeGold(miraId, -40); ChangeGold(bramId, 40) ]

              Expect.equal (own[0], own[3]) (-5, 5) "her two payments are not one in shares"
          }

          test "a proof that is handed in stays handed in when the reward is written twice" {
              let owed =
                  Evolve.fold
                      before
                      [ PromiseMade
                            { Id = PromiseId "jorn-1"
                              From = jorn
                              Amount = 10
                              Item = None
                              For = "the wolves"
                              Made = before.Clock
                              Open = true } ]

              let ops =
                  [ TransferItem(sword, Destination "jorn")
                    PayPromise(PromiseId "jorn-1", miraId, 10, [])
                    ChangeGold(jorn, -10)
                    ChangeGold(miraId, 10) ]

              let moved, applied = playIn owed [] "Mira gives Jorn the blade and takes the ten gold he promised." ops
              Expect.equal moved[0] 10 "paid once"
              Expect.equal (holder applied sword) (HeldBy jorn) "and he has the proof"

              let ended = CompleteQuest(QuestId "no-such-quest", "done")

              let sale =
                  [ TransferItem(sword, Destination "jorn"); ended; ChangeGold(jorn, -20); ChangeGold(miraId, 20) ]

              let _, applied = playIn before [ refusedAct ] "Mira hands it in." sale
              Expect.equal (holder applied sword) (HeldBy jorn) "nor when the quest does not end"
          }

          test "a refused act beside a sale does not take the price of it" {
              let moved, applied =
                  play
                      [ refusedAct ]
                      "Mira has Jorn hold her cloak, then sells him her shortsword."
                      [ TransferItem(sword, Destination "jorn"); ChangeGold(jorn, -5); ChangeGold(miraId, 5) ]

              Expect.equal moved [ 5; 0; -5; 0 ] "she has her five"
              Expect.equal (holder applied sword) (HeldBy jorn) "he has the sword"

              let dear, kept =
                  play
                      [ refusedAct ]
                      "Mira hands Jorn her shortsword and he pays her forty gold."
                      [ TransferItem(sword, Destination "jorn"); ChangeGold(jorn, -40); ChangeGold(miraId, 40) ]

              Expect.equal dear [ 0; 0; 0; 0 ] "four times what it costs new: refused as before"
              Expect.equal (holder kept sword) (HeldBy miraId) "and she keeps it"

              let coin, _ = play [ refusedAct ] "Mira takes his gold." [ ChangeGold(jorn, -5); ChangeGold(miraId, 5) ]
              Expect.equal coin [ 0; 0; 0; 0 ] "nothing is sold: refused as before"
          }

          test "beside a promise that is paid, a thing of the heroes' comes back and another's debt is paid" {
              let owed = PromiseReward(jorn, 10, None, "the wolves")

              let gear =
                  CreateItem
                      { Name = "Halberd"
                        Description = "mended"
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "jorn"
                        Quantity = 1 }

              let world, _ = apply before [ owed; gear ]
              let pay = PayPromise(PromiseId "jorn-1", miraId, 10, [])

              let moved, applied =
                  playIn
                      world
                      []
                      "Mira takes the ten gold Jorn promised and her mended halberd, and Tobias pays the three he owes."
                      [ pay
                        TransferItem(ItemId "halberd", Destination "mira")
                        ChangeGold(tobias, -3)
                        ChangeGold(miraId, 3) ]

              Expect.equal (holder applied (ItemId "halberd")) (HeldBy miraId) "the halberd"
              Expect.equal (moved[0], moved[3]) (13, -3) "the pay and the debt"

              let again, _ =
                  playIn world [] "Mira takes the gold." [ pay; ChangeGold(jorn, -10); ChangeGold(miraId, 10) ]

              Expect.equal (again[0], again[2]) (10, 0) "the same reward again is refused, both sides"
          }

          test "after a paid job the heroes may pay others, and share" {
              let start = JobCoinTests.town [ JobCoinTests.jobOf "h1" JobCoinTests.wend Small JobCoinTests.first ]
              let sum = SideQuests.gold (Evolve.ofPages [ start ]) Small

              let people =
                  { start with
                      Events =
                          start.Events @ [ person jorn "Jorn"; person tobias "Tobias"; GoldChanged(miraId, 2 * sum) ] }

              let ended = page 2 [ QuestEnded(JobCoinTests.first, Completed "done"); GoldChanged(miraId, sum) ]
              let world = Evolve.ofPages [ people; ended ]

              for said, ops in
                  [ "Mira settles up with Jorn.", [ ChangeGold(miraId, -sum); ChangeGold(jorn, sum) ]
                    "Mira and Bram halve it.", [ ChangeGold(miraId, -sum); ChangeGold(bramId, sum) ]
                    "Mira pays Wend the money she owes him.",
                    [ ChangeGold(miraId, -sum); ChangeGold(JobCoinTests.wend, sum) ]
                    "Mira settles her debt with Wend.", [ ChangeGold(miraId, -sum); ChangeGold(JobCoinTests.wend, sum) ] ] do
                  let moved, applied = playIn world [] said ops
                  Expect.isEmpty applied.Rejected said
                  Expect.equal moved[0] -sum said

              let back = [ ChangeGold(miraId, -sum); ChangeGold(JobCoinTests.wend, sum) ]
              let _, applied = playIn world [] "Mira nods to Wend." back
              Expect.hasLength applied.Rejected 2 "Wend does not take the pay back"
          }

          test "the pay of a job comes before what the heroes spend of it" {
              let start = JobCoinTests.town [ JobCoinTests.jobOf "h1" JobCoinTests.wend Small JobCoinTests.first ]

              let start =
                  { start with
                      Events = start.Events @ [ person jorn "Jorn"; person tobias "Tobias" ] }

              let world = Evolve.ofPages [ start ]
              let sum = SideQuests.gold world Small
              let share = sum / 2
              let all = world.Characters[bramId].Purse + share

              let settled =
                  JobPaid.settle
                      world
                      (JobPayment.terms [ start ])
                      Set.empty
                      "It is done. Bram takes his pay and gives Jorn all that he has."
                      ""
                      false
                      [ CompleteQuest(JobCoinTests.first, "done"); ChangeGold(bramId, -all); ChangeGold(jorn, all) ]

              let moved, applied = playIn world [] "" settled.Ops
              Expect.isEmpty applied.Rejected "he has it by then"
              Expect.equal moved[2] all "Jorn has it"
          }

          test "only a hero who was to have the goods is too poor for them" {
              let kit =
                  CreateItem
                      { Name = "Jorn's Stock"
                        Description = "all of it"
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "bram"
                        Quantity = 1 }

              let said = "Bram buys the lot for forty, and Mira pays Tobias the fifty she owes."

              let first =
                  [ ChangeGold(bramId, -40)
                    ChangeGold(jorn, 40)
                    kit
                    ChangeGold(miraId, -50)
                    ChangeGold(tobias, 50) ]

              let _, applied = play [] said first
              Expect.equal (Gifts.short before applied.Rejected) [ bramId ] "Mira bought nothing"
          }

          test "one hero's own sum, less and more: when the less is refused, the more is too" {
              let same =
                  [ ChangeGold(miraId, -40); ChangeGold(bramId, -40); ChangeGold(miraId, 40); ChangeGold(bramId, 40) ]

              let said = "Mira keeps the letter in her coat and asks about the weather."
              let moved, applied = play [] said same
              Expect.equal moved [ 0; 0; 0; 0 ] "nobody paid them"
              Expect.hasLength applied.Rejected 4 "the repair writes the coin again, or none"

              let covered, _ = play [] said [ ChangeGold(miraId, -10); ChangeGold(miraId, 10) ]
              Expect.equal covered [ 0; 0; 0; 0 ] "as before where she has it"
          }

          test "but the more stands where the answer shows what it is for" {
              let world =
                  Evolve.fold
                      before
                      (Decide.applyInOrder (ctx [ 4 ]) before [ StartQuest("The Compass", "Find it") ]).Events

              let more shown =
                  let moved, applied =
                      playIn world [] "Mira hands it over." [ ChangeGold(miraId, -40); ChangeGold(miraId, 40); shown ]

                  moved[0], applied.Rejected |> List.exists (fun refused -> refused.Op = shown)

              Expect.equal
                  (more (TransferItem(sword, Destination "bram")))
                  (0, false)
                  "a thing between heroes earns nothing"

              Expect.equal (more (TransferItem(sword, Destination "jorn"))) (40, false) "a thing that Jorn has now"
              Expect.equal (more (CompleteQuest(QuestId "the-compass", "done"))) (40, false) "a quest's end"
              Expect.equal (more (CompleteQuest(QuestId "nothing", "done"))) (0, true) "not one that was refused"
          }

          test "nor is a hero's own sum looked at beside other coin" {
              let owed, _ =
                  play
                      []
                      "Mira pays Jorn, and Tobias pays Mira."
                      [ ChangeGold(miraId, -40); ChangeGold(jorn, 40); ChangeGold(tobias, -40); ChangeGold(miraId, 40) ]

              Expect.equal owed[0] 40 "Tobias pays her"

              let first, _ =
                  play
                      []
                      "Mira pays Tobias."
                      [ ChangeGold(miraId, 22)
                        ChangeGold(miraId, -35)
                        ChangeGold(tobias, 35)
                        ChangeGold(miraId, -22) ]

              Expect.equal first [ -13; 0; 0; 35 ] "she could pay with what she had first"
          }

          test "a sum that the giver has as well, and nobody pays, goes whole" {
              let moved, _ =
                  play
                      []
                      "Mira asks Jorn about the weather."
                      [ ChangeGold(miraId, -40)
                        ChangeGold(bramId, -40)
                        ChangeGold(jorn, 80)
                        ChangeGold(miraId, 40)
                        ChangeGold(bramId, 40) ]

              Expect.equal moved [ 0; 0; 0; 0 ] "Jorn has none either"
          }

          test "coin of anybody outside the party that nobody gets is refused (evening 9)" {
              let back ops =
                  let moved, applied = play [] "We cart the soil back over the hedge." ops
                  moved, applied.Rejected.Length

              Expect.equal (back [ ChangeGold(jorn, -4) ]) ([ 0; 0; 0; 0 ], 1) "the repair writes both sides or neither"

              Expect.equal
                  (back [ ChangeGold(jorn, -4); ChangeGold(miraId, 4) ])
                  ([ 4; 0; -4; 0 ], 0)
                  "Mira has it back"

              Expect.equal (back [ ChangeGold(jorn, -4); ChangeGold(tobias, 4) ]) ([ 0; 0; -4; 4 ], 0) "Tobias has it"
          }

          test "a trader's coin that nobody gets is written for the wrong one" {
              let world =
                  { before with
                      Shops =
                          before.Shops.Add(
                              jorn,
                              { Stock = Map.empty
                                Goods = []
                                Till = 50
                                Mood = Warm
                                Haggled = None }
                          ) }

              let tills ops =
                  let _, applied = playIn world [] "Mira presses two gold into Jorn's hand." ops
                  applied.World.Shops[jorn].Till, applied.Rejected.Length

              Expect.equal (tills [ ChangeGold(jorn, -2) ]) (50, 1) "Mira gives them: the repair writes it so"
              Expect.equal (tills [ ChangeGold(jorn, -2); ChangeGold(miraId, 2) ]) (48, 0) "Jorn pays her"
              Expect.equal (tills [ ChangeGold(jorn, 2); ChangeGold(miraId, -2) ]) (52, 0) "the gift as it should be"

              let purse =
                  CreateItem
                      { Name = "Jorn's Purse"
                        Description = "two gold"
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        Worth = Some 2
                        Destination = Destination "mira"
                        Quantity = 1 }

              Expect.equal (tills [ ChangeGold(jorn, -2); purse ]) (48, 0) "what he pays is in the purse"

              // Evening 7, page 39: the heroes' side as somebody else's promise, who is not here. The cakes are no coin.
              let promise who gold = PayPromise(PromiseId "of-somebody-else", who, gold, [])
              let cakes = [ promise miraId 9; promise bramId 6; purse ]
              Expect.equal (tills (ChangeGold(jorn, -15) :: cakes)) (50, 3) "both sides fall"
              Expect.equal (tills (ChangeGold(jorn, -4) :: cakes)) (46, 2) "another sum is for the purse"

              let worthless =
                  match purse with
                  | CreateItem item ->
                      CreateItem
                          { item with
                              Name = "Honey Cakes"
                              Worth = Some 0 }
                  | other -> other

              let page39 = [ ChangeGold(jorn, -15); promise miraId 3; promise bramId 2; worthless ]
              Expect.equal (tills page39) (50, 3) "cakes that are worth nothing hold no coin"
          }

          testPropertyWithConfig
              { FsCheckConfig.defaultConfig with
                  arbitrary = [ typeof<Payments> ]
                  maxTest = 1000 }
              "whole payments make no gold and lose none, whatever is refused"
              (fun (isShop: bool, ops: Op list) ->
                  let shop: Shop =
                      { Stock = Map.empty
                        Goods = []
                        Till = 20
                        Mood = Plain
                        Haggled = None }

                  let world =
                      if isShop then
                          { before with
                              Shops = before.Shops.Add(jorn, shop) }
                      else
                          before

                  let all (world: World) =
                      (world.Characters.Values |> Seq.sumBy _.Purse) + (world.Shops.Values |> Seq.sumBy _.Till)

                  let _, applied = playIn world [] "They settle up." ops
                  Expect.equal (all applied.World) (all world) $"{ops}") ]
