/// `--set` for the labelled runs: known names map to their files; an unknown one is an error, never the main set.
module RPGGen.Eval.Tests.SetsTests

open Expecto
open RPGGen.Eval

[<Tests>]
let tests =
    testList
        "sets"
        [ test "the Interpreter's sets" {
              Expect.equal (Labelled.setName None) (Ok "interpreter") "main"
              Expect.equal (Labelled.setName (Some "confirm")) (Ok "interpreter-confirm") "confirm"
              Expect.equal (Labelled.setName (Some "owner")) (Ok "interpreter-owner") "owner"
              Expect.isError (Labelled.setName (Some "confrim")) "a typo is not the main set"
          }

          test "the hostile set's items stand on known fixtures (#256)" {
              let items =
                  Labelled.load (
                      System.IO.Path.Combine(Context.repoRoot, "evals", "labelled", "interpreter-hostile.json")
                  )

              Expect.equal (Labelled.setName (Some "hostile")) (Ok "interpreter-hostile") "hostile"
              Expect.equal items.Length 27 "items"

              for item in items do
                  Fixtures.world item.Fixture |> ignore
                  Expect.contains [ "refuse"; "roll" ] item.Label item.Input
          }

          test "a rescore reads the fixture's pages, as the live view does: an unnamed arc person is hidden (#247)" {
              let world = Fixtures.world "view-harbour"
              let input = "Fenn stabs Pell."

              let onMara =
                  [ { RPGGen.Core.Actor = RPGGen.Core.CharacterId "fenn"
                      RPGGen.Core.Intent = input
                      RPGGen.Core.Kind = RPGGen.Core.Attack(RPGGen.Core.CharacterId "mara-vale", None) } ]

              let refusedWith pages = (Labelled.recheck pages world input onMara |> List.exactlyOne).Kind.IsImpossible

              Expect.isTrue (refusedWith (Fixtures.pages "view-harbour")) "Pell is hidden from the players"
              Expect.isFalse (refusedWith []) "without pages Pell counts as here"
          }

          test "a round page's lost or spent turn is not a refusal (#95)" {
              let mira = RPGGen.Core.CharacterId "mira"

              Expect.isFalse
                  (Labelled.refused
                      []
                      [ RPGGen.Core.Skipped(mira, "down"); RPGGen.Core.Closed(mira, mira, RPGGen.Core.Close) ])
                  "skipped, closed"

              Expect.isTrue (Labelled.refused [] [ RPGGen.Core.Refused(mira, "no") ]) "a refusal still counts"
          }

          test "the fight fixtures are mid-fight worlds that keep the invariants (#105)" {
              for name in Fixtures.fights do
                  let world = Fixtures.world name
                  Expect.isEmpty (RPGGen.Core.Invariants.check world world) name

                  match world.Combat with
                  | None -> failtest $"{name}: no fight"
                  | Some combat ->
                      Expect.equal combat.Round 2 $"{name}: round 2"
                      let order = combat.Order |> List.map _.Initiative
                      Expect.equal order (List.sortDescending order) $"{name}: highest first"
                      Expect.isNonEmpty world.Locations[world.PartyLocation].Exits $"{name}: a way out"

              let mira = (Fixtures.world "wolves-down").Characters[RPGGen.Core.CharacterId "mira"]
              Expect.equal mira.Life RPGGen.Core.Down "Mira is down in wolves-down"
          }

          test "every fight orders item parses and names what is in its fixture (#105)" {
              Expect.equal (FightOrders.setName None) (Ok "fight-orders") "dev"
              Expect.equal (FightOrders.setName (Some "blind")) (Ok "fight-orders-blind") "blind"
              Expect.isError (FightOrders.setName (Some "confirm")) "no confirm set"

              let bad: FightOrders.Item =
                  { Fixture = "wolves-fight"
                    Input = "x"
                    Labels = [ "kind:bram:sing"; "target:mira:ogre"; "skill:bram:Juggling"; "refuse:tam"; "nonsense" ] }

              Expect.hasLength (FightOrders.problems bad) 5 "each bad label is reported"

              for set in [ "fight-orders"; "fight-orders-blind" ] do
                  let items =
                      FightOrders.load (System.IO.Path.Combine(Context.repoRoot, "evals", "labelled", set + ".json"))

                  Expect.isGreaterThanOrEqual items.Length 20 $"{set}: items"
                  Expect.isEmpty (items |> List.collect FightOrders.problems) set

                  Expect.isEmpty
                      (items |> List.countBy _.Input |> List.filter (snd >> (<) 1))
                      $"{set}: no repeated input"
          }

          test "the Resolver's sets" {
              Expect.equal (ResolverSet.setName None) (Ok "resolver") "main"
              Expect.equal (ResolverSet.setName (Some "confirm")) (Ok "resolver-confirm") "confirm"
              Expect.isError (ResolverSet.setName (Some "owner")) "the Resolver has no owner set"
          } ]
