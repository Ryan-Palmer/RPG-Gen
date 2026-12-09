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

          test "a round page's lost or spent turn is not a refusal (#95)" {
              let mira = RPGGen.Core.CharacterId "mira"
              Expect.isFalse (Labelled.refused [] [ RPGGen.Core.Skipped(mira, "down"); RPGGen.Core.Closed(mira, mira, RPGGen.Core.Close) ]) "skipped, closed"
              Expect.isTrue (Labelled.refused [] [ RPGGen.Core.Refused(mira, "no") ]) "a refusal still counts"
          }

          test "the Resolver's sets" {
              Expect.equal (ResolverSet.setName None) (Ok "resolver") "main"
              Expect.equal (ResolverSet.setName (Some "confirm")) (Ok "resolver-confirm") "confirm"
              Expect.isError (ResolverSet.setName (Some "owner")) "the Resolver has no owner set"
          } ]
