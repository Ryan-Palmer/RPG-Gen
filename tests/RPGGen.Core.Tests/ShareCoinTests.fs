/// A plain order to share coin, and a part of a purse handed back (docs/design/share-coin.md).
module RPGGen.Core.Tests.ShareCoinTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira, bram, jorn = CharacterId "mira", CharacterId "bram", CharacterId "jorn"
let private purse = ItemId "raider-s-purse"
let private elsewhere = LocationId "elsewhere"

let private item worth holder =
    ItemCreated
        { Id = purse
          Name = "Raider's Purse"
          Kind = Treasure worth
          Description = ""
          Holder = holder
          Quantity = 1
          Tags = Set.empty }

let private robber =
    CharacterCreated
        { world.Characters[mira] with
            Id = jorn
            Name = "Jorn"
            Kind = NonPlayer
            Attitude = Hostile
            Purse = 0 }

/// The two heroes, each with 10 gold, and nobody else.
let private start events =
    let gone =
        World.present world
        |> List.filter (fun person -> not (List.contains person.Id world.Party))
        |> List.map (fun person -> CharacterMoved(person.Id, elsewhere))

    let gold = [ mira; bram ] |> List.map (fun who -> GoldChanged(who, 10 - world.Characters[who].Purse))
    Evolve.fold world (gone @ gold @ events)

let private purses (world: World) = world.Characters[mira].Purse, world.Characters[bram].Purse
let private isGone (world: World) = world.Items[purse].Tags.Contains "destroyed"

let private shared before said events = Evolve.fold before (ShareCoin.settle before [] said events)

let private paidLately gold : Page list =
    [ { RPGGen.Tests.Blank.page 4 with
          Events = [ GoldChanged(mira, gold) ] } ]

[<Tests>]
let tests =
    testList
        "ShareCoin"
        [ test "a purse that is taken and split: equal shares, the odd coin to the taker, the purse is gone" {
              let after =
                  shared
                      (start [ item 15 (InLocation world.PartyLocation) ])
                      "Bram takes the purse and splits it down the middle with Mira"
                      [ ItemTransferred(purse, HeldBy bram) ]

              Expect.equal (purses after) (17, 18) "7 and 8"
              Expect.isTrue (isGone after) "once"
          }

          test "shares that the answer wrote beside the purse are not paid as well" {
              let after =
                  shared
                      (start [ item 22 (HeldBy bram) ])
                      "We split the purse."
                      [ GoldChanged(mira, 6); GoldChanged(bram, 6) ]

              Expect.equal (purses after) (21, 21) "11 each"
          }

          test "the gold, when the only coin is in a purse of one hero" {
              let after = shared (start [ item 20 (HeldBy mira) ]) "We share the gold out evenly." []
              Expect.equal (purses after) (20, 20) "10 each"
          }

          test "what one hero got on this page, and on the last one; their own gold stays" {
              let now = shared (start []) "Mira takes the coins and we split them." [ GoldChanged(mira, 21) ]
              Expect.equal (purses now) (21, 20) "11 and 10"

              let before = start [ GoldChanged(mira, 21) ]
              let said = "We share the gold out evenly."
              let later = Evolve.fold before (ShareCoin.settle before (paidLately 21) said [])
              Expect.equal (purses later) (21, 20) "the same"

              let written = [ GoldChanged(mira, -5); GoldChanged(bram, 5) ]
              let mended = Evolve.fold before (ShareCoin.settle before (paidLately 21) said written)
              Expect.equal (purses mended) (21, 20) "whatever the answer moved between them"
          }

          test "nothing that the log has with one hero: nothing moves" {
              Expect.equal (ShareCoin.settle (start []) [] "We share the gold out evenly." []) [] "each keeps their own"
          }

          for said in
              [ "We'll split the purse at the inn."
                "Bram wants to split the purse."
                "Should we split the purse?"
                "We split the purse three ways."
                "We split the purse evenly with the guide."
                "We split the purse with Jorn."
                "We split the purse, and Mira gives the ferryman a part."
                "\"Split the purse!\" says Bram."
                "We share the bread and count the purse."
                "Bram wants his share of the purse."
                "Mira keeps the purse."
                "We split ten gold of the purse." ] do
              test $"no plain order: {said}" {
                  let before = start [ robber; item 20 (HeldBy mira) ]
                  Expect.equal (ShareCoin.settle before [] said []) [] "the answer stands"
              }

          test "a part of a purse goes back out of the purse, once" {
              let before = start [ robber; item 6 (HeldBy mira) ]
              let paid = [ GoldChanged(mira, -3); ItemTransferred(purse, HeldBy jorn); GoldChanged(jorn, 3) ]
              let said = "Mira has the purse off Jorn, six gold, and gives him three of it back."
              let after = Evolve.fold before (ShareCoin.handBack before said paid)

              Expect.equal (fst (purses after), after.Characters[jorn].Purse) (13, 3) "three each"
              Expect.isTrue (isGone after) "once"
              Expect.equal (ShareCoin.handBack before "Mira pays Jorn three gold." paid) paid "their own gold"
          } ]
