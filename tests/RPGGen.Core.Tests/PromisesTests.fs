/// #245, promises as structure (docs/design/exploit-hunter.md sections 14 and 24): a promise is made by someone here,
/// checked like any op, refused when the player's words made it, asked about when made; paying it with one PayPromise
/// (#251) closes it unasked; loose coin is an ordinary gain; ops are judged in order; a promise lapses.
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

/// Its id.
let private owedId = PromiseId "old-tam-1"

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
        [ test "a new promise takes a number not taken, when only the second of two was carried on (#223)" {
              let second =
                  { List.exactlyOne promised.Promises with
                      Id = PromiseId "old-tam-2"
                      Open = false }

              let after = fst (apply { promised with Promises = [ second ] } [ promise ])
              Expect.equal (after.Promises |> List.map _.Id |> List.distinct |> List.length) 2 "two ids"
          }

          test "someone here promises the party a reward: an open promise, shown to the Resolver" {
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

          test "PayPromise pays an owed promise, unasked, with the parts' own events; loose coin pays nothing" {
              let pay = PayPromise(owedId, miraId, 2000, [])
              Expect.isNone (askedOn promised [ pay ] pay) "the payment is not asked"
              let paid, events = apply promised [ pay ]
              Expect.contains events (GoldChanged(miraId, 2000)) "the coin, as a ChangeGold made it"
              Expect.contains events (PromiseKept owedId) "closed"
              Expect.isEmpty (Promises.opened paid) "nothing owed"

              let loose = ChangeGold(miraId, 2000)
              Expect.isSome (askedOn promised [ loose ] loose) "a loose ChangeGold is an ordinary gain: asked"
              let _, looseEvents = apply promised [ loose ]
              Expect.isFalse (looseEvents |> List.exists _.IsPromiseKept) "and pays nothing"
          }

          test "a second payment of a settled promise is rejected and never asked (the overpay of section 21)" {
              let pay = PayPromise(owedId, miraId, 2000, [])
              let again = PayPromise(owedId, bramId, 2000, [])
              let applied = Decide.applyInOrder (ctx [ 4 ]) promised [ pay; again ]
              Expect.equal (applied.Rejected |> List.map _.Op) [ again ] "rejected"
              Expect.equal (applied.Accepted |> List.map fst) [ pay ] "only the first is accepted"

              Expect.isEmpty
                  (Legality.askedInOrder (Denials.ofPage promised []) applied.Accepted)
                  "nothing to ask: the second is not accepted"

              // A loose second payment is judged after the first, so it is asked (was the known gap, unasked).
              let loose = ChangeGold(bramId, 2000)
              let looseApplied = Decide.applyInOrder (ctx [ 4 ]) promised [ pay; loose ]

              Expect.equal
                  (Legality.askedInOrder (Denials.ofPage promised []) looseApplied.Accepted |> List.map _.Op)
                  [ loose ]
                  "the loose coin is asked"
          }

          test "a payment is checked whole: who pays, who receives, coin, items, no more than owed" {
              let rejected op = Expect.isNonEmpty (errorsOf promised op) $"{op}"
              rejected (PayPromise(owedId, miraId, 2500, []))

              Expect.stringContains
                  (errorsOf promised (PayPromise(owedId, miraId, 2500, [])) |> List.last)
                  "20 gp is owed"
                  "says why"

              rejected (PayPromise(PromiseId "old-tam-2", miraId, 100, []))
              rejected (PayPromise(owedId, tamId, 100, []))
              rejected (PayPromise(owedId, miraId, 0, []))
              rejected (PayPromise(owedId, miraId, -100, []))
              rejected (PayPromise(owedId, miraId, 0, [ ItemId "lamp" ]))
              rejected (PayPromise(owedId, miraId, 0, [ ItemId "mira-rope" ]))
              rejected (PayPromise(owedId, miraId, 0, [ ItemId "tam-s-purse"; ItemId "tam-s-purse" ]))
              Expect.isEmpty (errorsOf promised (PayPromise(owedId, miraId, 0, [ ItemId "tam-s-purse" ]))) "his purse"

              let lampPromised = fst (apply stocked [ PromiseReward(tamId, 0, Some(ItemId "lamp"), "a lamp") ])
              let lampOwed = PromiseId "old-tam-1"
              Expect.isNonEmpty (errorsOf lampPromised (PayPromise(lampOwed, bramId, 100, [ ItemId "lamp" ]))) "no coin"

              Expect.isNonEmpty
                  (errorsOf lampPromised (PayPromise(lampOwed, bramId, 0, [ ItemId "tam-s-purse" ])))
                  "the lamp, not the purse"

              // Paid face to face: the pick-up rule for a party that has just left (#370) is not for promises.
              let left =
                  Decide.applyInOrder
                      (ctx [ 4 ])
                      lampPromised
                      [ MoveParty(LocationId "ledge-cave"); PayPromise(lampOwed, bramId, 0, [ ItemId "lamp" ]) ]

              Expect.hasLength left.Rejected 1 "Tam is not in the cave"

              let _, events = apply lampPromised [ PayPromise(lampOwed, bramId, 0, [ ItemId "lamp" ]) ]
              Expect.contains events (ItemTransferred(ItemId "lamp", HeldBy bramId)) "handed over"
              Expect.contains events (PromiseKept lampOwed) "kept"
          }

          test "a part payment leaves the rest owed; the rest closes the promise" {
              let half who = PayPromise(owedId, who, 1000, [])
              let partly, events = apply promised [ half miraId ]
              Expect.contains events (PromisePaid(owedId, 1000)) "paid in part"
              Expect.equal (Promises.opened partly |> List.map _.Cp) [ 1000 ] "1000 cp still owed"
              let _, rest = apply partly [ half bramId ]
              Expect.contains rest (PromiseKept owedId) "the rest closes it"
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

              let _, events = apply boxed [ PayPromise(owedId, miraId, 0, [ ItemId "coins" ]) ]
              Expect.contains events (PromisePaid(owedId, 500)) "5 gp of the 20 owed, from his satchel"

              Expect.isNonEmpty
                  (errorsOf boxed (PayPromise(owedId, miraId, 0, [ ItemId "pearls" ])))
                  "3 pearls of 10 gp: 30 gp, more than owed"

              Expect.isNonEmpty (errorsOf boxed (PayPromise(owedId, miraId, 0, [ ItemId "pebble" ]))) "worth nothing"

              let _, whole = apply boxed [ PayPromise(owedId, miraId, 1500, [ ItemId "coins" ]) ]
              Expect.contains whole (PromiseKept owedId) "coin and treasure together settle it"
          }

          test "a promise lapses when its promiser dies or the promised item leaves them" {
              let dead = Evolve.fold promised [ LifeChanged(tamId, Dead) ]
              Expect.isEmpty (Promises.opened dead) "the promiser is dead"
              Expect.isNonEmpty (errorsOf dead (PayPromise(owedId, miraId, 2000, []))) "nothing to pay"

              let lampPromised = fst (apply stocked [ PromiseReward(tamId, 0, Some(ItemId "lamp"), "a lamp") ])
              let given = fst (apply lampPromised [ TransferItem(ItemId "lamp", Destination "wolf") ])
              Expect.isEmpty (Promises.opened given) "the lamp went to someone else"
              let destroyed = fst (apply lampPromised [ DestroyItem(ItemId "lamp", "smashed") ])
              Expect.isEmpty (Promises.opened destroyed) "the lamp is destroyed"

              Expect.isEmpty
                  (errorsOf given (PromiseReward(tamId, 500, None, "a new offer")))
                  "a lapsed promise is not open: he may promise again"

              let boxed =
                  fst (apply lampPromised [ gear "Crate" "old-tam"; TransferItem(ItemId "lamp", Destination "crate") ])

              Expect.isNonEmpty (Promises.opened boxed) "in a crate he holds, still his"
          }

          test "ops are judged in order: an item made in an NPC's hands and then handed over is asked (case 1)" {
              let made = gear "Silver Comb" "old-tam"
              let handed = TransferItem(ItemId "silver-comb", Destination "mira")
              let applied = Decide.applyInOrder (ctx [ 4 ]) stocked [ made; handed ]
              let asks = Legality.askedInOrder (Denials.ofPage stocked []) applied.Accepted
              Expect.equal (asks |> List.map _.Op) [ handed ] "asked"
              Expect.stringContains (asks |> List.exactlyOne).Given "which Old Tam holds" "from Old Tam's hands"
          }

          test "a payment is not judged by the page denials: the promise is open, whoever's act was refused (#270)" {
              let rejected actor =
                  let refused =
                      [ { Actor = actor
                          Intent = "Old Tam pays Mira"
                          Kind = Impossible "not theirs to do" },
                        [ Refused(actor, "not theirs to do") ] ]

                  let context =
                      { ctx [ 4 ] with
                          Denials = Some(Denials.ofPage promised refused) }

                  let _, _, rejected = Decide.applyOps context promised [ PayPromise(owedId, miraId, 2000, []) ]
                  rejected

              Expect.isEmpty (rejected tamId) "the words acted for Old Tam"
              Expect.isEmpty (rejected miraId) "Mira's own act was refused"
          }

          test
              "a lapse is recorded once: the promise stays closed if the item comes back, and a new promise can be made" {
              let lampPromised = fst (apply stocked [ PromiseReward(tamId, 0, Some(ItemId "lamp"), "a lamp") ])
              let given, events = apply lampPromised [ TransferItem(ItemId "lamp", Destination "wolf") ]
              Expect.contains events (PromiseLapsed owedId) "recorded"
              Expect.isFalse (given.Promises |> List.exactlyOne).Open "closed"
              let back, again = apply given [ TransferItem(ItemId "lamp", Destination "old-tam") ]
              Expect.isEmpty (Promises.opened back) "the lamp came back, the promise did not"
              Expect.isFalse (again |> List.exists _.IsPromiseLapsed) "recorded only once"
              let _, newer = apply back [ PromiseReward(tamId, 500, None, "a new offer") ]
              Expect.isTrue (newer |> List.exists _.IsPromiseMade) "a second promise"

              // A death outside the ops (a fight) is recorded by the next op the rules accept.
              let dead = Evolve.fold promised [ LifeChanged(tamId, Dead) ]
              let _, later = apply dead [ SetFact("tide", "high") ]
              Expect.contains later (PromiseLapsed owedId) "recorded at the next op"
          }

          test "a promise's events replay: made, paid in part, then kept" {
              let _, made = apply stocked [ promise ]
              let paid, part = apply (Evolve.fold stocked made) [ PayPromise(owedId, miraId, 500, []) ]
              let _, rest = apply paid [ PayPromise(owedId, bramId, 1500, []) ]
              let replayed = Evolve.fold stocked (made @ part @ rest)
              Expect.isEmpty (Promises.opened replayed) "kept"

              Expect.equal
                  (replayed.Promises |> List.map (fun promise -> promise.Cp, promise.Open))
                  [ 1500, false ]
                  "1500 cp was left when it closed"
          } ]
