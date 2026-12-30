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

let private hurtTo hp = Damaged(bramId, 39, Slashing, "a fall", { Current = hp; Max = 40; Temp = 0 })

let private gone id = [ ItemDestroyed(id, Potions.pouredReason) ]

[<Tests>]
let tests =
    testList
        "a poured potion is used up (#530)"
        [ test "the potion named by the Heal's reason goes, once" {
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
          }

          test "the answer's DestroyItem of a potion takes one of a stack (#582)" {
              let three = Evolve.fold one [ QuantitySet(plain, 3); hurtTo 1 ]
              let reason = "Mira gives Bram a healing potion"

              for ops in
                  [ [ Heal(bramId, reason, Light); DestroyItem(plain, "poured into Bram") ]
                    [ DestroyItem(plain, "poured into Bram"); Heal(bramId, reason, Light) ] ] do
                  let after, events = apply three ops
                  let left = Evolve.fold after (used events three after [ bramId, reason ])
                  Expect.equal left.Items[plain].Quantity 2 "one of three"
                  Expect.isFalse (left.Items[plain].Tags.Contains "destroyed") "the others are left"

              let smashed = apply three [ DestroyItem(plain, "all three smashed") ] |> fst
              Expect.isTrue (smashed.Items[plain].Tags.Contains "destroyed") "the whole stack when the reason says so"
          }

          test "a potion heals by its own dice, not by the size in the answer (#582)" {
              let healed holder size reason =
                  let hurt = Evolve.fold holder [ hurtTo 1 ]
                  (apply hurt [ Heal(bramId, reason, size) ] |> fst |> bram').Hp.Current - 1

              let onlyGreater = apply world [ potionOf "Potion of Greater Healing" "mira" ] |> fst
              // Every die shows 4: 2d4 + 2 is 10, and 4d4 + 4 is 20.
              Expect.equal (healed onlyGreater Light "Mira gives him her healing potion") 20 "the Greater one"
              Expect.equal (healed one Full "Mira gives him her healing potion") 10 "a plain one is no full cure"

              Expect.equal
                  (healed both Greater "Mira gives him a healing potion")
                  20
                  "of two sizes, the answer says which"

              Expect.equal (healed one Full "a potion of superior healing") 39 "a stronger one is none of theirs"
              Expect.equal (healed world Greater "a healing potion") 20 "no hero holds one: as the answer says"
              Expect.equal (healed one Greater "the priest's prayer") 20 "not by a potion"
          } ]
