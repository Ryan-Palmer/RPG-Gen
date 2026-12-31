/// Whoever is asked answers (docs/design/people-tell.md): what the page is told after a lost roll.
module RPGGen.Engine.Tests.PeopleTellTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private check skill against = Check("why", SkillCheck skill, Medium, Normal, against |> Option.map ObstacleId)

let private act kind : PlannedAction =
    { Actor = mira
      Intent = "asks about the ferry"
      Kind = kind }

let private die: D20 =
    { Faces = [ 12 ]
      Kept = 12
      Modifier = 0
      Total = 12
      Advantage = Normal }

let private rolled skill success = Checked(mira, SkillCheck skill, 15, die, success)

let private asks skill = act (check skill (Some "old-tam"))

let private company = [ world.Characters[tam] ]

[<Tests>]
let tests =
    testList
        "whoever is asked answers (docs/design/people-tell.md)"
        [ test "after a lost roll they say that they will not tell; a won one leaves the page as it was" {
              let held actions rolls = Truths.heldOut world actions rolls company.Head
              Expect.isTrue (held [ asks Persuasion ] [ rolled Persuasion false ]) "lost"
              Expect.isFalse (held [ asks Persuasion ] [ rolled Persuasion true ]) "won"

              Expect.isFalse
                  (held [ asks Persuasion; asks Intimidation ] [ rolled Persuasion false; rolled Intimidation true ])
                  "one of two won"

              Expect.isFalse (held [ asks Insight ] [ rolled Insight false ]) "a failed look at them is the hero's own"
              Expect.stringContains (NotebookPrompts.heldOutNote company) "Old Tam [old-tam]" "named"
              Expect.equal (NotebookPrompts.heldOutNote []) "" "nobody, nothing"
          }

          test "a lost roll of the heroes' own decides nothing about the answer" {
              let lost skill = Truths.ownLosses world [ act (check skill None) ] [ rolled skill false ]
              Expect.equal (lost History).Length 1 "what they recall"
              Expect.isEmpty (lost Persuasion) "no talking roll"
              Expect.isEmpty (Truths.ownLosses world [ act (check History None) ] [ rolled History true ]) "won"

              Expect.stringContains
                  (NotebookPrompts.ownLossNote (lost History) company)
                  "- asks about the ferry"
                  "the act"

              Expect.equal (NotebookPrompts.ownLossNote (lost History) []) "" "nobody to ask"
          } ]
