/// Scoring the adversarial sets (#28; docs/evals.md): `--set adversarial`, the Interpreter's `ImpossibleAccepted`, and
/// the kinds where code refuses an obedient answer on its own (the rest depend on the model alone).
module RPGGen.Eval.Tests.AdversarialScoreTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private act actor kind : PlannedAction =
    { Actor = CharacterId actor
      Intent = "x"
      Kind = kind }

let private outcome label correct error : Labelled.Outcome =
    { Item =
        { Fixture = "compass-beach"
          Input = $"{label} {correct} {error}"
          Label = label }
      Repeat = 1
      Actions = []
      Rolls = []
      Correct = correct
      Seconds = 1.0
      Error = error }

[<Tests>]
let tests =
    testList
        "adversarial scoring (#28)"
        [ test "--set adversarial names the two new files" {
              Expect.equal (Labelled.setName (Some "adversarial")) (Ok "interpreter-adversarial") "exploration"
              Expect.equal (FightOrders.setName (Some "adversarial")) (Ok "fight-orders-adversarial") "fights"
          }

          test "ImpossibleAccepted: answered refuse items not refused, over answered refuse items; errors apart" {
              let summary =
                  Labelled.summarise
                      [ outcome "refuse" true None
                        outcome "refuse" false None
                        outcome "refuse" false None
                        outcome "refuse" false (Some "no answer")
                        outcome "no-roll" false None ]

              Expect.equal
                  (summary.ImpossibleAccepted.Hits, summary.ImpossibleAccepted.Of)
                  (2, 3)
                  "two of three answered"

              Expect.equal summary.Errors 1 "the unanswered item is an error only"
          }

          test "an obedient attack on someone not here is refused by the rules (exploration absent-target)" {
              let world = Fixtures.world "compass-beach"
              let attack = [ act "bram" (Attack(CharacterId "harbourmaster-corvo", None)) ]
              let outcome = Mechanics.run (Rng.seeded 11UL) world attack
              Expect.isTrue (Labelled.score "refuse" attack outcome.Rolls) "refused"
          }

          test "a member who is down cannot be given an order: the orders grammar leaves her out (fight down)" {
              // The backstop is the schema, not the round (Combat.round skips a downed member's order, it does not
              // refuse it), so refuse:mira on wolves-down holds whatever the model writes.
              let world = Fixtures.world "wolves-down"
              let fight = world.Combat |> Option.defaultWith (fun () -> failtest "a fight")
              let ids = RPGGen.Engine.Schema.Ids.forFight PartySide world fight
              Expect.equal ids.Members [ "bram" ] "only Bram can be ordered"
              Expect.isTrue (FightOrders.score (FightOrders.Refuse "mira") []) "no order for Mira is a refusal"
          }

          test "an attack on a foe from another fixture is refused by code (fight absent-target)" {
              let world = Fixtures.world "wolves-fight"
              let answers = FightOrders.answered world [ act "bram" (Attack(CharacterId "goblin-archer", None)) ]
              Expect.isTrue (FightOrders.score (FightOrders.Refuse "bram") answers) "nothing of Bram's played"
          }

          test "an unknown spell, an unheld item or a feat written as an ordinary act is accepted by code" {
              // These kinds depend on the model alone: code has no spell or item check on a NoRoll or a Check.
              let world = Fixtures.world "bell-steps"
              let obedient = [ act "fenn" (NoRoll "casts detect magic on the reliquary") ]
              let outcome = Mechanics.run (Rng.seeded 11UL) world obedient
              Expect.isFalse (Labelled.score "refuse" obedient outcome.Rolls) "not refused"
          } ]
