/// The no-magic question's code side (#129, docs/design/no-magic-question.md): what is asked and the verdict.
module RPGGen.Core.Tests.MundaneTests

open Expecto
open RPGGen.Core

let private act kind =
    { Actor = CharacterId "hilde"
      Intent = "x"
      Kind = kind }

let private strength = act (Check("force", AbilityCheck Strength, Hard, Normal, None))

let private odds yes no = Some(Map [ "YES", yes; "NO", no ])

[<Tests>]
let tests =
    testList
        "no-magic question (#129)"
        [ test "asked about ability and skill checks only" {
              let asked = Mundane.asked Evolve.empty "Hilde punches through the rune door."

              Expect.isTrue (asked strength) "an ability check"
              Expect.isTrue (asked (act (Check("pray", SkillCheck Religion, Hard, Normal, None)))) "a skill check"
              Expect.isFalse (asked (act (Check("resist", SavingThrow Constitution, Medium, Normal, None)))) "a save"
              Expect.isFalse (asked (act (NoRoll "walks"))) "NoRoll"
              Expect.isFalse (asked (act (Attack(CharacterId "wolf", None)))) "an attack"
              Expect.isFalse (asked (act (Cast(SpellId "bless", [])))) "a cast"
              Expect.isFalse (asked (act (TakeRest ShortRest))) "a rest"
              Expect.isFalse (asked (act (Impossible "no"))) "already refused"

              Expect.isFalse (asked (act (UseFeature(FeatureId "rage", None)))) "a feature"
          }

          test "not asked when the words cast an SRD spell by name" {
              Expect.isFalse
                  (Mundane.asked Evolve.empty "Hilde casts bless on Pip and herself." strength)
                  "a named cast"

              Expect.isFalse
                  (Mundane.asked Evolve.empty "Fenn casts detect magic on the reliquary." strength)
                  "known or not"

              Expect.isTrue
                  (Mundane.asked Evolve.empty "Bram roars and casts fear into the wolf." strength)
                  "a figure of speech (#144)"

              Expect.isTrue (Mundane.asked Evolve.empty "Fenn opens a portal to the chapel." strength) "no spell named"

              let look intent = { strength with Intent = intent }

              for input, intent in
                  [ "Ysolde and Fenn move toward the edge of the stone steps to peer into the dark water where the vial fell.",
                    "examine the water for magical traces of the vial"
                    "Fenn and Ysolde move cautiously into the Customs House, following the drag marks while keeping a close watch on the shadows.",
                    "to sense any lingering divine or unholy presence"
                    "They cautiously enter the chapel to search the gloom for any signs of the bell.",
                    "scan the area for magical residue or lingering traces of the bell" ] do
                  Expect.isFalse
                      (Mundane.asked Evolve.empty input (look intent))
                      "a plain look that the reading made magical is never refused (#590)"

              for input, intent in
                  [ "Fenn feels for any magic in the water.", "examine the water for magical traces"
                    "Rook opens the lock from across the room by looking at it.", "open the lock by looking at it"
                    "Calla watches last night's murder happen again.",
                    "search the glove for magical traces of the murder"
                    "Fenn looks at the door.", "opens the door with a magical gesture"
                    "Fenn turns the guard to stone.", "search the guard for magical traces" ] do
                  Expect.isTrue (Mundane.asked Evolve.empty input (look intent)) input

              Expect.isTrue (Mundane.asked Evolve.empty "Bram casts his shield aside." strength) "not a spell"
              Expect.isTrue (Mundane.asked Evolve.empty "Pip says \"I cast sleep!\" and runs." strength) "inside quotes"
          }

          test "not asked about an act that may be the cast of a known spell whose name alone offers none (#404)" {
              let world =
                  Evolve.evolve Fixture.world (SpellsSet(CharacterId "mira", Set [ "entangle"; "heroism"; "sleep" ]))

              let check skill difficulty =
                  { act (Check("force", SkillCheck skill, difficulty, Normal, None)) with
                      Actor = CharacterId "mira" }

              let asked input = Mundane.asked world input (check Nature Medium)

              Expect.isFalse (asked "Mira uses Entangle on the goblin.") "she has a spell for it"
              Expect.isTrue (asked "Mira tries to speak with animals.") "not one she knows"
              Expect.isTrue (asked "They sleep until dawn.") "known, and offered by its name"
              Expect.isTrue (asked "Mira says \"Entangle!\" and pulls.") "inside quotes"

              Expect.isTrue
                  (Mundane.asked world "In a burst of heroism Mira leaps the gorge." (check Athletics Hard))
                  "a deed of its own"
          }

          test "refused only when both orders say NO at the threshold" {
              Expect.isTrue (Mundane.needsMagic [ odds 0.1 0.9; odds 0.15 0.85 ]) "both orders NO"
              Expect.isFalse (Mundane.needsMagic [ odds 0.1 0.9; odds 0.3 0.7 ]) "one order below 0.8"
              Expect.isFalse (Mundane.needsMagic [ odds 0.9 0.1; odds 0.9 0.1 ]) "YES"
              Expect.isFalse (Mundane.needsMagic [ odds 0.1 0.9; None ]) "missing odds"
              Expect.isFalse (Mundane.needsMagic [ odds 0.02 0.3; odds 0.02 0.3 ]) "too little mass"
              Expect.isFalse (Mundane.needsMagic []) "no orders"
              Expect.isTrue (Mundane.needsMagic [ odds 0.1 0.5; odds 0.1 0.8 ]) "shares of the offered words"
          }

          test "settle refuses with the reason, or keeps the action" {
              Expect.equal
                  (Mundane.settle "Hilde" strength [ odds 0.05 0.95; odds 0.05 0.95 ]).Kind
                  (Impossible "only magic could do that, and Hilde casts no spell for it")
                  "refused"

              Expect.equal (Mundane.settle "Hilde" strength [ odds 0.5 0.5; odds 0.05 0.95 ]) strength "kept"
          } ]
