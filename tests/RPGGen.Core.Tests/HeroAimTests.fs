module RPGGen.Core.Tests.HeroAimTests

open Expecto
open RPGGen.Core

let private quest: Quest =
    { Id = QuestId "find-the-bell"
      Title = "The bell"
      Goal = "Find it."
      Notes = []
      Status = QuestStatus.Active }

let private seen = PlayersView.seen [] "" Evolve.empty

[<Tests>]
let tests =
    testList
        "The aim the heroes believe (#469)"
        [ test "is asked for again after a quest starts, an act ends or a secret is earned, and not otherwise" {
              let notebook = Evolve.empty.Notebook

              let earned =
                  { notebook with
                      Secrets =
                          [ { Truth = "The sexton has it."
                              Clues = []
                              EarnedOn = Some 4 } ] }

              Expect.isFalse (HeroAim.changed [ SecondsPassed 6 ] notebook 4) "an ordinary page"
              Expect.isTrue (HeroAim.changed [ QuestStarted quest ] notebook 4) "a quest"
              Expect.isTrue (HeroAim.changed [ ActEnded(1, 4) ] notebook 4) "an act"
              Expect.isTrue (HeroAim.changed [] earned 4) "a secret earned on this page"
              Expect.isFalse (HeroAim.changed [] earned 5) "a secret earned before"
          }

          test "is kept only in the heroes' words and short" {
              Expect.equal
                  (HeroAim.accept seen " We must find the bell, because the town cannot wake without it. ")
                  (Ok "We must find the bell, because the town cannot wake without it.")
                  "kept, trimmed"

              Expect.isError (HeroAim.accept seen "The heroes must find the bell.") "not their words"
              Expect.isError (HeroAim.accept seen ("We must " + String.replicate 200 "x")) "too long"
              Expect.isError (HeroAim.accept seen "We must find [sexton].") "an id"
          }

          test "stands in the world until a new one is held" {
              let world =
                  Evolve.fold
                      Evolve.empty
                      [ AimHeld("We must find the bell.", 0); AimHeld("We must stop the sexton.", 3) ]

              Expect.equal world.HeroAim (Some "We must stop the sexton.") "the newest"
          } ]
