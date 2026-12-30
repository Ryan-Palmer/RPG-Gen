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

          test "hiding with nobody here to hide from is a DC 15 Stealth check (#456)" {
              let hide kind =
                  let action =
                      { checkAt (SkillCheck Stealth) Medium with
                          Kind = Contest(kind, CharacterId "nobody", SkillCheck Perception) }

                  (Mechanics.run (Rng.fixedRolls [ 10 ]) world [ action ]).Rolls

              match hide (SkillCheck Stealth) with
              | [ Checked(_, SkillCheck Stealth, dc, _, _) ] -> Expect.equal dc 15 "the SRD's Hide"
              | rolls -> failtest $"%A{rolls}"

              match hide (SkillCheck Athletics) with
              | [ RollResult.Refused(_, reason) ] -> Expect.equal reason "the opponent is not here" "nobody to wrestle"
              | rolls -> failtest $"%A{rolls}"
          }

          test "hiding from somebody who cannot notice needs no roll (#456, #403's rule)" {
              let hide change =
                  let world =
                      { world with
                          Characters =
                              world.Characters
                              |> Map.map (fun _ person ->
                                  if person.Id = CharacterId "wolf" then change person
                                  elif List.contains person.Id world.Party then person
                                  else { person with Attitude = Friendly }) }

                  let action =
                      { checkAt (SkillCheck Stealth) Medium with
                          Kind = Contest(SkillCheck Stealth, CharacterId "wolf", SkillCheck Perception) }

                  (Mechanics.run (Rng.fixedRolls [ 10; 10 ]) world [ action ]).Rolls

              match hide (fun wolf -> { wolf with Life = Dead }) with
              | [ Unrolled who ] -> Expect.equal who bramId "a dead wolf notices nothing, and only a friend is here"
              | rolls -> failtest $"%A{rolls}"

              match
                  hide (fun wolf ->
                      { wolf with
                          Location = LocationId "ledge-cave" })
              with
              | [ Checked(_, SkillCheck Stealth, 15, _, _) ] -> ()
              | rolls -> failtest $"a living wolf elsewhere may still come: %A{rolls}"

              match hide id with
              | [ Contested _ ] -> ()
              | rolls -> failtest $"a wolf who is here is a contest: %A{rolls}"
          }

          test "a check against a thing takes the bias in a fight's round too (#582)" {
              let wolfId = CharacterId "wolf"

              let combatant id side initiative zone =
                  { Id = id
                    Side = side
                    Initiative = initiative
                    Zone = zone }

              let arena =
                  Evolve.fold
                      world
                      [ AttitudeChanged(wolfId, Hostile)
                        FightBegan
                            { Round = 1
                              Order = [ combatant bramId PartySide 20 None; combatant wolfId FoeSide 5 (Some Near) ]
                              Timers = []
                              StartedOnPage = 3
                              Fled = None
                              Edges = None } ]

              let against = Some(ObstacleId "ledge-cave")

              let climb =
                  { checkAt (SkillCheck Athletics) Medium with
                      Kind = Check("a climb", SkillCheck Athletics, Medium, Normal, against) }

              Expect.isTrue (Obstacles.sticks arena (SkillCheck Athletics) against) "a thing whose DC is kept"

              let dcAt difficulty =
                  let order = Mechanics.biasDc difficulty arena climb

                  let wait: PlannedAction =
                      { Actor = wolfId
                        Intent = "waits"
                        Kind = Dodge "waits" }

                  (Round.roundWith difficulty (fun _ -> Rng.fixedRolls [ 10 ]) Set.empty arena [ order; wait ]).Rolls
                  |> List.pick (function
                      | Checked(_, _, dc, _, _) -> Some dc
                      | _ -> None)

              Expect.equal (dcAt gentle, dcAt normal, dcAt hard) (10, 15, 15) "one rung at Gentle, and once only"
          }

          test "the stabilising Medicine check keeps the SRD's DC 10 at Gentle" {
              let mira = mira' world
              let dying = Evolve.fold world (Harm.damage mira mira.Hp.Current Bludgeoning "a fall")

              let stabilise = Mechanics.settleTrivial dying (checkAt (SkillCheck Medicine) Medium)

              Expect.equal (Mechanics.biasDc gentle dying stabilise) stabilise "DC 10 kept"

              Expect.equal
                  (Mechanics.biasDc gentle world (checkAt (SkillCheck Medicine) Medium)).Kind
                  (Check("a try", SkillCheck Medicine, Easy, Advantage, None))
                  "nobody dying: an ordinary Medicine check takes the bias"
          } ]
