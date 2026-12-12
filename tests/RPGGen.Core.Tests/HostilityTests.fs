module RPGGen.Core.Tests.HostilityTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private act kind =
    { Actor = CharacterId "mira"
      Intent = "Mira acts"
      Kind = kind }

let private hostile name =
    match npc name None with
    | CreateCharacter created -> CreateCharacter { created with Attitude = Hostile }
    | other -> other

let private odds enemy not' = Some(Map [ "ENEMY", enemy; "NOT", not' ])

[<Tests>]
let tests =
    testList
        "hostility"
        [ test "a calm page is talk or ordinary acts, and has at least one action" {
              Expect.isTrue (Hostility.calm [ act (NoRoll "talking") ]) "no roll"

              Expect.isTrue
                  (Hostility.calm [ act (Check("asks", SkillCheck Persuasion, Medium, Normal, None)) ])
                  "social check"

              Expect.isFalse
                  (Hostility.calm [ act (Check("climbs", SkillCheck Athletics, Medium, Normal, None)) ])
                  "risky check"

              Expect.isFalse
                  (Hostility.calm [ act (NoRoll "talking"); act (Attack(CharacterId "wolf", None)) ])
                  "an attack"

              Expect.isFalse (Hostility.calm []) "no actions"
          }

          test "only a character created Hostile is asked about, and only it is calmed down" {
              Expect.isSome (Hostility.createdHostile (hostile "Chapel Keeper")) "hostile"
              Expect.isNone (Hostility.createdHostile (npc "Chapel Keeper" None)) "indifferent"
              Expect.isNone (Hostility.createdHostile (SetFact("bell", "stolen"))) "not a creation"

              match Hostility.calmDown (hostile "Chapel Keeper") with
              | CreateCharacter created -> Expect.equal created.Attitude Indifferent "made Indifferent"
              | other -> failtestf "%A" other

              Expect.equal (Hostility.calmDown (SetFact("bell", "stolen"))) (SetFact("bell", "stolen")) "other ops kept"
          }

          test "NOT must win every order by the threshold; any missing odds keep the character Hostile" {
              Expect.isTrue (Hostility.notEnemy [ odds 0.0 1.0; odds 0.1 0.9 ]) "confident in both orders"
              Expect.isFalse (Hostility.notEnemy [ odds 0.0 1.0; odds 0.4 0.6 ]) "one order unsure"
              Expect.isFalse (Hostility.notEnemy [ odds 0.0 1.0; None ]) "missing odds"
              Expect.isFalse (Hostility.notEnemy [ odds 0.0 0.3; odds 0.0 0.3 ]) "too little mass on the answers"
              Expect.isFalse (Hostility.notEnemy []) "no orders asked"
          } ]
