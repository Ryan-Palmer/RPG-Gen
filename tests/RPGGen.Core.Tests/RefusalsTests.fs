/// Why an act was refused, in plain words (#382).
module RPGGen.Core.Tests.RefusalsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private bramId = CharacterId "bram"
let private miraId = CharacterId "mira"
let private wolfId = CharacterId "wolf"
let private bram = world.Characters[bramId]

[<Tests>]
let refusals =
    testList
        "refusals in plain words (#382)"
        [ test "a blow at nobody near is no failure, however the rules say it" {
              for reason in
                  [ AttackChoice.nobodyReason "Bram strikes the shadow"
                    "there is no such foe here (Old Tam is not hostile)"
                    "the opponent is not here"
                    "no such target"
                    "Bram has no one here to attack"
                    "no Eldritch Blast is cast: there is no such foe here (Old Tam is not hostile)"
                    "there is no ogre here to attack"
                    "no Flurry of Blows is used: no foe is named"
                    "no Magic Missile is cast: Magic Missile needs a target" ] do
                  Expect.equal (Refusals.why bram reason) Refusals.NobodyNear reason
          }

          test "the rules' shorthand becomes a cause a story can tell" {
              let because reason said = Expect.equal (Refusals.why bram reason) (Refusals.Because said) reason

              because "no Second Wind is used: Bram has none left" "Bram has no Second Wind left until they have rested"

              because
                  "no Bless is cast: Bram has no level 1 spell slot left"
                  "Bram has no strength left to cast Bless until they have rested"

              because "Bram cannot cast Fireball yet (a level 3 spell)" "Fireball is still beyond Bram's skill"
              because "Bram has no dagger" "Bram has no dagger"
              because "The dead stay dead." "The dead stay dead"
              because "Bram has no Rage" "Bram has no Rage"

              because
                  "no Rage is used: Bram cannot use Rage now (already in effect, or in heavy armour)"
                  "Bram cannot use Rage now"
          }

          test "a jump, a rest and a hurt that is none are not about gear" {
              let about reason said = Expect.equal (Refusals.why bram reason) (Refusals.AboutSomeone said) reason

              match
                  Jumps.refuseBeyond
                      world
                      "Bram jumps 40 feet across the gap."
                      [ { Actor = bramId
                          Intent = "Bram jumps"
                          Kind = NoRoll "ordinary" } ]
              with
              | [ { Kind = Impossible reason } ] -> about reason "40 feet across is further than Bram can jump"
              | other -> failtest $"not refused: {other}"

              about
                  "the party cannot take another long rest yet: 16 hours must pass after the last one ended (11 hours left)"
                  "they have rested too lately to rest so long again"

              about "no Lay on Hands is used: Mira is not hurt" "Mira is not hurt"
              about "" "it cannot be done here"
          }

          test "a refusal about somebody says nothing of what the hero carries" {
              for reason in
                  [ "Kaelen is not here"
                    "Wolf is already dead"
                    "Bram will not attack Mira, a companion"
                    "only the party acts on the player's word" ] do
                  Expect.isTrue (Refusals.why bram reason).IsAboutSomeone reason
          } ]
