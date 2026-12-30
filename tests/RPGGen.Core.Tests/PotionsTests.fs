/// A hero healed by a potion that a hero holds loses that potion, though the answer leaves it whole (#530).
module RPGGen.Core.Tests.PotionsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private potionOf name who =
    CreateItem
        { Name = name
          Description = ""
          Category = ItemCategory.Treasure
          SrdKey = None
          Worth = None
          Destination = Destination who
          Quantity = 1 }

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private plain = ItemId "potion-of-healing"
let private greater = ItemId "potion-of-greater-healing"

/// Mira holds a potion.
let private one = apply world [ potionOf "Potion of Healing" "mira" ] |> fst

let private both = apply one [ potionOf "Potion of Greater Healing" "bram" ] |> fst

let private used events before after heals = Potions.poured before after events heals

let private gone id = [ ItemDestroyed(id, Potions.pouredReason) ]

[<Tests>]
let tests =
    testList
        "a poured potion is used up (#530)"
        [ test "giving a held potion to somebody hurt needs no roll (#588)" {
              let hurt amount =
                  { one with
                      Characters =
                          one.Characters.Change(
                              bramId,
                              Option.map (fun bram ->
                                  { bram with
                                      Hp = { bram.Hp with Current = amount } })
                          ) }

              let settled world who intent check =
                  (Mechanics.settlePotion
                      world
                      "Mira uses her potion on Bram."
                      { Actor = who
                        Intent = intent
                        Kind = Check("care", check, Easy, Normal, None) })
                      .Kind.IsNoRoll

              let pours = "Mira pours a healing potion between Bram's lips"

              for check in [ AbilityCheck Wisdom; SkillCheck Medicine ] do
                  Expect.isTrue (settled (hurt 1) miraId pours check) $"%A{check}"
                  Expect.isFalse (settled one miraId pours check) "he is whole"
                  Expect.isFalse (settled (hurt 1) bramId "Bram gives Mira a potion" check) "he holds none"
                  Expect.isFalse (settled (hurt 1) miraId "Mira binds Bram's wounds" check) "no potion in the act"

              Expect.isFalse
                  (settled (hurt 1) miraId "Mira throws the potion to Bram" (AbilityCheck Dexterity))
                  "a throw"

              for input, gives in
                  [ "Mira tips a draught of healing down Bram's throat.", true
                    "Mira gives Bram the vial.", true
                    "Mira feeds Bram her elixir.", true
                    "Mira holds the flask to Bram's lips.", true
                    "Mira tends Bram with a potion.", true
                    "Mira takes out her potion and gives it to Bram.", true
                    "Mira wastes no time, and pours the potion into Bram.", true
                    "Mira saves Bram with her last potion.", true
                    "Mira saves her last potion and binds Bram's wounds.", false
                    "Mira keeps the potion and gives Bram a bandage.", false
                    "Mira uses a bandage, not the potion, on Bram.", false
                    "Mira doesn't use her potion on Bram, and binds the wound.", false
                    "Mira leaves the potion in her pack and uses a bandage on Bram.", false
                    "Mira looks at her potion, then binds Bram's wounds.", false
                    "Mira pours a vial of holy water over Bram's wound.", false
                    "Mira gives Bram a flask of brandy.", false ] do
                  let act =
                      { Actor = miraId
                        Intent = input
                        Kind = Check("care", SkillCheck Medicine, Easy, Normal, None) }

                  Expect.equal (Mechanics.settlePotion (hurt 1) input act).Kind.IsNoRoll gives input

              let bleeding =
                  { Actor = miraId
                    Intent = "Mira uses a potion to stop Bram's bleeding"
                    Kind = Check("care", SkillCheck Medicine, Easy, Normal, None) }

              Expect.equal
                  (Mechanics.settlePotion (hurt 1) "Mira tries to stop Bram's bleeding." bleeding)
                  bleeding
                  "the player told of no potion"
          }

          test "the potion named by the Heal's reason goes, once" {
              let pour = bramId, "Mira gives Bram a healing potion"
              Expect.equal (used [] one one [ pour ]) (gone plain) "gone"
              Expect.equal (used [] one one [ pour; pour ]) (gone plain) "one potion, one loss"
              Expect.equal (used [] one one [ miraId, "drank a healing potion" ]) (gone plain) "her own"
              let two = Evolve.fold one [ QuantitySet(plain, 2) ]
              Expect.equal (used [] two two [ pour ]) [ QuantitySet(plain, 1) ] "one of two"

              Expect.equal
                  (used [] two two [ pour; miraId, "drank a potion" ])
                  (QuantitySet(plain, 1) :: gone plain)
                  "both, for two heroes"
          }

          test "a potion that the answer used up or handed over is not taken twice, nor another in its place" {
              let pour = bramId, "Mira gives Bram a healing potion"
              let destroyed = [ ItemDestroyed(plain, "poured out") ]
              Expect.isEmpty (used destroyed both (Evolve.fold both destroyed) [ pour ]) "Bram's stays"

              let handed = Evolve.fold both [ ItemTransferred(plain, HeldBy bramId) ]
              Expect.equal (used [] both handed [ pour ]) (gone plain) "the one that was handed over"
          }

          test "which of two: the one the words call greater, else a plain one" {
              Expect.equal (used [] both both [ miraId, "a greater healing potion" ]) (gone greater) "greater"
              Expect.equal (used [] both both [ bramId, "a healing potion" ]) (gone plain) "plain"
          }

          test "nothing goes for a Heal by other means, by another's potion, or where no hero holds one" {
              for reason in
                  [ "Mira cleaned and bound his wound"
                    "healing magic"
                    "Cure Wounds, and the potion is saved"
                    "Old Tam gives him a potion" ] do
                  Expect.isEmpty (used [] one one [ bramId, reason ]) reason

              Expect.isEmpty (used [] world world [ bramId, "a healing potion" ]) "none held"
              let spent = Evolve.fold one [ ItemDestroyed(plain, "smashed") ]
              Expect.isEmpty (used [] spent spent [ bramId, "a healing potion" ]) "gone before the page"
          }

          test "a hero's potion poured into somebody else goes too" {
              let tam = CharacterId "old-tam"

              Expect.equal
                  (used [] one one [ tam, "Mira gives Old Tam her potion" ])
                  (gone plain)
                  "his name is the patient's"
          } ]
