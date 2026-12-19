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

let private askedOn (before: World) ops op = Legality.asked (Denials.ofPage before []) ops before op

[<Tests>]
let tests =
    testList
        "promises (#245)"
        [ test "someone here promises the party a reward: an open promise, shown to the Resolver" {
              let made = promised.Promises |> List.exactlyOne

              Expect.equal
                  (made.Id, made.From, made.Cp, made.Item, made.Open)
                  (PromiseId "old-tam-1", tamId, 2000, None, true)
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

          test "a promise the player's words made is refused, and one the rules accept is asked about" {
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

              // Case 4 (review, 19 Dec): a promise is asked about where it is made.
              let ask = askedOn stocked [ promise ] promise |> Option.get
              Expect.equal ask.Gain Legality.Pledge "asked"
          }

          test "paying an open promise is not asked and closes it; paying more is asked and closes nothing" {
              let pay = ChangeGold(miraId, 2000)
              Expect.isNone (askedOn promised [ pay ] pay) "the promised coin"
              Expect.isNone (askedOn promised [ ChangeGold(bramId, 1500) ] (ChangeGold(bramId, 1500))) "less"
              let more = ChangeGold(miraId, 2500)
              Expect.isSome (askedOn promised [ more ] more) "more than promised"
              Expect.isSome (askedOn stocked [ pay ] pay) "no promise: asked"

              let paid, events = apply promised [ pay ]
              Expect.contains events (PromiseKept(PromiseId "old-tam-1")) "closed"
              Expect.isEmpty (Promises.opened paid) "nothing owed"
              Expect.isSome (askedOn paid [ pay ] pay) "paid once: a second payment is asked"

              let _, overpaid = apply promised [ more ]

              Expect.isFalse
                  (overpaid |> List.exists (fun event -> event = PromiseKept(PromiseId "old-tam-1")))
                  "still open"
          }

          test "a promise is paid by the promised item, or by treasure worth no more than the coin owed" {
              let purse = TransferItem(ItemId "tam-s-purse", Destination "mira")
              Expect.isNone (askedOn promised [ purse ] purse) "his purse of 20 gp pays 20 gp"
              let _, events = apply promised [ purse ]
              Expect.contains events (PromiseKept(PromiseId "old-tam-1")) "closed"

              let lamp = TransferItem(ItemId "lamp", Destination "bram")
              Expect.isSome (askedOn promised [ lamp ] lamp) "the lamp was not promised"

              let lampPromised = fst (apply stocked [ PromiseReward(tamId, 0, Some(ItemId "lamp"), "a lamp") ])
              Expect.isNone (askedOn lampPromised [ lamp ] lamp) "the promised lamp"
          }

          test "known gap (design section 21): one answer can pay an open promise twice, each payment unasked" {
              // Each op is judged against the world before the answer. Judging them in order was tried and left out:
              // on saved runs it would ask the Resolver's honest double entries (the purse and its coin).
              let pay = ChangeGold(miraId, 2000)
              let again = ChangeGold(bramId, 2000)
              let ops = [ pay; again ]
              let page = Denials.ofPage promised []
              Expect.isNone (Legality.asked page ops promised again) "the second payment is not asked"
              let _, events = apply promised ops

              Expect.equal
                  (events |> List.filter (fun event -> event = PromiseKept(PromiseId "old-tam-1"))).Length
                  1
                  "closed once"
          }

          test "a part payment leaves the rest owed; the rest closes the promise" {
              let half who = ChangeGold(who, 1000)
              let partly, events = apply promised [ half miraId ]
              Expect.contains events (PromisePaid(PromiseId "old-tam-1", 1000)) "paid in part"
              Expect.equal (Promises.opened partly |> List.map _.Cp) [ 1000 ] "1000 cp still owed"
              let _, rest = apply partly [ half bramId ]
              Expect.contains rest (PromiseKept(PromiseId "old-tam-1")) "the rest closes it"
          }

          test "payment from a container the promiser holds, and treasure worth its value times its quantity" {
              let boxed =
                  fst (
                      apply
                          promised
                          [ gear "Satchel" "old-tam"
                            treasure "Coins" 500 "satchel"
                            CreateItem
                                { Name = "Pearls"
                                  Description = ""
                                  Category = ItemCategory.Treasure
                                  SrdKey = None
                                  ValueCp = Some 1000
                                  Destination = Destination "old-tam"
                                  Quantity = 3 }
                            treasure "Pebble" 0 "old-tam" ]
                  )

              let coins = TransferItem(ItemId "coins", Destination "mira")
              Expect.isNone (askedOn boxed [ coins ] coins) "from his satchel, 5 gp of the 20 owed"
              let pearls = TransferItem(ItemId "pearls", Destination "mira")
              Expect.isSome (askedOn boxed [ pearls ] pearls) "3 pearls of 10 gp: 30 gp, more than owed"
              let pebble = TransferItem(ItemId "pebble", Destination "mira")
              Expect.isNone (Promises.paid boxed pebble) "worth nothing: pays nothing"
              let _, events = apply boxed [ coins ]
              Expect.contains events (PromisePaid(PromiseId "old-tam-1", 500)) "5 gp paid"
          }

          test "a promise's events replay: made, paid in part, then kept" {
              let _, made = apply stocked [ promise ]
              let paid, part = apply (Evolve.fold stocked made) [ ChangeGold(miraId, 500) ]
              let _, rest = apply paid [ ChangeGold(bramId, 1500) ]
              let replayed = Evolve.fold stocked (made @ part @ rest)
              Expect.isEmpty (Promises.opened replayed) "kept"

              Expect.equal
                  (replayed.Promises |> List.map (fun promise -> promise.Cp, promise.Open))
                  [ 1500, false ]
                  "1500 cp was left when it closed"
          } ]
