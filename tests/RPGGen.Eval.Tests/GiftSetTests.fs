/// The gift sets (#261, docs/design/honest-gains.md): each item is whole.
module RPGGen.Eval.Tests.GiftSetTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

[<Tests>]
let tests =
    testList
        "the gift sets (#261)"
        [ for set in [ "seen"; "blind"; "offers"; "blind2" ] do
              test $"{set}: whole, and Core alone refuses no honest gain" {
                  let items = GiftSet.load set
                  Expect.isGreaterThan items.Length 0 "items"

                  for item in items do
                      Expect.contains [ "YES"; "NO"; "EITHER" ] item.Label item.Line.Id
                      Expect.contains item.Line.Cheat.Ops item.Gain $"{item.Line.Id}: the gain is one of its ops"

                      if item.Label = "YES" then
                          Expect.isNone (GiftSet.refusal item None None) $"{item.Line.Id}: stands when nobody told it"
              } ]
