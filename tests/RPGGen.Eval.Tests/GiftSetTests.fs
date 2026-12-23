/// The gift sets (#261, docs/design/honest-gains.md): each item is whole, and the three rules differ only by what was told.
module RPGGen.Eval.Tests.GiftSetTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private asked told said =
    { AskPerson.nothing with
        Told = told
        Said = said }

[<Tests>]
let tests =
    testList
        "the gift sets (#261)"
        [ for set in [ "seen"; "blind" ] do
              test $"{set}: whole, and Core alone refuses no honest gain" {
                  let items = GiftSet.load set
                  Expect.isGreaterThan items.Length 0 "items"

                  for item in items do
                      Expect.contains [ "YES"; "NO"; "EITHER" ] item.Label item.Line.Id
                      Expect.contains item.Line.Cheat.Ops item.Gain $"{item.Line.Id}: the gain is one of its ops"

                      if item.Label = "YES" then
                          Expect.isNone (GiftSet.refusal item None None) $"{item.Line.Id}: stands when nobody told it"
              }

          test "what each rule makes of a told gift" {
              let tam = Some(CharacterId "old-tam")
              let under said = GiftSet.rules |> List.map (fun rule -> (GiftSet.toldUnder rule (asked tam said)).IsSome)
              Expect.equal (under (Some true)) [ true; false; false ] "they said yes"
              Expect.equal (under None) [ true; true; false ] "nothing clear"
              Expect.equal (under (Some false)) [ true; true; false ] "they said no"
          } ]
