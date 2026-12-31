/// A blow with a weapon that nobody here has is refused, and is no other blow (docs/design/no-such-weapon.md).
module RPGGen.Core.Tests.NoSuchWeaponTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private id = CharacterId
let private wolfId = id "wolf"

let private blow name intent : PlannedAction =
    { Actor = id name
      Intent = intent
      Kind = Attack(wolfId, None) }

let private refusals (current: World) page words orders =
    NoSuchWeapon.refuse current page words orders |> snd |> List.map snd

/// Mira's blow alone, with an intent that names what the words name.
let private mira current words = refusals current "" words [ blow "mira" words ]

let private give kind name holder (current: World) =
    let item =
        { (world.Items.Values |> Seq.find _.Kind.IsWeapon) with
            Id = ItemId "given"
            Name = name
            Kind = kind
            Holder = holder }

    { current with
        Items = current.Items.Add(item.Id, item) }

[<Tests>]
let tests =
    testList
        "a weapon that nobody here has"
        [ test "the blow is refused, with what she has" {
              for words, name in
                  [ "Mira shoots at the wolf with a sling", "sling"
                    "Mira shoots the wolf with her bow.", "bow"
                    "I draw my old longbow and shoot the wolf", "longbow"
                    "Mira fires her light crossbow at the wolf", "light crossbow"
                    "Mira swings a battleaxe at the wolf", "battleaxe"
                    "I take aim and shoot it with a sling", "sling"
                    "Mira strikes with an axe", "axe" ] do
                  Expect.equal (mira world words) [ $"Mira has no {name}, only a shortsword" ] words

              let orders, _ =
                  NoSuchWeapon.refuse
                      world
                      ""
                      "Mira shoots the wolf with a sling"
                      [ blow "mira" "Mira aims her sling at the wolf" ]

              Expect.equal (orders |> List.map _.Kind) [ Impossible "Mira has no sling, only a shortsword" ] "no punch"
          }

          test "her own weapon under another name, a thing at hand and a doubtful line are played" {
              for words in
                  [ "Mira strikes the wolf with her blade"
                    "Mira strikes the wolf with her sword"
                    "Mira stabs the wolf with her longsword"
                    "I stab the wolf with my shortsword before he can draw his dagger"
                    "The bandit raises his club, I stab him first"
                    "I tackle the man with the whip"
                    "I run up to the one with a bow and stab him"
                    "I pull a spear off the wall and stab him with the spear"
                    "I disarm him and hit him with his own mace"
                    "I draw a dagger from the bandit's belt and stab him"
                    "I hit him with my sword, then with my dagger"
                    "I stab him with my shortsword then throw a dagger at the other"
                    "I hit him with a whip-fast jab"
                    "I hit the wolf with my spiritual spear"
                    "I kick him like I'm swinging a club"
                    "I wish I could shoot him with a bow but I just stab him"
                    "I hit him with a makeshift club"
                    "With a mocking bow, I stab him"
                    "Mira hits the wolf with a chair"
                    "Mira smashes a bottle on the wolf's head"
                    "Mira slings a stone at the wolf"
                    "Mira snatches up a spear and runs the wolf through with the spear"
                    "Mira takes a spear from the rack and stabs the wolf with the spear"
                    "Bram lends Mira a mace and she hits the wolf with the mace"
                    "Mira breaks off a branch and hits the wolf with it like a club"
                    "Mira has no use for a bow and punches the wolf"
                    "Mira doesn't bother with a sling, she kicks the wolf"
                    "\"Use a sling!\" Bram shouts. Mira punches the wolf"
                    "Mira punches the wolf" ] do
                  Expect.isEmpty (mira world words) words
          }

          test "a weapon that is here is played as before, whoever has it" {
              let words = "Mira shoots the wolf with a sling"
              let sling = Weapon "sling"
              let here = world.PartyLocation

              for told, current in
                  [ "Bram's", give sling "Sling" (HeldBy(id "bram")) world
                    "on the ground", give sling "Sling" (InLocation here) world
                    "by another name", give sling "Whisper" (HeldBy(id "mira")) world
                    "told of", give Gear "A shepherd's sling" (InLocation here) world ] do
                  Expect.isEmpty (mira current words) told

              let dagger = give (Weapon "dagger") "Dagger" (HeldBy(id "mira")) { world with Items = Map.empty }
              Expect.isEmpty (mira dagger "I stab the wolf with my sword") "a dagger is a small sword"
              let axe = "Mira swings an axe at the wolf"
              Expect.isNonEmpty (refusals world "The wolf growls." axe [ blow "mira" axe ]) "no axe"

              for told in [ "A hatchet stands in the stump."; "The walls are hung with weapons." ] do
                  Expect.isEmpty (refusals world told axe [ blow "mira" axe ]) told

              Expect.isEmpty (refusals world "A sling hangs by the door." words [ blow "mira" words ]) "the last page"
              Expect.isNonEmpty (refusals world "She keeps her word." words [ blow "mira" words ]) "no sling there"
          }

          test "each hero answers for their own weapon" {
              let words = "Bram hits the wolf with his longsword while Mira shoots it with a sling"

              let orders, told =
                  NoSuchWeapon.refuse
                      world
                      ""
                      words
                      [ blow "bram" "Bram strikes with his longsword"; blow "mira" "Mira shoots her sling" ]

              Expect.equal (orders |> List.map _.Kind.IsImpossible) [ false; true ] "Mira's alone"
              Expect.hasLength told 1 "one sentence"

              let drawn = "Bram swings his longsword at the wolf while Mira draws her bow"
              Expect.isEmpty (refusals world "" drawn [ blow "bram" "Bram strikes the wolf" ]) "not for Mira's bow"

              let punch = [ blow "bram" "Bram shoots a sling"; blow "mira" "Mira punches the wolf" ]
              let line = "Bram shoots the wolf with his sling while Mira hits it"
              let orders, _ = NoSuchWeapon.refuse world "" line punch
              Expect.equal (orders |> List.map _.Kind.IsImpossible) [ true; false ] "Bram's alone"
          }

          test "a foe's order and any act that is no blow are left as they are" {
              let words = "Mira shoots the wolf with a sling"

              let others =
                  [ { blow "wolf" words with
                        Kind = Attack(id "mira", None) }
                    { blow "mira" words with
                        Kind = NoRoll "waits" } ]

              Expect.equal (NoSuchWeapon.refuse world "" words others) (others, []) ""
          }

          test "the reply says what she has not, that nothing was played, and asks" {
              Expect.equal
                  (NoSuchWeapon.reply world [ id "mira", "Mira has no sling, only a shortsword" ])
                  "Mira has no sling, only a shortsword. Nothing in your words is played yet. What does Mira do?"
                  ""
          } ]
