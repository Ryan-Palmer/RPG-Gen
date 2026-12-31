/// A payment between two people is one thing: both sides or neither (docs/design/both-sides.md).
module RPGGen.Core.Tests.BothSidesTests

open Expecto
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
              let moved, applied =
                  play
                      []
                      "Mira sells Jorn her shortsword for ninety gold."
                      [ TransferItem(sword, Destination "jorn"); ChangeGold(jorn, -90); ChangeGold(miraId, 90) ]

              Expect.equal moved [ 0; 0; 0; 0 ] "Jorn has only fifty"
              Expect.equal (holder applied sword) (HeldBy miraId) "and she has her sword"
          }

          test "a refused act beside a sale does not take the price of it" {
              let moved, applied =
                  play
                      [ refusedAct ]
                      "Mira has Jorn hold her cloak, then sells him her shortsword."
                      [ TransferItem(sword, Destination "jorn"); ChangeGold(jorn, -5); ChangeGold(miraId, 5) ]

              Expect.equal moved [ 5; 0; -5; 0 ] "she has her five"
              Expect.equal (holder applied sword) (HeldBy jorn) "he has the sword"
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
          } ]
