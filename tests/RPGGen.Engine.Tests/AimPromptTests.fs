/// What a foe wants, as the model is asked and the page is told (#399, docs/design/foe-aims.md).
module RPGGen.Engine.Tests.AimPromptTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private world =
    let opened =
        match Setup.opening Samples.compass with
        | Ok events -> Evolve.fold Evolve.empty events
        | Error errors -> failwithf "%A" errors

    let context: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let made name concept =
        CreateCharacter
            { Name = name
              Pronouns = None
              Concept = concept
              Visual = concept
              Description = concept
              StatBlock = Some "bandit"
              Attitude = Hostile
              Place = Place "here"
              Carrying = [] }

    let built, _, _ =
        Decide.applyOps context opened [ made "Rask" "a wrecker's lookout"; made "Odo" "a wrecker's boy" ]

    built

let private rask, private odo = CharacterId "rask", CharacterId "odo"
let private foes = [ world.Characters[rask]; world.Characters[odo] ]

[<Tests>]
let tests =
    testList
        "what a foe wants, in words (#399)"
        [ test "code tells the aim of each group in one sentence" {
              Expect.equal
                  (AimPrompts.told world [ rask, FoeAim.Rob; odo, FoeAim.Rob ])
                  "Rask and Odo want the party's money."
                  "both"

              Expect.equal
                  (AimPrompts.told world [ rask, FoeAim.Feed; odo, FoeAim.Kill ])
                  "Rask hunts for food. Odo wants the party dead."
                  "each"

              Expect.equal (AimPrompts.told world []) "" "nobody is left"
          }

          test "a foe's note offers only what code keeps" {
              let note = AimPrompts.lineNote world world.Characters[rask]
              Expect.stringContains (note FoeAim.DriveOff) "nobody will follow" "the party may go"
              Expect.stringContains (note FoeAim.Rob) "no bargain" "nothing can be handed over in a round"
              Expect.isFalse ((note FoeAim.Kill).Contains "nobody will follow") "no way out"
          }

          test "a line is cut to its first whole sentences of 14 words, or has none" {
              let says text = (Replies.shortened AimPrompts.mostWords { Who = ReplierId "rask"; Says = text }).Says

              Expect.equal (says "Your purse. Now!") "Your purse. Now!" "short"

              Expect.equal
                  (says "Your purse is mine! I have waited in this cold sand since the bell rang for you.")
                  "Your purse is mine!"
                  "the first sentence"

              Expect.equal (says "I have waited in this cold wet sand since the bell rang and I want it.") "" "too long"
          } ]
