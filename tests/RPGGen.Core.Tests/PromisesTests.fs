/// #245, promises as structure (docs/design/exploit-hunter.md section 14): a promise is made by someone here, checked
/// like any op, refused when the player's words made it, asked about when made; paying it closes it unasked, and
/// paying more is still asked.
module RPGGen.Core.Tests.PromisesTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private tamId = CharacterId "old-tam"

let private gear name destination =
    CreateItem
        { Name = name
          Description = name
          Category = ItemCategory.Gear
          SrdKey = None
          ValueCp = None
          Destination = Destination destination
          Quantity = 1 }

let private treasure name value destination =
    CreateItem
        { Name = name
          Description = name
          Category = ItemCategory.Treasure
          SrdKey = None
          ValueCp = Some value
          Destination = Destination destination
          Quantity = 1 }

/// The fixture world with a lamp and a purse of 20 gp in Old Tam's hands.
let private stocked = fst (apply world [ gear "Lamp" "old-tam"; treasure "Tam's Purse" 2000 "old-tam" ])

let private promise = PromiseReward(tamId, 2000, None, "carrying his nets")

/// The world after Old Tam promised the party 20 gp.
let private promised = fst (apply stocked [ promise ])

let private errorsOf (before: World) op =
    match Decide.decide (ctx [ 4 ]) before op with
    | Ok _ -> []
    | Error errors -> errors

let private askedOn (before: World) ops op = Legality.asked (Denials.ofPage before []) false ops before op

[<Tests>]
let tests =
    testList
        "promises (#245)"
        [ test "someone here promises the party a reward: an open promise, shown to the Resolver" {
              let made = promised.Promises |> List.exactlyOne

              Expect.equal
                  (made.Id, made.From, made.Cp, made.Item, made.Open)
                  ("old-tam-1", tamId, 2000, None, true)
                  "open"

              Expect.equal made.For "carrying his nets" "the reason"
          }

          test "a promise is checked like any op" {
              let rejected op = Expect.isNonEmpty (errorsOf stocked op) $"{op}"
              let hostile = fst (apply stocked [ SetAttitude(CharacterId "wolf", Hostile) ])
              Expect.isNonEmpty (errorsOf hostile (PromiseReward(CharacterId "wolf", 100, None, "x"))) "a hostile wolf"
              rejected (PromiseReward(miraId, 100, None, "x"))
              rejected (PromiseReward(tamId, 0, None, "x"))
              rejected (PromiseReward(tamId, 100, Some(ItemId "lamp"), "x"))
              rejected (PromiseReward(tamId, 0, Some(ItemId "mira-rope"), "x"))
              rejected (PromiseReward(tamId, 100, None, " "))
              Expect.isNonEmpty (errorsOf promised (PromiseReward(tamId, 500, None, "more"))) "one open promise each"
              Expect.isEmpty (errorsOf stocked (PromiseReward(tamId, 0, Some(ItemId "lamp"), "x"))) "an item he holds"
          }

          test "a promise the player's words made is refused, and one made by the Resolver is asked about" {
              let puppet =
                  [ { Actor = tamId
                      Intent = "Old Tam promises Mira 500 gp"
                      Kind = Impossible "only the party acts on the player's word" },
                    [ Refused(tamId, "only the party acts on the player's word") ] ]

              let context =
                  { ctx [ 4 ] with
                      Denials = Some(Denials.ofPage stocked puppet) }

              let _, _, rejected = Decide.applyOps context stocked [ PromiseReward(tamId, 50000, None, "nothing") ]

              Expect.stringContains
                  (rejected |> List.exactlyOne |> _.Errors |> List.last)
                  "no promise is made"
                  "refused"

              let ask = askedOn stocked [ promise ] promise |> Option.get
              Expect.equal ask.Gain Legality.Pledge "asked"
              Expect.equal ask.Given "the party Old Tam's promise of 20 gp (for carrying his nets)" "in words"
          }

          test "paying an open promise is not asked and closes it; paying more is asked and closes nothing" {
              let pay = ChangeGold(miraId, 2000)
              Expect.isNone (askedOn promised [ pay ] pay) "the promised coin"
              Expect.isNone (askedOn promised [ ChangeGold(bramId, 1500) ] (ChangeGold(bramId, 1500))) "less"
              let more = ChangeGold(miraId, 2500)
              Expect.isSome (askedOn promised [ more ] more) "more than promised"
              Expect.isSome (askedOn stocked [ pay ] pay) "no promise: asked"

              let paid, events = apply promised [ pay ]
              Expect.contains events (PromiseKept "old-tam-1") "closed"
              Expect.isEmpty (Promises.opened paid) "nothing owed"
              Expect.isSome (askedOn paid [ pay ] pay) "paid once: a second payment is asked"

              let _, overpaid = apply promised [ more ]
              Expect.isFalse (overpaid |> List.exists (fun event -> event = PromiseKept "old-tam-1")) "still open"
          }

          test "a promise is paid by the promised item, or by treasure worth no more than the coin owed" {
              let purse = TransferItem(ItemId "tam-s-purse", Destination "mira")
              Expect.isNone (askedOn promised [ purse ] purse) "his purse of 20 gp pays 20 gp"
              let _, events = apply promised [ purse ]
              Expect.contains events (PromiseKept "old-tam-1") "closed"

              let lamp = TransferItem(ItemId "lamp", Destination "bram")
              Expect.isSome (askedOn promised [ lamp ] lamp) "the lamp was not promised"

              let lampPromised = fst (apply stocked [ PromiseReward(tamId, 0, Some(ItemId "lamp"), "a lamp") ])
              Expect.isNone (askedOn lampPromised [ lamp ] lamp) "the promised lamp"
          } ]
