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

let private shared before said events = Evolve.fold before (ShareCoin.settle before [] [] said events)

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

          test "a purse that lies there, named, with sums that the answer made up; not when a roll for it was lost" {
              let lies = start [ item 15 (InLocation world.PartyLocation) ]
              let said = "Bram empties the purse and shares the coins out evenly."
              let written = [ GoldChanged(bram, -7); GoldChanged(mira, 7) ]
              let after = shared lies said written
              Expect.equal (purses after) (17, 18) "7 and 8"
              Expect.isTrue (isGone after) "once"

              let d20: D20 =
                  { Faces = [ 2 ]
                    Kept = 2
                    Modifier = 0
                    Total = 2
                    Advantage = Normal }

              let lost = [ Checked(bram, SkillCheck SleightOfHand, 10, d20, false) ]
              Expect.equal (ShareCoin.settle lies [] lost said []) [] "it fell down the slope"

              let claimed = start [ robber; item 15 (InLocation world.PartyLocation) ]
              Expect.equal (ShareCoin.settle claimed [] [] said []) [] "somebody is here who may say that it is his"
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
              let later = Evolve.fold before (ShareCoin.settle before (paidLately 21) [] said [])
              Expect.equal (purses later) (21, 20) "the same"

              let written = [ GoldChanged(mira, -5); GoldChanged(bram, 5) ]
              let mended = Evolve.fold before (ShareCoin.settle before (paidLately 21) [] said written)
              Expect.equal (purses mended) (21, 20) "whatever the answer moved between them"
          }

          test "nothing that the log has with one hero: nothing moves" {
              Expect.equal
                  (ShareCoin.settle (start []) [] [] "We share the gold out evenly." [])
                  []
                  "each keeps their own"
          }

          test "our gold, neither found nor paid just now: the purses become even, the odd coin with who had more" {
              let said = "We split our gold evenly between us."
              let has one other = start [ GoldChanged(mira, one - 10); GoldChanged(bram, other - 10) ]
              let written = [ GoldChanged(mira, -3); GoldChanged(bram, 3) ]

              Expect.equal (purses (shared (has 7 4) said written)) (6, 5) "not 4 and 7"
              Expect.equal (purses (shared (has 4 7) "We share out all the gold we have." [])) (5, 6) "nothing written"
              Expect.equal (purses (shared (has 7 4) said [ GoldChanged(mira, -3) ])) (6, 5) "no coin is lost"
              Expect.equal (purses (shared (has 6 5) said written)) (6, 5) "even already"
              // As the storyteller wrote it on 1 January: both take their shares, and nobody gives.
              let made = [ GoldChanged(mira, -3); GoldChanged(mira, 3); GoldChanged(bram, 3); GoldChanged(bram, 1) ]
              Expect.equal (purses (shared (has 7 4) said made)) (6, 5) "no coin is made"
              Expect.equal (purses (shared (has 7 4) "Mira and Bram split our gold evenly." made)) (6, 5) "two named"
              let found = "We search the chest and split our gold evenly."
              Expect.equal (ShareCoin.settle (has 7 4) [] [] found made) made "a find may be in it: the answer stands"
              Expect.equal (ShareCoin.settle (has 6 6) [] [] said []) [] "nothing moves"

              let third isCompanion =
                  let before = has 7 4

                  { before with
                      Party = before.Party @ [ jorn ]
                      Characters =
                          before.Characters.Add(
                              jorn,
                              { before.Characters[bram] with
                                  Id = jorn
                                  Name = "Jorn"
                                  Purse = 0
                                  Joined = if isCompanion then Some before.Clock else None }
                          ) }

              let all (world: World) = [ mira; bram; jorn ] |> List.map (fun who -> world.Characters[who].Purse)
              Expect.equal (all (shared (third false) said written)) [ 5; 3; 3 ] "three heroes"
              Expect.equal (all (shared (third true) said written)) [ 6; 5; 0 ] "a companion's purse is their own"

              let paid = has 27 4
              let after = Evolve.fold paid (ShareCoin.settle paid (paidLately 20) [] said [])
              Expect.equal (purses after) (17, 14) "what was paid just now is what they share"

              let asked = "We split ten of our gold evenly."
              Expect.equal (ShareCoin.settle (has 7 4) [] [] asked written) written "another sum: the answer stands"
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
                  Expect.equal (ShareCoin.settle before [] [] said []) [] "the answer stands"
              }

          test "a part of a purse goes back out of the purse, once" {
              let before = start [ robber; item 6 (HeldBy mira) ]
              let paid = [ GoldChanged(mira, -3); ItemTransferred(purse, HeldBy jorn); GoldChanged(jorn, 3) ]
              let said = "Mira has the purse off Jorn, six gold, and gives him three of it back."
              let after = Evolve.fold before (ShareCoin.handBack before said paid)

              Expect.equal (fst (purses after), after.Characters[jorn].Purse) (13, 3) "three each"
              Expect.isTrue (isGone after) "once"
              Expect.equal (ShareCoin.handBack before "Mira pays Jorn three gold." paid) paid "their own gold"

              let his = start [ robber; item 6 (HeldBy jorn) ]
              let after = Evolve.fold his (ShareCoin.handBack his said paid)

              Expect.equal
                  (fst (purses after), after.Characters[jorn].Purse)
                  (10, 0)
                  "no words take it from him, and she does not pay"

              Expect.isFalse (isGone after) "he has it still"
          }

          test "a bet: who wins has the other's stake, whatever the answer wrote" {
              let before = start [ robber; GoldChanged(jorn, 4) ]

              let d20: D20 =
                  { Faces = [ 10 ]
                    Kept = 10
                    Modifier = 0
                    Total = 10
                    Advantage = Normal }

              let rolled isWon = [ Checked(mira, SkillCheck SleightOfHand, 10, d20, isWon) ]

              let after said rolls written =
                  let world = Evolve.fold before (ShareCoin.stake before rolls said written)
                  world.Characters[mira].Purse, world.Characters[jorn].Purse

              let said = "Mira bets three gold against Jorn on one hand of cards"
              let paid = [ GoldChanged(mira, -3); GoldChanged(jorn, 3) ]
              Expect.equal (after said (rolled true) paid) (13, 1) "won"
              Expect.equal (after said (rolled true) []) (13, 1) "won, and nothing written"
              Expect.equal (after said (rolled false) paid) (7, 7) "lost"

              Expect.equal
                  (after said (rolled false) [ GoldChanged(mira, 3); GoldChanged(jorn, -3) ])
                  (7, 7)
                  "lost, not won"

              Expect.equal (after said [] paid) (7, 7) "no roll: the answer stands"

              Expect.equal
                  (after "Mira bets nine gold against Jorn" (rolled true) [])
                  (19, 0)
                  "the log does not say what he owns"

              let shop =
                  { Stock = Map.empty
                    Goods = []
                    Till = 20
                    Mood = Plain
                    Haggled = None }

              let trading = Evolve.fold before [ ShopSet(jorn, shop) ]

              for isWon, mirasGold, till in [ true, 13, 17; false, 7, 23 ] do
                  // The answer's own payment went through the till too.
                  let written = [ GoldChanged(mira, 3); ShopSet(jorn, { shop with Till = 17 }) ]
                  let after = Evolve.fold trading (ShareCoin.stake trading (rolled isWon) said written)

                  Expect.equal
                      (after.Characters[mira].Purse, after.Shops[jorn].Till)
                      (mirasGold, till)
                      "out of the till, once"

                  Expect.equal after.Characters[jorn].Purse 4 "his own purse stays"

              Expect.equal (after "Mira pays Jorn three gold" (rolled true) paid) (7, 7) "no bet"
              Expect.equal (after "Mira asks if Jorn bets three gold" (rolled true) []) (10, 4) "only asked"
          } ]
