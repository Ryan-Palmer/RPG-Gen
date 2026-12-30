/// #611: the number of things given or used up, written as gold too.
module RPGGen.Core.Tests.CountAsGoldTests

open Expecto
open RPGGen.Core

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"
let private tam = CharacterId "old-tam"

let private pile id name count holder =
    ItemCreated
        { Id = ItemId id
          Name = name
          Kind = Gear
          Description = ""
          Holder = holder
          Quantity = count
          Tags = Set.empty }

let private world =
    Evolve.fold
        Fixture.world
        [ pile "bandages" "Bandages" 8 (HeldBy mira)
          pile "flasks" "Flasks of Oil" 12 (HeldBy mira)
          pile "rope" "Rope" 1 (HeldBy bram) ]

let private pays who gold = ChangeGold(who, -gold)
let private gives = TransferItem(ItemId "bandages", Destination "old-tam")

let private dropped earlier said beat ops =
    let left, gone = CountAsGold.drop world earlier said beat ops
    Expect.equal (List.length left + List.length gone) (List.length ops) "none is lost"
    gone

let private three = "Mira gives Old Tam 3 bandages for his bad hand."

[<Tests>]
let tests =
    testList
        "a number of things is no gold (#611)"
        [ test "the number that the words give for her own pile" {
              let made =
                  CreateItem
                      { Name = "Offered Bandage"
                        Description = ""
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "here"
                        Quantity = 1 }

              for said, gold, moved in
                  [ three, 3, gives
                    "Mira leaves one of her bandages on the step.", 1, made
                    "Mira gives Old Tam three of her bandages.", 3, gives
                    "Mira burns one of her bandages.", 1, DestroyItem(ItemId "bandages", "burnt")
                    "So I've got a dozen flasks of oil, yeah? I use up three of them on the gears.",
                    3,
                    UpdateDescription(EntityRef.Item(ItemId "flasks"), "some are empty")
                    "Mira pours out both flasks of oil.", 2, DestroyItem(ItemId "flasks", "poured out") ] do
                  Expect.equal
                      (dropped "" said "Bram watches the exchange." [ moved; pays mira gold ])
                      [ pays mira gold ]
                      said
          }

          test "any sign of a payment lets the gold go" {
              let stays earlier said beat ops = Expect.isEmpty (dropped earlier said beat ops) $"{said} | {beat}"
              let paid = [ gives; pays mira 3 ]
              stays "" "Mira gives Old Tam 3 bandages and 3 gold." "" paid
              stays "" "Mira pays Old Tam for 3 bandages." "" paid
              stays "" "Mira asks Old Tam for 3 bandages." "" paid
              stays "" three "Tam counts the coins." paid
              stays "" three "He rows them over in exchange." paid
              stays "Tam says: That will be three gold for the boat." three "" paid
              stays "A silver for the crossing, says the ferryman." three "" paid
              stays "" three "Tam says: Three crowns for the boat." paid
              stays "" "Mira gives Old Tam two of her bandages and settles up." "" [ gives; pays mira 2 ]
              stays "" "Mira hands the two guards bandages and walks through." "" [ gives; pays mira 2 ]
              stays "" "The two of us hand him bandages and go." "" [ gives; pays mira 2 ]
              stays "" "Mira lays down 3 bandages and steps aboard." "" [ pays mira 3 ]

              stays
                  ""
                  "Mira lays down 3 bandages and steps aboard."
                  ""
                  [ gives; pays mira 3; MoveParty(LocationId "cave") ]

              stays "" three "" [ gives; pays mira 4 ]
              stays "" three "" [ gives; pays bram 3 ]
              stays "" "Yes, three please." "" [ pays mira 3 ]
              stays "" "Supper for three, and she puts the bandages away." "" [ pays mira 3 ]
          }

          test "one payment for one pile, and the other stands" {
              let left, gone = CountAsGold.drop world "" three "" [ gives; pays mira 3; pays mira 3 ]
              Expect.equal gone [ pays mira 3 ] "one is the number"
              Expect.equal left [ gives; pays mira 3 ] "the other may be a payment"
          }

          test "nor where somebody gets gold, or a hero gets a thing for it" {
              let lamp who =
                  CreateItem
                      { Name = "Lamp"
                        Description = ""
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination who
                        Quantity = 1 }

              for other in
                  [ Heal(bram, "she sees to him", Light); ChangeGold(tam, 3); ChangeGold(bram, 3); lamp "mira" ] do
                  Expect.isEmpty (dropped "" three "" [ gives; pays mira 3; other ]) $"{other}"

              Expect.equal
                  (dropped "" three "" [ gives; pays mira 3; lamp "here" ])
                  [ pays mira 3 ]
                  "one that lies there is not hers"
          }

          test "nor the sum of a promise" {
              let promised =
                  Evolve.fold
                      world
                      [ PromiseMade
                            { Id = PromiseId "tam-1"
                              From = tam
                              Amount = 3
                              Item = None
                              For = "the boat"
                              Made = world.Clock
                              Open = true } ]

              Expect.isEmpty (snd (CountAsGold.drop promised "" three "" [ gives; pays mira 3 ])) "so much is owed"
          } ]
