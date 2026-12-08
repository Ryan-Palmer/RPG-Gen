module RPGGen.Core.Tests.ObjectsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private check who input words =
    Objects.check world (world.Characters[CharacterId who]) input words

let private refused who input words =
    Expect.isSome (check who input (Some words)) $"should refuse: {input} [{words}]"

let private allowed who input words =
    Expect.isNone (check who input (Some words)) $"should allow: {input} [{words}]"

[<Tests>]
let objects =
    testList
        "objects"
        [ test "the player gives the actor something nobody has" {
              refused "mira" "Mira uses her healing potion on Bram." "healing potion"
              refused "bram" "Bram fires his crossbow at the wolf." "crossbow"
              refused "mira" "Mira opens the chest with the master key." "the master key"
              refused "bram" "Bram blows the horn he carries." "the horn he carries"
              refused "bram" "Bram drinks the antidote from his belt pouch." "antidote"
          }

          test "held things, things here and people here pass" {
              allowed "mira" "Mira ties her rope to a rock." "rope"
              allowed "bram" "Bram raises his shield." "shield"
              allowed "bram" "Bram hands his longsword to Mira." "Longsword"
              allowed "mira" "Mira points her sword at the wolf." "sword" // the end of "Shortsword"
              allowed "bram" "Bram drags the wolf by its scruff." "Wolf"
          }

          test "words, not letters: 'she' is not 'shield'; 'crossbow' is not 'longsword'" {
              refused "mira" "Mira rings the bell she is carrying." "the bell she is carrying"
              refused "bram" "Bram aims his crossbow." "crossbow"
          }

          test "everyday supplies, the body and money in the purse are assumed" {
              allowed "bram" "Bram offers a swig from his flask." "flask"
              allowed "mira" "Mira shares her bread." "bread"
              allowed "mira" "Mira runs her hand along the wall." "hand"
              allowed "bram" "Bram pays with his silver." "silver"
          }

          test "no money when the purse is empty" {
              let broke = { world.Characters[CharacterId "bram"] with Gold = 0 }
              Expect.isSome (Objects.check world broke "Bram pays with his silver." (Some "silver")) ""
          }

          test "ammunition needs a weapon that shoots it" {
              refused "bram" "Bram nocks one of his arrows." "arrows"
          }

          test "an object without the actor's mark is what they act on, never refused" {
              allowed "mira" "Mira grabs a floating crate." "a floating crate"
              allowed "mira" "Mira studies the prints in the wet sand." "the prints"
              allowed "mira" "Mira tends a drunk who has gashed his hand." "his hand"
          }

          test "'with' marks the actor's own only before a determiner" {
              allowed "mira" "Mira tries to light a fire with soaked driftwood." "soaked driftwood"
              refused "mira" "Mira opens the door with the hold's master key." "master key"
              refused "mira" "Mira opens the door with the hold's master key." "the hold's master key"
              refused "mira" "Mira cuts the net using her silver dagger." "silver dagger"
          }

          test "an attack with no object words is checked against the weapon the player names" {
              let attack who input =
                  let a =
                      { Actor = CharacterId who
                        Intent = input
                        Kind = Attack(CharacterId "wolf", None) }

                  Objects.checkAction world (world.Characters[CharacterId who]) input a None

              Expect.isSome (attack "bram" "Bram fires his crossbow at the wolf.") "crossbow"
              Expect.isNone (attack "bram" "Bram swings his longsword at the wolf.") "longsword is held"
              Expect.isNone (attack "bram" "Bram attacks the wolf.") "no weapon named"
              Expect.isNone (attack "bram" "Bram grabs a spear from the rack and throws it.") "not his own"
          }

          test "the copy call is skipped when nothing in the text can mark an object as the actor's own" {
              Expect.isFalse (Objects.mayCue "Fenn asks the guard for directions to the fish market.") "no cue"
              Expect.isFalse (Objects.mayCue "Bram flies up to the cave.") "no cue"
              Expect.isTrue (Objects.mayCue "Mira uses her healing potion on Bram.") "her"
              Expect.isTrue (Objects.mayCue "Hilde opens the door with the hold's master key.") "with"
              Expect.isTrue (Objects.mayCue "Pip blows the horn he carries.") "carries"
          }

          test "words the player did not write, empty and null are never refused" {
              allowed "mira" "Mira climbs the cliff." "her leather satchel"
              Expect.isNone (check "mira" "Mira climbs." None) "none"
              allowed "mira" "Mira climbs." ""
              allowed "mira" "Mira climbs." "null"
          } ]
