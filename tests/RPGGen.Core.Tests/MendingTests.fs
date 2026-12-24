/// One sentence of a round page told again (#400, docs/design/round-pages.md section 6).
module RPGGen.Core.Tests.MendingTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private bramId = CharacterId "bram"
let private miraId = CharacterId "mira"
let private wolfId = CharacterId "wolf"

let private d20 face =
    { Faces = [ face ]
      Kept = face
      Modifier = 0
      Total = face
      Advantage = Normal }

let private fight =
    let combatant id side =
        { Id = id
          Side = side
          Initiative = 10
          Zone = None }

    { Round = 1
      Order = [ combatant miraId PartySide; combatant bramId PartySide; combatant wolfId FoeSide ]
      Timers = []
      StartedOnPage = 1
      Fled = None
      Edges = None }

/// Mira only looks about; Bram strikes the wolf, and these events come of it.
let private roundOf (events: Event list) : Mending.Round =
    { Before = world
      After = Evolve.fold world events
      Fight = fight
      Rolls =
        [ Checked(miraId, SkillCheck Perception, 10, d20 4, false)
          Attacked(bramId, wolfId, "Longsword", d20 15, 13, true, false, 5) ]
      Actions = []
      Events = events }

let private wound = Damaged(wolfId, 1, Slashing, "Longsword", world.Characters[wolfId].Hp)
let private quiet = roundOf []

let private faultIn round page =
    Expect.wantOk (Expect.wantSome (Mending.fault round page) "a blow") "a sentence to swap"

let private swapped round page fresh =
    Mending.swap
        round
        [ "Mira tries this and fails, so it does not come about: Mira looks about." ]
        page
        (faultIn round page)
        fresh

[<Tests>]
let mending =
    testList
        "a sentence told again (#400)"
        [ test "only the sentence with the blow is replaced" {
              let page = "Rain fell on the ledge.\n\nMira swung her dagger wide. Bram's longsword struck the wolf."

              Expect.equal (faultIn quiet page).Sentence "Mira swung her dagger wide." "the sentence"

              Expect.equal
                  (swapped quiet page " Mira searched the dark and saw nothing. ")
                  (Ok
                      "Rain fell on the ledge.\n\nMira searched the dark and saw nothing. Bram's longsword struck the wolf.")
                  "every other letter stands"
          }

          test "a page with no such blow has no fault" {
              Expect.isNone (Mending.fault quiet "Mira searched the dark. Bram's longsword struck the wolf.") "true"
          }

          test "a sentence told twice, or by somebody, stays" {
              let refusal page = Mending.fault quiet page

              Expect.equal
                  (refusal "Mira swung her dagger. The rain fell. Mira swung her dagger.")
                  (Some(Error Mending.NotOnce))
                  "twice"

              for spoken in
                  [ "\"Look! Mira swung her dagger. Well done!\" Bram said."
                    "“Look! Mira swung her dagger. Well done!” Bram said."
                    "Mira swung her dagger, shouting \"Back!\" at the wolf." ] do
                  Expect.equal (refusal spoken) (Some(Error Mending.Spoken)) spoken
          }

          test "the next blow is taken when the first cannot be" {
              let page = "\"Mira swung her dagger!\" Bram cried. Mira stabbed at the dark."
              Expect.equal (faultIn quiet page).Sentence "Mira stabbed at the dark." "the second"
          }

          test "what is not one plain sentence is refused" {
              let page = "Mira swung her dagger wide. The rain fell."

              for fresh in
                  [ ""; "Mira looked about"; "Mira looked about. She saw nothing."; "Mira looked.\n\nNothing." ] do
                  Expect.equal (swapped quiet page fresh) (Error Mending.NotOneSentence) fresh

              Expect.equal (swapped quiet page "\"Nothing,\" said Mira.") (Error Mending.Spoken) "speech"
          }

          test "code's own line, or another such blow, is refused" {
              let page = "Mira swung her dagger wide. The rain fell."

              Expect.equal
                  (swapped quiet page "Mira tries this and fails, so it does not come about: Mira looks about.")
                  (Error Mending.CodesWords)
                  "code's"

              Expect.equal
                  (swapped quiet page "Mira's dagger found only empty air.")
                  (Error Mending.StillTold)
                  "still a blow"
          }

          test "a true blow in the sentence must still be told" {
              let page = "Mira swung her dagger wide, and Bram struck the wolf with his longsword."

              Expect.equal
                  (swapped quiet page "Mira searched the dark in vain.")
                  (Error(Mending.Loses "a blow"))
                  "Bram's blow is gone"

              Expect.isOk
                  (swapped quiet page "Mira searched the dark in vain, and Bram struck the wolf with his longsword.")
                  "it is kept"
          }

          test "a wound in the sentence must still be told, of the one it names" {
              let hurt = roundOf [ wound ]
              let page = "Mira swung her dagger wide while the Wolf bled into the mud."

              for fresh in [ "Mira searched the dark."; "Mira searched the bloody mud." ] do
                  Expect.equal (swapped hurt page fresh) (Error(Mending.Loses "a wound")) fresh

              Expect.isOk (swapped hurt page "Mira searched the dark while the Wolf bled into the mud.") "it is kept"
          }

          test "a death in the sentence must still be told" {
              let died = roundOf [ wound; LifeChanged(wolfId, Dead) ]
              let page = "Mira swung her dagger wide as the Wolf fell dead."

              Expect.equal
                  (swapped died page "Mira searched the dark.")
                  (Error(Mending.Loses "who fell, died, gave up or ran"))
                  "the death is gone"

              Expect.isOk (swapped died page "Mira searched the dark as the Wolf fell dead.") "it is kept"
          } ]
