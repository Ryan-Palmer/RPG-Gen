/// The page and the log have the party at one place (docs/design/page-and-log.md).
module RPGGen.Core.Tests.PageAndLogTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private beach = world.PartyLocation
let private cave = LocationId "ledge-cave"
let private wolf = CharacterId "wolf"
let private foeHere = [ AttitudeChanged(wolf, Hostile); CharacterMoved(wolf, beach) ]
let private cliffs = SkillCheck Athletics

let private storyOf events : Page list =
    [ { NotebookTests.blank with
          Events = setupEvents @ events } ]

let private d20: D20 =
    { Faces = [ 5 ]
      Kept = 5
      Modifier = 0
      Total = 5
      Advantage = Normal }

let private rolled check isWon = [ Checked(world.Party.Head, check, 15, d20, isWon) ]

let private answer beat ops : Resolution =
    { Ops = ops
      Time = Minutes 2
      Beat = beat
      Reply = None
      Summary = ""
      Illustration = { Shot = ""; Mood = "" } }

let private agree events input rolls answer =
    let pages = storyOf events
    PageAndLog.agree pages (Evolve.ofPages pages) input rolls answer

let private goes = "We go to the Ledge Cave."

[<Tests>]
let tests =
    testList
        "the page and the log agree"
        [ test "they go where the beat has them come, though a foe stands here and a roll was lost" {
              let told, name =
                  agree
                      foeHere
                      goes
                      (rolled cliffs false)
                      (answer "They slip on the weed. They finally reach the Ledge Cave, out of breath." [])

              Expect.contains told.Ops (MoveParty cave) "the log goes too"
              Expect.equal name (Some "wordswent") "counted"
          }

          test "they go when nothing is lost and nothing stops them" {
              let told, _ = agree foeHere goes [] (answer "They walk past the wolf, which only watches." [])

              Expect.contains told.Ops (MoveParty cave) "on"
          }

          test "a lost roll, or somebody in the way, keeps them, and the page is told" {
              for rolls, beat in
                  [ rolled cliffs false, "Their hands find no hold on the wet stone."
                    [], "The wolf blocks the path and snarls."
                    rolled cliffs false, "They cannot reach the Ledge Cave in this wind." ] do
                  let told, name = agree foeHere goes rolls (answer beat [])
                  Expect.isEmpty told.Ops beat
                  Expect.stringContains told.Beat "do not get to" beat
                  Expect.equal name (Some "wordsstayed") beat
          }

          test "an answer that moves them, begins a fight, or has no going in the words is let be" {
              for input, ops in
                  [ goes, [ MoveParty cave ]
                    goes, [ StartFight([ wolf ], false, "it springs") ]
                    "We look at the wolf.", [] ] do
                  let given = answer "The tide comes in on the way." ops
                  Expect.equal (agree foeHere input [] given) (given, None) input
          }

          test "whoever is tied up is led along" {
              let told, _ =
                  agree
                      foeHere
                      "Mira ties its legs with rope, and we lead them with us back to the Ledge Cave."
                      (rolled (SkillCheck SleightOfHand) false)
                      (answer "It stumbles along between them." [ AddCondition(wolf, Restrained, Some 10) ])

              Expect.contains told.Ops (MoveParty cave) "they go"
          }

          test "a move that nothing on the page tells of is not made" {
              let untold = answer "Mira lashes the boat to the post, and the rope holds." [ MoveParty cave ]
              let told, name = agree [] "Mira makes the boat fast." [] untold
              Expect.isEmpty told.Ops "they are still here"
              Expect.equal name (Some "untoldmove") "counted"

              for input, beat in
                  [ "Mira makes the boat fast.", "Then they climb on in the rain."
                    "Mira looks for shelter.", "She finds a dry spot."
                    "Mira looks at the cave.", "It is dry." ] do
                  let given = answer beat [ MoveParty cave ]
                  Expect.equal (agree [] input [] given) (given, None) beat
          }

          test "the player is believed where the last page has them, whatever waits there" {
              let pages words =
                  storyOf [ CharacterMoved(wolf, cave); AttitudeChanged(wolf, Hostile) ]
                  @ [ { NotebookTests.blank with
                          Number = 1
                          Narration = words } ]

              let may words =
                  let pages = pages words
                  AlreadyThere.may pages (Evolve.ofPages pages) cave

              Expect.equal (may "They reached the Ledge Cave at last. It was dark.") (Ok()) "the page has them there"

              for words in
                  [ "They looked up at the Ledge Cave from Cliff Foot."
                    "They could not reach the Ledge Cave."
                    "The wind was cold." ] do
                  Expect.equal (may words) (Error AlreadyThere.NotReached) words
          } ]
