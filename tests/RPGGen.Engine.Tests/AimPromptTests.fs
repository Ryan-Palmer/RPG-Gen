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
        [ test "the question names every foe of the kind, the place and the page, and letters the list as it is ordered" {
              let aims = [ FoeAim.Rob; FoeAim.DriveOff ]
              let asked = AimPrompts.question world foes (Some "the lamp oil") "The tide was out." aims
              let turned = AimPrompts.question world foes None "The tide was out." (List.rev aims)

              for words in
                  [ "The tide was out."
                    "- Rask: a wrecker's lookout"
                    "- Odo: a wrecker's boy"
                    "the lamp oil"
                    "- A: the party's money"
                    "Answer with one letter: A or B." ] do
                  Expect.stringContains asked words words

              Expect.stringContains turned "- B: the party's money" "the other way round"
              Expect.isFalse (turned.Contains "What they want in the story") "nothing known"
          }

          test "code tells the aim of each group in one sentence" {
              Expect.equal
                  (AimPrompts.told world [ rask, FoeAim.Rob; odo, FoeAim.Rob ])
                  "Rask and Odo want the party's money."
                  "both"

              Expect.equal
                  (AimPrompts.told world [ rask, FoeAim.Feed; odo, FoeAim.DriveOff ])
                  "Rask hungers for the living. Odo wants the party stopped or gone."
                  "each"

              Expect.equal
                  (AimPrompts.told world [ rask, FoeAim.DriveOff ])
                  "Rask wants the party stopped or gone."
                  "a watchman too"

              Expect.equal (AimPrompts.told world []) "" "nobody is left"
          }

          test "a foe's note offers only what code keeps" {
              let note aim = AimPrompts.lineNote world world.Characters[rask] aim None None
              Expect.stringContains (note FoeAim.DriveOff) "nobody will follow" "the party may go"
              Expect.stringContains (note FoeAim.Rob) "no bargain" "nothing can be handed over in a round"
              Expect.isFalse ((note FoeAim.Feed).Contains "nobody will follow") "no way out"

              let last how = AimPrompts.lineNote world world.Characters[rask] FoeAim.DriveOff how None

              Expect.stringContains (last (Some LeftHow.Yielded)) "gives up in this round" "its last words"
              Expect.stringContains (last (Some LeftHow.Fled)) "runs from the fight" "as it runs"
              Expect.isFalse ((last (Some LeftHow.Fled)).Contains "nobody will follow") "the party need not go"
          }

          test "a line is cut to its first whole sentences of 14 words; one sentence may have 24" {
              let says text =
                  (Replies.shortened
                      AimPrompts.mostWords
                      AimPrompts.longestSentence
                      { Who = ReplierId "rask"; Says = text })
                      .Says

              Expect.equal (says "Your purse. Now!") "Your purse. Now!" "short"

              Expect.equal
                  (says "Your purse is mine! I have waited in this cold sand since the bell rang for you.")
                  "Your purse is mine!"
                  "the first sentence"

              let whole = "I have waited in this cold wet sand since the bell rang and I want it."
              Expect.equal (says whole) whole "one sentence a little over"

              Expect.equal (says (String.replicate 25 "gold " + "is mine.")) "" "far too long"
          } ]
