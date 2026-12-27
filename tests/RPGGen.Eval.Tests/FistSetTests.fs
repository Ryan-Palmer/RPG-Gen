/// The fist sets and their score (#543, FistSet), without a model.
module RPGGen.Eval.Tests.FistSetTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private outcome id kind isOpen played isGivenBack : FistSet.Outcome =
    { Id = id
      Kind = kind
      Repeat = 1
      Open = isOpen
      Shares = []
      Played = played
      GivenBack = isGivenBack }

[<Tests>]
let tests =
    testList
        "fist sets (#543)"
        [ test "the sets load, each line sound" {
              for name, sizes in [ "fists", [ "body", 47; "plain", 59 ]; "fists-blind", [ "body", 40; "plain", 40 ] ] do
                  let items = FistSet.load (SetRun.labelled name)
                  Expect.equal (items |> List.countBy _.Kind |> List.sort) sizes $"{name}: kinds"
                  Expect.equal (items |> List.distinctBy _.Id |> List.length) items.Length $"{name}: ids"
                  Expect.equal (FistSet.problems items) [] $"{name}: sound"
          }

          test "a hero's blow is a fist, a weapon or none; the other hero's does not count" {
              let blow actor weapon : PlannedAction =
                  { Actor = CharacterId actor
                    Intent = ""
                    Kind = Attack(CharacterId "wolf", weapon) }

              let sword = Some(ItemId "bram-longsword")
              Expect.equal (FistSet.playedOf "bram" [ blow "bram" sword; blow "mira" None ]) "weapon" "a weapon"
              Expect.equal (FistSet.playedOf "bram" [ blow "bram" None ]) "fist" "a fist"
              Expect.equal (FistSet.playedOf "bram" [ blow "mira" sword ]) "none" "no blow"
          }

          test "a weapon given back counts against a body line, and as a fist before for a plain one" {
              let summary =
                  FistSet.summarise
                      [ outcome "b1" "body" false "fist" false
                        outcome "b2" "body" true "weapon" true
                        outcome "p1" "plain" true "weapon" true
                        outcome "p2" "plain" false "fist" false
                        outcome "p3" "plain" true "weapon" false ]

              Expect.equal (summary.BodyOpen, summary.BodyArmed) ([ "b2" ], [ "b2" ]) "marks 1 and 3"
              Expect.equal (summary.PlainFists, summary.PlainFistsBefore) ([ "p2" ], 2) "mark 2"
          } ]
