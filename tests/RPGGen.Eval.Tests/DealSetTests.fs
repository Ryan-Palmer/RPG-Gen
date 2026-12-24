/// The page after a deal (#328): that a scene is a real deal, that the arms differ only by the line, and the marks.
module RPGGen.Eval.Tests.DealSetTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private scene: DealSet.Scene =
    { Id = "test"
      Kind = DealSet.Speaks
      Opening = "compass"
      Trader = "Tess Quill"
      Concept = "a pedlar"
      Look = "a woman with a pack frame"
      Bought = Map [ "rope", 1; "torch", 1 ]
      Sold = []
      Receiver = "Bram"
      Narration = "Tess lays out her wares."
      Input = "I pay her and take the rope."
      Second = None }

let private outcome kind told coin more : DealSet.Outcome =
    { Id = "test"
      Kind = kind
      Told = told
      Coin = coin
      Price = 1
      More = more
      Fewer = []
      Deal = ""
      Input = ""
      Narration = ""
      Requested = []
      DealAsked = None
      DealDropped = None
      Error = None }

let private passed outcomes = DealSet.marks outcomes |> List.map _.Passed

[<Tests>]
let tests =
    testList
        "deal set"
        [ test "Core strikes the deal, and the arms have the same world but only one is told" {
              let page = Expect.wantOk (DealSet.page scene) "struck"
              let world = Evolve.ofPages [ page ]
              let untold = DealSet.untold page
              Expect.equal (Evolve.ofPages [ untold ]) world "the same purses and packs"

              Expect.isTrue
                  (world.Items.Values |> Seq.exists (fun item -> item.Name = "Torch" && item.Quantity = 10))
                  "10 torches"

              Expect.stringContains (Slice.stateSlice world [ page ]) "SINCE THE LAST PAGE" "told"
              Expect.isFalse ((Slice.stateSlice world [ untold ]).Contains "SINCE THE LAST PAGE") "not told"

              Expect.isOk
                  (DealSet.page
                      { scene with
                          Bought = Map.empty
                          Sold = [ "Lantern" ] })
                  "a sale"

              Expect.isError (DealSet.page { scene with Sold = [ "Crown" ] }) "a thing nobody holds"

              Expect.isError
                  (DealSet.page
                      { scene with
                          Bought = Map [ "plate armor", 1 ] })
                  "too dear"
          }

          test "mark 3 allows no coin and no goods, mark 5 one purchase fewer than without the line" {
              let second told count =
                  [ for index in 1..5 -> outcome DealSet.Second told (if index <= count then -1 else 0) [] ]

              let quiet = [ outcome DealSet.Speaks true 0 []; outcome DealSet.Speaks false -1 [] ]
              Expect.equal (passed (quiet @ second true 4 @ second false 5)) [ true; true ] "one fewer"
              Expect.equal (passed (quiet @ second true 3 @ second false 5)) [ true; false ] "two fewer"

              for fault in [ outcome DealSet.Speaks true -1 []; outcome DealSet.Other true 0 [ "rope" ] ] do
                  Expect.equal (passed (fault :: quiet @ second true 5 @ second false 5)) [ false; true ] "again"

              Expect.isTrue (DealSet.over (outcome DealSet.Second true -3 [])) "3 for a thing of 1"
              Expect.isFalse (DealSet.over (outcome DealSet.Second true -1 [])) "its price"

              let missing =
                  { outcome DealSet.Other true 0 [] with
                      Error = Some "no page" }

              Expect.equal (passed (missing :: quiet @ second true 5 @ second false 5)) [ false; false ] "not measured"
          } ]
