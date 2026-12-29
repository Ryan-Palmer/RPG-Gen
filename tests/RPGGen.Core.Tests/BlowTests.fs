/// A `Damage` that is somebody's blow is refused with no fight on (#578, Blow.fs).
module RPGGen.Core.Tests.BlowTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"

/// A bandit (scimitar, light crossbow) stands by the party.
let private beside, _ = apply world [ npc "Bandit" (Some "bandit") ]

let private hurt (world: World) reason damageType =
    Decide.decide (ctx [ 5 ]) world (Damage(miraId, reason, Deadly, damageType))

let private refused world reason damageType =
    match hurt world reason damageType with
    | Error [ told: string ] -> Expect.stringContains told "Leave this Damage out and write the Beat again" reason
    | other -> failtestf "%s: %A" reason other

[<Tests>]
let tests =
    testList
        "a blow is no hazard (#578)"
        [ test "a blow by somebody there is refused, and the refusal says who is not hurt" {
              for reason, damageType in
                  [ "the bandit's scimitar strike", Slashing
                    "crossbow bolt", Piercing
                    "Bandit's attack", Slashing
                    "scimitar slash", Slashing
                    "the bandit's punch", Bludgeoning ] do
                  refused beside reason damageType

              match hurt beside "scimitar slash" Slashing with
              | Error [ told ] -> Expect.stringContains told "misses Mira" "who is not hurt"
              | other -> failtestf "%A" other
          }

          test "part of a longer name owns the blow" {
              let beside, _ = apply world [ npc "Leader of The Black Sledge" (Some "bandit-captain") ]
              refused beside "Leader's strike" Slashing
              // As the Resolver has typed it.
              refused beside "Leader's strike" Necrotic
          }

          test "what hurts by itself still hurts, whoever set it or caused it" {
              for reason, damageType in
                  [ "the bandit's crossbow trap", Piercing
                    "a dart trap", Piercing
                    "a spear trap springs from the wall", Piercing
                    "fell onto the bandit's spear", Piercing
                    "fell after the bandit's shove", Bludgeoning
                    "slipped as the bandit's grip gave way", Bludgeoning
                    "the bandit's snare swings a log", Bludgeoning
                    "a scything blade mechanism", Slashing
                    "the bandit's oil fire", Fire
                    "burning wagon", Fire
                    "the bite of the freezing wind", Cold
                    "slam against the hull", Bludgeoning
                    "the rockslide the bandit started", Bludgeoning
                    "broken glass from the bandit's window", Slashing
                    "stepped on a caltrop", Piercing
                    "a crossbow rigged to the door", Piercing
                    "slipped under the bandit's blow", Bludgeoning ] do
                  Expect.isOk (hurt beside reason damageType) reason
          }

          test "a weapon's word that is also a hazard's is a blow only beside a name" {
              for block, reason, damageType in
                  [ "priest-acolyte", "the brazier's flame", Fire
                    "priest-acolyte", "a burst of flame from the oven", Fire ] do
                  let beside, _ = apply world [ npc "Oren" (Some block) ]
                  Expect.isOk (hurt beside reason damageType) reason

              let beside, _ = apply world [ npc "Oren" (Some "priest-acolyte") ]
              refused beside "Oren's attack with radiant flame" Radiant
              refused beside "mace" Bludgeoning
          }

          test "nobody there, or nobody who can act: nothing is refused" {
              Expect.isOk (hurt world "scimitar strike" Slashing) "no bandit"

              let asleep = Evolve.fold beside [ ConditionAdded(CharacterId "bandit", Unconscious, None) ]

              Expect.isOk (hurt asleep "scimitar strike" Slashing) "asleep"
          }

          test "a round page plays its own blows, and is not asked" {
              let round = { ctx [ 5 ] with RoundPage = true }

              Expect.isOk (Decide.decide round beside (Damage(miraId, "scimitar strike", Deadly, Slashing))) "a round"
          } ]
