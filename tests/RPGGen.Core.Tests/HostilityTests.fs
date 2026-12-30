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

/// Old Tam is the arc's own; Mira sneaks, so the page is not calm.
let private withArc =
    Evolve.evolve
        world
        (ArcDrafted(
            Expect.wantOk (StoryArc.ofSpine world (LocationId "cliff-foot") 0 ArcTests.spine) "the spine passes"
        ))

let private sneaks = [ act (Check("sneaks up", SkillCheck Stealth, Medium, Normal, None)) ]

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

          test "the arc's own person whom an op turns on the party is asked about on any page (#591)" {
              let asked world actions op = Hostility.asked world actions op |> Option.map fst
              let tam = hostile "Old Tam"
              Expect.equal (asked withArc sneaks tam) (Some "Old Tam") "a Stealth check does not stop the question"

              Expect.equal
                  (Hostility.asked withArc sneaks tam |> Option.map snd)
                  (Some withArc.Characters[CharacterId "old-tam"].Concept)
                  "as the story knows him, not as the op does"

              Expect.isNone (asked withArc sneaks (npc "Old Tam" None)) "nobody asks when he is no enemy"
              Expect.isNone (asked withArc sneaks (hostile "Harbour Thug")) "a stranger only on a calm page"

              Expect.equal
                  (asked withArc [ act (NoRoll "talking") ] (hostile "Harbour Thug"))
                  (Some "Harbour Thug")
                  "calm"

              let foe = Evolve.evolve withArc (AttitudeChanged(CharacterId "old-tam", Hostile))
              Expect.isNone (asked foe sneaks tam) "an enemy already"

              Expect.isNone
                  (asked withArc [ act (Attack(CharacterId "old-tam", None)) ] tam)
                  "a member attacks him: he may well fight"
          }

          test "a hero who is awake is not described as unconscious (#591)" {
              let mira = CharacterId "mira"
              let says world text = Awake.contradicts world mira text

              for text in
                  [ "unconscious and battered"
                    "Mira lies unconscious in the mud."
                    "Dead"
                    "Bruised, and now unconscious"
                    "Slumped and unconscious amidst the rubble" ] do
                  Expect.isTrue (says world text) text

              for text in
                  [ "no longer unconscious, but shivering"
                    "standing over the unconscious Bram"
                    "dead tired and soaked"
                    "half-dead with cold"
                    "nearly unconscious with cold"
                    "lying motionless under the hedge"
                    "holding two dead rats by their tails"
                    "cradling Bram's lifeless body"
                    "left for dead, now on her feet"
                    "swears her brothers are dead"
                    "tall, with lifeless grey eyes"
                    "her left arm hangs lifeless"
                    "was unconscious, now sitting up"
                    "unconscious no more"
                    "kneeling by Bram, who is unconscious"
                    "awake after lying unconscious all night"
                    "bleeding from a cut on her arm" ] do
                  Expect.isFalse (says world text) text

              let down = Evolve.evolve world (LifeChanged(mira, Down))
              Expect.isFalse (says down "unconscious") "the log has her down"

              let asleep = Evolve.evolve world (ConditionAdded(mira, Unconscious, Some world.Clock))
              Expect.isFalse (says asleep "unconscious") "a spell has her asleep"

              Expect.isFalse
                  (Awake.contradicts world (CharacterId "old-tam") "unconscious")
                  "nobody else: the log may not hold it"

              let stale =
                  Evolve.evolve world (DescriptionUpdated(EntityRef.Character mira, "unconscious and battered"))

              Expect.equal
                  (Ask.opOf stale (Ask.Describe(EntityRef.Character mira, "A scar on her wrist.")))
                  (UpdateDescription(EntityRef.Character mira, "A scar on her wrist."))
                  "a detail told by the DM is kept without the stale note"

              let update text = UpdateDescription(EntityRef.Character mira, text)
              Expect.isEmpty (apply world [ update "unconscious and battered" ] |> snd) "her description stays"
              Expect.isNonEmpty (apply world [ update "soaked to the skin" ] |> snd) "an honest one is kept"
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
