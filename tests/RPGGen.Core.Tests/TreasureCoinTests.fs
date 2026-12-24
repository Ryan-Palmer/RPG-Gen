/// #353, a treasure and its worth in coin as well (docs/design/treasure-coin.md): the same money twice.
module RPGGen.Core.Tests.TreasureCoinTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"

let private made name category value destination =
    CreateItem
        { Name = name
          Description = name
          Category = category
          SrdKey = None
          Worth = value
          Destination = Destination destination
          Quantity = 1 }

let private treasure name value destination = made name ItemCategory.Treasure (Some value) destination

let private coin who gold = ChangeGold(who, gold)
let private take item who = TransferItem(ItemId item, Destination who)

/// The fixture world with silver on the ground, a purse and a ring in Old Tam's hands, a comb in Mira's, and 10 gold each.
let private beach =
    fst (
        apply
            world
            [ treasure "Silver" 3 "here"
              treasure "Purse" 20 "old-tam"
              made "Comb" ItemCategory.Gear None "mira"
              coin mira 10
              coin bram 10 ]
    )

let private applied (ops: Op list) =
    let context =
        { ctx [ 4 ] with
            Denials = Some(Denials.ofPage beach []) }

    Decide.applyInOrder context beach ops

/// What code drops of an answer, when that is all that is wrong with it: a repair is asked for whatever is rejected.
let private droppedOf (applied: Decide.Applied) =
    Expect.isEmpty applied.Rejected "nothing to repair"
    applied.Idle |> List.map (fun (_, refused) -> refused.Op)

let private refused ops = droppedOf (applied ops)

[<Tests>]
let tests =
    testList
        "a treasure paid as coin too (#353)"
        [ test "silver picked up is not also its worth in coin, whichever is written first" {
              for ops in [ [ take "silver" "mira"; coin mira 3 ]; [ coin mira 3; take "silver" "mira" ] ] do
                  Expect.equal (refused ops) [ coin mira 3 ] "the coin"
          }

          test "so for a new treasure, a giver's purse, and one a member holds already" {
              Expect.equal (refused [ treasure "Pearl" 5 "bram"; coin bram 5 ]) [ coin bram 5 ] "new"
              Expect.equal (refused [ take "purse" "mira"; coin bram 20 ]) [ coin bram 20 ] "another member's coin"

              let taken = Evolve.fold beach (applied [ take "purse" "mira" ]).Events

              let context =
                  { ctx [ 4 ] with
                      Denials = Some(Denials.ofPage taken []) }

              Expect.equal
                  (droppedOf (Decide.applyInOrder context taken [ take "purse" "mira"; coin mira 20 ]))
                  [ coin mira 20 ]
                  "taken again"
          }

          test "the same sum as shares, or to each member, is the same money" {
              Expect.equal
                  (refused [ take "purse" "mira"; coin mira 10; coin bram 10 ])
                  [ coin mira 10; coin bram 10 ]
                  "shares"

              Expect.equal
                  (refused [ take "purse" "mira"; coin mira 20; coin bram 20 ])
                  [ coin mira 20; coin bram 20 ]
                  "each"
          }

          test "1 gold is no sign: a ring worth 1 and a coin are two finds (#329)" {
              Expect.isEmpty (refused [ treasure "Ring" 1 "mira"; coin mira 1 ]) "both stand"
              Expect.isEmpty (refused [ treasure "Ring" 1 "mira"; coin mira 1; coin bram 1 ]) "a coin each"
          }

          test "any other sum is real: a ring and a few coins" {
              Expect.isEmpty (refused [ take "silver" "mira"; coin mira 1 ]) "a coin"
              Expect.isEmpty (refused [ take "silver" "mira"; coin mira 2; coin bram 2 ]) "a different total"
          }

          test "coin between members, and a purse counted out and gone, are no second payment" {
              Expect.isEmpty
                  (refused [ take "silver" "mira"; coin mira -3; coin bram 3 ])
                  "Mira gives Bram coin of her own"

              Expect.equal
                  (refused [ take "purse" "bram"; coin bram 20; coin mira 10; coin bram -10 ])
                  [ coin bram 20 ]
                  "Bram's share to Mira covers her coin, not the purse's worth"

              Expect.isEmpty
                  (refused [ take "silver" "mira"; coin mira 3; DestroyItem(ItemId "silver", "counted out") ])
                  "counted out"
          }

          test "in a sale the coin is the price, and the newly made purse is the same money again" {
              let sold = take "comb" "old-tam"
              let pouch = treasure "Pouch of Coin" 2 "mira"
              Expect.equal (refused [ sold; coin mira 2; pouch ]) [ pouch ] "the pouch"
              Expect.isEmpty (refused [ sold; coin mira 1 ]) "a plain sale"

              let owning = Evolve.fold beach (applied [ take "purse" "mira" ]).Events

              let context =
                  { ctx [ 4 ] with
                      Denials = Some(Denials.ofPage owning []) }

              for ops in [ [ take "purse" "old-tam"; coin mira 20 ]; [ coin mira 20; take "purse" "old-tam" ] ] do
                  Expect.isEmpty (droppedOf (Decide.applyInOrder context owning ops)) "a treasure sold at its worth"
          }

          test "a giver's payment goes with the coin nobody gets" {
              let rich = Evolve.fold beach [ GoldChanged(CharacterId "old-tam", 50) ]

              let context =
                  { ctx [ 4 ] with
                      Denials = Some(Denials.ofPage rich []) }

              let play ops = Decide.applyInOrder context rich ops
              let tams (world: World) = world.Characters[CharacterId "old-tam"].Purse

              for ops in
                  [ [ take "purse" "bram"; coin (CharacterId "old-tam") -20; coin bram 20 ]
                    [ take "purse" "bram"; coin (CharacterId "old-tam") -20; coin bram 10; coin mira 10 ] ] do
                  let applied = play ops
                  Expect.equal (droppedOf applied) ops.Tail "both sides of the coin"
                  Expect.equal (tams applied.World) (tams rich) "Tam keeps his coin"
          }

          test "the refused coin is not read as a payment that failed (#261)" {
              Expect.equal
                  (refused [ take "purse" "mira"; coin mira 20; take "silver" "bram" ])
                  [ coin mira 20 ]
                  "Bram keeps the silver he picked up"
          }

          test "another fault in the answer still calls for the repair, and only it is told (#413)" {
              let unknown = take "crown" "bram"
              let applied = applied [ take "silver" "mira"; coin mira 3; unknown ]
              Expect.equal (applied.Rejected |> List.map _.Op) [ unknown ] "the repair"
              Expect.equal (applied.Idle |> List.map fst) [ 1 ] "the coin, by its place in the answer"
          } ]
