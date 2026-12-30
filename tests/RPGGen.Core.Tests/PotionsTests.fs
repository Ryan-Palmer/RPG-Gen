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

          test "a potion in the drinker's own bag goes too, and not another hero's (#582)" {
              let bag = ItemId "satchel"

              let bagged =
                  (apply both [ potionOf "Satchel" "mira" ] |> fst, [ ItemTransferred(plain, InContainer bag) ])
                  ||> Evolve.fold

              let bothPlain =
                  { bagged with
                      Items =
                          bagged.Items.Add(
                              greater,
                              { bagged.Items[greater] with
                                  Name = "Potion of Healing" }
                          ) }

              Expect.equal (used [] bothPlain bothPlain [ miraId, "Mira drinks a healing potion" ]) (gone plain) "hers"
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

          test "a potion heals by its own dice, whichever op the answer writes first (#582)" {
              let hurt = Damaged(bramId, 39, Slashing, "a fall", { Current = 1; Max = 40; Temp = 0 })

              // Every die shows 4: 2d4 + 2 is 10, 4d4 + 4 is 20, and a full cure is 39.
              let healed holder ops = (apply (Evolve.fold holder [ hurt ]) ops |> fst |> bram').Hp.Current - 1

              let heal reason size = Heal(bramId, reason, size)
              let mine = "Mira gives him her healing potion"
              let two = [ potionOf "Potion of Healing" "bram"; potionOf "Potion of Greater Healing" "mira" ]
              let hers = apply world two |> fst
              let onlyGreater = apply world [ potionOf "Potion of Greater Healing" "mira" ] |> fst

              for holder, id, answered, expected in
                  [ one, plain, Full, 10
                    onlyGreater, greater, Light, 20
                    onlyGreater, greater, Full, 20
                    hers, greater, Greater, 20 ] do
                  let ops = [ DestroyItem(id, "drunk"); heal mine answered ]
                  Expect.equal (healed holder ops) expected $"{id} used up first, {answered}"
                  Expect.equal (healed holder (List.rev ops)) expected $"{id} used up after, {answered}"

              Expect.equal (healed one [ heal mine Full ]) 10 "with no op for the potion"

              Expect.equal
                  (healed hers [ DestroyItem(greater, "drunk"); heal mine Full ])
                  20
                  "of two, the one that went"

              Expect.equal
                  (healed hers [ TransferItem(greater, Destination "bram"); heal mine Full ])
                  20
                  "of two, the one handed to him"

              Expect.equal (healed one [ heal "the priest gives him a greater healing potion" Greater ]) 20 "not hers"
              Expect.equal (healed one [ heal "a potion of superior healing" Full ]) 39 "a stronger one"
              Expect.equal (healed world [ heal "a healing potion" Full ]) 39 "no hero holds one"
              Expect.equal (healed one [ heal "the priest's prayer" Full ]) 39 "not by a potion"

              // A potion that the answer brings to the party counts too: from a friend's hand, or out of a chest.
              let give id who = TransferItem(id, Destination who)

              let tams =
                  apply world [ potionOf "Potion of Healing" "bram"; potionOf "Potion of Greater Healing" "old-tam" ]
                  |> fst

              let tamsPlain =
                  apply world [ potionOf "Potion of Greater Healing" "bram"; potionOf "Potion of Healing" "old-tam" ]
                  |> fst

              let short = "a healing potion"

              for holder, id, size, expected in [ tams, greater, Greater, 20; tamsPlain, plain, Light, 10 ] do
                  let drunk = DestroyItem(id, "drunk")

                  for name, ops in
                      [ "given", [ give id "bram"; heal short size ]
                        "given to Mira", [ give id "mira"; heal short size ]
                        "given, then drunk", [ give id "bram"; heal short size; drunk ]
                        "given and drunk first", [ give id "bram"; drunk; heal short size ]
                        "drunk where it was", [ drunk; heal short size ]
                        "given, called a full cure", [ give id "bram"; heal short Full ]
                        "drunk where it was, called a full cure", [ drunk; heal short Full ] ] do
                      Expect.equal (healed holder ops) expected $"{size}: {name}"

              Expect.equal
                  (healed tams [ give greater "mira"; heal short Light ])
                  10
                  "his own, while Mira takes the other"

              let crimson = apply one [ potionOf "Crimson Potion" "bram" ] |> fst
              Expect.equal (healed crimson [ heal "Bram drinks the crimson potion" Full ]) 39 "another potion of theirs"
          } ]
