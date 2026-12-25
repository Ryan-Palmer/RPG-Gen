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
        [ test "the pair's 22 fights leave the aims to the engine; the 12 robberies have them set by code" {
              Expect.hasLength (fights "rounds-aims") 22 "the pair"
              Expect.isFalse (fights "rounds-aims" |> List.exists _.Rob) "asked"
              Expect.hasLength (fights "rounds-rob") 12 "robberies"

              for scenario in fights "rounds-rob" do
                  Expect.isTrue (scenario.Rob && scenario.UntilFightEnds && scenario.Player.Turns = 2) scenario.Name
          } ]
