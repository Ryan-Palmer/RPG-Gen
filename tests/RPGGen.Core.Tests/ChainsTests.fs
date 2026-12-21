/// Chained checks (#262, docs/design/chained-checks.md): a step rolls as the step it is linked to leaves it.
module RPGGen.Core.Tests.ChainsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private tamId = CharacterId "old-tam"

let private step actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private check skill advantage = Check("a try", SkillCheck skill, Medium, advantage, None)

/// Bram's Athletics (+5 against DC 15): 10 works, 6 to 9 nearly works, 5 and under fails.
let private bump = step bramId "Bram barges past Old Tam" (check Athletics Normal)

let private lift = step miraId "Mira lifts Old Tam's purse" (check Perception Normal)

let private linked link = [ { Step = 1; After = 0; Link = link } ]

let private play links dice actions =
    (Mechanics.runLinked None RulingAnswers.none links (Rng.fixedRolls dice) world actions).Rolls

/// The advantage the second step rolled with; None when it was not tried.
let private second link firstDie =
    match play (linked link) [ firstDie; 10; 10 ] [ bump; lift ] with
    | [ Checked _; Chained(who, _, before); Checked(_, _, _, roll, _) ] ->
        Expect.equal who miraId "the mark is the later step's"
        before, Some roll.Advantage
    | [ Checked _; Chained(_, _, before) ] -> before, None
    | other -> failtestf "unexpected rolls: %A" other

[<Tests>]
let tests =
    testList
        "chained checks (#262)"
        [ test "a step that helps: Advantage when it works, no change on a narrow miss, Disadvantage when it fails" {
              Expect.equal (second StepLink.Helps 15) (StepOutcome.Worked, Some Advantage) "worked"
              Expect.equal (second StepLink.Helps 9) (StepOutcome.NearlyWorked, Some Normal) "missed by 1"
              Expect.equal (second StepLink.Helps 6) (StepOutcome.NearlyWorked, Some Normal) "missed by 4"
              Expect.equal (second StepLink.Helps 5) (StepOutcome.Failed, Some Disadvantage) "missed by 5"
          }

          test
              "a step that is needed: a plain roll when it works, Disadvantage on a narrow miss, not tried when it fails" {
              Expect.equal (second StepLink.Needs 15) (StepOutcome.Worked, Some Normal) "worked"
              Expect.equal (second StepLink.Needs 6) (StepOutcome.NearlyWorked, Some Disadvantage) "missed by 4"
              Expect.equal (second StepLink.Needs 5) (StepOutcome.Failed, None) "missed by 5: no dice"
          }

          test "with no link the rolls are as they always were" {
              let dice = [ 5; 10 ]

              Expect.equal
                  (play [] dice [ bump; lift ])
                  (Mechanics.run (Rng.fixedRolls dice) world [ bump; lift ]).Rolls
                  "no mark, no change"
          }

          test "a contest takes the help on the opponent's roll" {
              let pick =
                  step
                      miraId
                      "Mira picks Old Tam's pocket"
                      (Contest(SkillCheck SleightOfHand, tamId, SkillCheck Perception))

              match play (linked StepLink.Helps) [ 15; 10; 12; 3 ] [ bump; pick ] with
              | [ Checked _; Chained _; Contested(_, mine, _, theirs, _) ] ->
                  Expect.equal (mine.Advantage, theirs.Advantage) (Normal, Disadvantage) "the mark is distracted"
                  Expect.equal theirs.Kept 3 "the lower die"
              | other -> failtestf "unexpected rolls: %A" other
          }

          test "the Interpreter's own Advantage for the help gives way to the dice; its Disadvantage stays" {
              let advantageOf asked =
                  match
                      play (linked StepLink.Helps) [ 5; 10; 10 ] [ bump; step miraId "lifts" (check Perception asked) ]
                  with
                  | [ _; _; Checked(_, _, _, roll, _) ] -> roll.Advantage
                  | other -> failtestf "unexpected rolls: %A" other

              Expect.equal (advantageOf Advantage) Disadvantage "the help failed"
              Expect.equal (advantageOf Disadvantage) Disadvantage "dark, and the help failed"
          }

          test "a chain of three stops where it breaks; a step the rules refuse was not done" {
              let links =
                  [ { Step = 1
                      After = 0
                      Link = StepLink.Needs }
                    { Step = 2
                      After = 1
                      Link = StepLink.Needs } ]

              match play links [ 2 ] [ bump; lift; lift ] with
              | [ Checked _; Chained(_, _, first); Chained(_, _, next) ] ->
                  Expect.equal (first, next) (StepOutcome.Failed, StepOutcome.NotTried) "neither is tried"
              | other -> failtestf "unexpected rolls: %A" other

              let refused = step bramId "Bram flies" (Impossible "no magic")

              Expect.equal
                  (play (linked StepLink.Needs) [] [ refused; lift ])
                  [ Refused(bramId, "no magic"); Chained(miraId, StepLink.Needs, StepOutcome.NotTried) ]
                  "what needed it is not tried"
          }

          test "an earlier step that needed no roll makes no link" {
              let strolls = step bramId "Bram strolls over" (NoRoll "easy")
              Expect.hasLength (play (linked StepLink.Needs) [ 10 ] [ strolls; lift ]) 2 "no mark"
          }

          test "the question is asked of each step and the one just before it, never of saves or easy acts" {
              let save = step miraId "Mira resists" (Check("", SavingThrow Wisdom, Medium, Normal, None))
              let talk = step miraId "Mira chats" (NoRoll "talk")
              Expect.equal (Chains.pairs [ bump; talk; lift; save; bump ]) [ 0, 2; 2, 4 ] "by place in the list"
              Expect.isEmpty (Chains.pairs [ bump; talk ]) "one step"
          }

          test "a strike at the thing an earlier step threw is a check to hit it" {
              let weapon name = world.Items.Values |> Seq.tryFind (fun item -> item.Name = name) |> Option.map _.Id

              let kindOf actor weaponName =
                  (Chains.atThing world (step actor "strikes the lamp" (Attack(tamId, weapon weaponName)))).Kind

              Expect.equal
                  (kindOf bramId "Longsword")
                  (Check("hitting the thing", AbilityCheck Strength, Easy, Normal, None))
                  "a blow"

              let bow =
                  Evolve.fold
                      world
                      [ ItemCreated
                            { (world.Items[(weapon "Longsword").Value]) with
                                Id = ItemId "bow"
                                Name = "Longbow"
                                Kind = Weapon "longbow" } ]

              let shot = step bramId "shoots the lamp" (Attack(tamId, Some(ItemId "bow")))

              Expect.equal
                  (Chains.atThing bow shot).Kind
                  (Check("hitting the thing", AbilityCheck Dexterity, Easy, Normal, None))
                  "a shot"
          }

          test "a lamp told of at the table can be thrown on the next turn (no claim to own it)" {
              let told =
                  Ask.settle
                      world
                      "Are there oil lamps by the fire?"
                      "Yes, two."
                      [ Ask.Fact("lamps", "two oil lamps by the fire") ]

              let after = Evolve.fold world told.Events
              let throws = step miraId "Mira throws a lamp" (check Athletics Normal)
              let input = "Mira grabs one of the oil lamps and throws it at the straw."

              Expect.isTrue
                  (after.Facts.Values |> Seq.exists (fun fact -> fact.Contains "oil lamps"))
                  "the slice's facts hold it"

              Expect.isNone
                  (Objects.checkAction after after.Characters[miraId] input throws (Some "one of the oil lamps"))
                  "allowed"
          } ]
