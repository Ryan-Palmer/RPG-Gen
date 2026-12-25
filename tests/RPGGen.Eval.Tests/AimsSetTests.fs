/// The sets of #399 (docs/design/foe-aims.md section 9).
module RPGGen.Eval.Tests.AimsSetTests

open System.IO
open Expecto
open RPGGen.Eval

let private fights set = Runner.loadScenarios (Path.Combine(Context.repoRoot, "evals", "scenarios", set))

[<Tests>]
let tests =
    testList
        "foe aims sets (#399)"
        [ test "8 robbers for the wording and 30 foes for the mark, none in both or in the first sets" {
              let first = AimsCommand.load "tune" @ AimsCommand.load "foes"
              let robbers, blind = AimsCommand.load "robbers", AimsCommand.load "foes-2"
              Expect.equal (robbers.Length, blind.Length) (8, 30) "sizes"
              let place (item: AimsCommand.Item) = item.Run, item.Scenario, item.Seed, item.Page
              Expect.hasLength (robbers @ blind |> List.distinctBy place) 38 "one foe a start"

              Expect.isEmpty
                  (Set.intersect (Set.ofList (List.map place first)) (Set.ofList (List.map place (robbers @ blind))))
                  "new"
          }

          test "the pair's 22 fights leave the aims to the engine; the 12 robberies have them set by code" {
              Expect.hasLength (fights "rounds-aims") 22 "the pair"
              Expect.isFalse (fights "rounds-aims" |> List.exists _.Rob) "asked"
              Expect.hasLength (fights "rounds-rob") 12 "robberies"

              for scenario in fights "rounds-rob" do
                  Expect.isTrue (scenario.Rob && scenario.UntilFightEnds && scenario.Player.Turns = 2) scenario.Name
          } ]
