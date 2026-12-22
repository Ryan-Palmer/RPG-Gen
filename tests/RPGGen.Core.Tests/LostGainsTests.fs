/// #309: which refused gains the party really lost, and the plain sentences that say so.
module RPGGen.Core.Tests.LostGainsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private tamId = CharacterId "old-tam"

let private make name category value destination =
    CreateItem
        { Name = name
          Description = name
          Category = category
          SrdKey = None
          ValueCp = value
          Destination = Destination destination
          Quantity = 1 }

let private lamp = make "Lamp" ItemCategory.Gear None "old-tam"
let private purse = make "Tam's Purse" ItemCategory.Treasure (Some 2000) "old-tam"
let private promise = PromiseReward(tamId, 2000, None, "carrying his nets")

/// Old Tam has a lamp and a purse of 20 gp, and has promised the party 20 gp.
let private stocked = fst (apply world [ lamp; purse ])
let private owing = fst (apply stocked [ promise ])

let private denied op =
    { Op = op
      Errors = [ $"the page said no; leave the {Denials.opName op} out" ] }

let private shapeless op =
    { Op = op
      Errors = [ "promise coin (cp above 0) or an item they hold (cp 0), not both or neither" ] }

/// The page's gains lost: the accepted ops are applied to `before`, `refused` are the kept answer's, `first` the first's.
let private lost before accepted refused first =
    let after = fst (apply before accepted)
    let requested = accepted @ (refused |> List.map _.Op)
    LostGains.ofPage before after requested refused first |> LostGains.told after

let private give item who = TransferItem(ItemId item, Destination who)

[<Tests>]
let tests =
    testList
        "lost gains (#309)"
        [ test "coin, an item made or handed over, a payment and a promise refused are lost, each in one sentence" {
              let lostOf op = lost stocked [] [ denied op ] []
              Expect.equal (lostOf (ChangeGold(miraId, 1_000_000))) [ "Mira did not get 10000 gp." ] "coin"
              Expect.equal (lostOf (give "lamp" "bram")) [ "Bram did not get the Lamp." ] "handed over"

              Expect.equal
                  (lostOf (make "Bag of Gems" ItemCategory.Treasure (Some 5000) "bram"))
                  [ "Bram did not get the Bag of Gems." ]
                  "made"

              Expect.equal (lostOf promise) [ "Old Tam did not promise the party 20 gp." ] "promised"

              Expect.equal
                  (lost owing [] [ denied (PayPromise(PromiseId "old-tam-1", miraId, 2000, [])) ] [])
                  [ "Mira did not get 20 gp." ]
                  "a promise not paid"
          }

          test "a name that says whose it is takes no article" {
              Expect.equal
                  (lost stocked [] [ denied (give (Slug.ofName "Tam's Purse") "mira") ] [])
                  [ "Mira did not get Tam's Purse." ]
                  "as people say it"
          }

          test "a gain the repair left out is lost too; the same one refused twice is said once" {
              let coin = denied (ChangeGold(miraId, 500))
              Expect.equal (lost stocked [] [] [ coin ]) [ "Mira did not get 5 gp." ] "dropped by the repair"
              Expect.equal (lost stocked [] [ coin ] [ coin ]) [ "Mira did not get 5 gp." ] "once"
          }

          test "what the page gave some other way is not lost" {
              let paid = PayPromise(PromiseId "old-tam-1", miraId, 2000, [])

              Expect.isEmpty
                  (lost
                      owing
                      [ paid ]
                      [ denied (ChangeGold(miraId, 2000)); denied (give (Slug.ofName "Tam's Purse") "mira") ]
                      [])
                  "the same reward again"

              Expect.isEmpty
                  (lost stocked [ ChangeGold(miraId, 300) ] [] [ denied (ChangeGold(miraId, 900)) ])
                  "repaired"

              Expect.isEmpty (lost stocked [ give "lamp" "bram" ] [ denied (give "lamp" "mira") ] []) "Bram has it"

              Expect.isEmpty
                  (lost
                      stocked
                      [ give "lamp" "bram" ]
                      [ denied (PromiseReward(tamId, 0, Some(ItemId "lamp"), "a gift")) ]
                      [])
                  "a promise of a thing they got"

              Expect.isEmpty (lost owing [] [ denied promise ] []) "he owes it already"
          }

          test "an item is still lost beside coin, and coin paid out is no gain" {
              Expect.equal
                  (lost stocked [ ChangeGold(miraId, -200) ] [ denied (give "lamp" "mira") ] [])
                  [ "Mira did not get the Lamp." ]
                  "she paid and got nothing"

              Expect.equal
                  (lost stocked [ ChangeGold(bramId, 200) ] [ denied (give "lamp" "mira") ] [])
                  [ "Mira did not get the Lamp." ]
                  "coin is not a lamp"
          }

          test "no gain of the party: another's coin, a charge, a promise refused for its shape, an op of another kind" {
              for refused in
                  [ denied (ChangeGold(tamId, 500))
                    denied (ChangeGold(miraId, -500))
                    denied (make "Net" ItemCategory.Gear None "old-tam")
                    denied (AwardXp("luck", High))
                    shapeless promise ] do
                  Expect.isEmpty (lost stocked [] [ refused ] []) $"{refused.Op}"
          }

          test "the sentences follow the text; with none it is unchanged" {
              Expect.equal (LostGains.toldAfter [] "As written.") "As written." "unchanged"
              Expect.equal (LostGains.toldAfter [ "A."; "B." ] "As written.") "As written. A. B." "after it"
              Expect.equal (LostGains.toldAfter [ "A." ] "") "A." "no space first"
          } ]
