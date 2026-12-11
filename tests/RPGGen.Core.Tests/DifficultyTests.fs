/// A story's difficulty (#154): the DC bias on the Interpreter's checks.
module RPGGen.Core.Tests.DifficultyTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private bramId = CharacterId "bram"

let private ladder = [ VeryEasy; Easy; Medium; Difficulty.Hard; VeryHard; NearlyImpossible ]

let private gentle, normal, hard =
    Some StoryDifficulty.Gentle, Some StoryDifficulty.Normal, Some StoryDifficulty.Hard

let private checkAt kind difficulty : PlannedAction =
    { Actor = bramId
      Intent = "Bram tries"
      Kind = Check("a try", kind, difficulty, Advantage, None) }

[<Tests>]
let tests =
    testList
        "difficulty DC bias (#154)"
        [ test "Gentle is one rung easier, never below Very easy (DC 5)" {
              Expect.equal
                  (ladder |> List.map (StoryDifficulty.biasDc gentle >> Rules.dc))
                  [ 5; 5; 10; 15; 20; 25 ]
                  "every rung"
          }

          test "Normal, Hard and a story without a difficulty keep the Interpreter's pick" {
              for difficulty in [ normal; hard; None ] do
                  Expect.equal (ladder |> List.map (StoryDifficulty.biasDc difficulty)) ladder $"%A{difficulty}"
          }

          test "a check's DC is biased; its reason, kind and advantage are kept; a save too" {
              let biased = Mechanics.biasDc gentle world (checkAt (SkillCheck Athletics) Medium)
              Expect.equal biased.Kind (Check("a try", SkillCheck Athletics, Easy, Advantage, None)) "Medium to Easy"

              let save = Mechanics.biasDc gentle world (checkAt (SavingThrow Constitution) Difficulty.Hard)

              Expect.equal
                  save.Kind
                  (Check("a try", SavingThrow Constitution, Medium, Advantage, None))
                  "a save: Hard to Medium"

              let easy = Mechanics.biasDc gentle world (checkAt (AbilityCheck Strength) Easy)

              Expect.equal
                  easy.Kind
                  (Check("a try", AbilityCheck Strength, VeryEasy, Advantage, None))
                  "Easy to Very easy: still a roll (the bias comes after settleTrivial)"

              for difficulty in [ normal; hard; None ] do
                  let kept = checkAt (SkillCheck Athletics) Medium
                  Expect.equal (Mechanics.biasDc difficulty world kept) kept $"%A{difficulty}: unchanged"
          }

          test "actions that are not checks are untouched" {
              let others =
                  [ Contest(SkillCheck Stealth, CharacterId "mira", SkillCheck Perception)
                    Attack(CharacterId "mira", None)
                    TakeRest ShortRest
                    NoRoll "looks around"
                    Impossible "no such thing" ]
                  |> List.map (fun kind ->
                      { checkAt (SkillCheck Athletics) Medium with
                          Kind = kind })

              Expect.equal (others |> List.map (Mechanics.biasDc gentle world)) others "unchanged"
          }

          test "the stabilising Medicine check keeps the SRD's DC 10 at Gentle" {
              let mira = mira' world
              let dying = Evolve.fold world (Decide.damage mira mira.Hp.Current Bludgeoning "a fall")

              let stabilise = Mechanics.settleTrivial dying (checkAt (SkillCheck Medicine) Medium)

              Expect.equal (Mechanics.biasDc gentle dying stabilise) stabilise "DC 10 kept"

              Expect.equal
                  (Mechanics.biasDc gentle world (checkAt (SkillCheck Medicine) Medium)).Kind
                  (Check("a try", SkillCheck Medicine, Easy, Advantage, None))
                  "nobody dying: an ordinary Medicine check takes the bias"
          } ]
