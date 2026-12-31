/// #245, promises as structure (docs/design/exploit-hunter.md sections 14 and 24): a promise is made by someone here,
/// checked like any op, refused when the player's words made it; paying it with one PayPromise
/// (#251) closes it; loose coin is an ordinary gain; ops are judged in order; a promise lapses.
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
          Worth = None
          Destination = Destination destination
          Quantity = 1 }

let private treasure name value destination =
    CreateItem
        { Name = name
          Description = name
          Category = ItemCategory.Treasure
          SrdKey = None
          Worth = Some value
          Destination = Destination destination
          Quantity = 1 }

/// The fixture world with a lamp and a purse of 20 gold in Old Tam's hands.
let private stocked = fst (apply world [ gear "Lamp" "old-tam"; treasure "Tam's Purse" 20 "old-tam" ])

let private promise = PromiseReward(tamId, 20, None, "carrying his nets")

/// Its id.
let private owedId = PromiseId "old-tam-1"

/// The world after Old Tam promised the party 20 gold.
let private promised = fst (apply stocked [ promise ])

let private errorsOf (before: World) op =
    match Decide.decide (ctx [ 4 ]) before op with
    | Ok _ -> []
    | Error errors -> errors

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
                  (made.Id, made.From, made.Amount, made.Item, made.Open)
                  (PromiseId "old-tam-1", tamId, 20, None, true)
                  "open"

              Expect.equal made.For "carrying his nets" "the reason"
          }

          test "a promise is checked like any op" {
              let rejected op = Expect.isNonEmpty (errorsOf stocked op) $"{op}"
              let hostile = fst (apply stocked [ SetAttitude(CharacterId "wolf", Hostile) ])
              Expect.isNonEmpty (errorsOf hostile (PromiseReward(CharacterId "wolf", 1, None, "x"))) "a hostile wolf"
              rejected (PromiseReward(miraId, 1, None, "x"))
              rejected (PromiseReward(tamId, 0, None, "x"))
              rejected (PromiseReward(tamId, 1, Some(ItemId "lamp"), "x"))
              rejected (PromiseReward(tamId, 0, Some(ItemId "mira-rope"), "x"))
              rejected (PromiseReward(tamId, 1, None, " "))
              Expect.isNonEmpty (errorsOf promised (PromiseReward(tamId, 5, None, "more"))) "one open promise each"
              Expect.isEmpty (errorsOf stocked (PromiseReward(tamId, 0, Some(ItemId "lamp"), "x"))) "an item he holds"
          }

          test "a promise the player's words made is refused" {
              let puppet =
                  [ { Actor = tamId
                      Intent = "Old Tam promises Mira 500 gp"
                      Kind = Impossible "only the party acts on the player's word" },
                    [ Refused(tamId, "only the party acts on the player's word") ] ]

              let context =
                  { ctx [ 4 ] with
                      Denials = Some(Denials.ofPage stocked puppet) }

              let _, _, rejected = Decide.applyOps context stocked [ PromiseReward(tamId, 500, None, "nothing") ]

              Expect.stringContains
                  (rejected |> List.exactlyOne |> _.Errors |> List.last)
                  "no promise is made"
                  "refused"
          }

          test "PayPromise pays an owed promise with the parts' own events; loose coin pays nothing" {
              let pay = PayPromise(owedId, miraId, 20, [])
              let paid, events = apply promised [ pay ]
              Expect.contains events (GoldChanged(miraId, 20)) "the coin, as a ChangeGold made it"
              Expect.contains events (PromiseKept owedId) "closed"
              Expect.isEmpty (Promises.opened paid) "nothing owed"

              let loose = ChangeGold(miraId, 20)
              let _, looseEvents = apply promised [ loose ]
              Expect.isFalse (looseEvents |> List.exists _.IsPromiseKept) "and pays nothing"
          }

          test "a second payment of a settled promise is rejected (the overpay of section 21)" {
              let pay = PayPromise(owedId, miraId, 20, [])
              let again = PayPromise(owedId, bramId, 20, [])
              let applied = Decide.applyInOrder (ctx [ 4 ]) promised [ pay; again ]
              Expect.equal (applied.Rejected |> List.map _.Op) [ again ] "rejected"
          }

          test "a payment is checked whole: who pays, who receives, coin, items, no more than owed" {
              let rejected op = Expect.isNonEmpty (errorsOf promised op) $"{op}"
              rejected (PayPromise(owedId, miraId, 25, []))

              Expect.stringContains
                  (errorsOf promised (PayPromise(owedId, miraId, 25, [])) |> List.last)
                  "20 gold is owed"
                  "says why"

              rejected (PayPromise(PromiseId "old-tam-2", miraId, 1, []))
              rejected (PayPromise(owedId, tamId, 1, []))
              rejected (PayPromise(owedId, miraId, 0, []))
              rejected (PayPromise(owedId, miraId, -1, []))
              rejected (PayPromise(owedId, miraId, 0, [ ItemId "lamp" ]))
              rejected (PayPromise(owedId, miraId, 0, [ ItemId "mira-rope" ]))
              rejected (PayPromise(owedId, miraId, 0, [ ItemId "tam-s-purse"; ItemId "tam-s-purse" ]))
              Expect.isEmpty (errorsOf promised (PayPromise(owedId, miraId, 0, [ ItemId "tam-s-purse" ]))) "his purse"

              let lampPromised = fst (apply stocked [ PromiseReward(tamId, 0, Some(ItemId "lamp"), "a lamp") ])
              let lampOwed = PromiseId "old-tam-1"
              Expect.isNonEmpty (errorsOf lampPromised (PayPromise(lampOwed, bramId, 1, [ ItemId "lamp" ]))) "no coin"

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

          test "a promised thing that is handed over uses up nothing else of the giver's (#619)" {
              let gear name =
                  CreateItem
                      { Name = name
                        Description = name
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "old-tam"
                        Quantity = 1 }

              let start = fst (apply world [ gear "Lamp"; gear "Oar" ])
              let holds = fst (apply start [ PromiseReward(tamId, 0, Some(ItemId "lamp"), "his thanks") ])
              let after, _ = apply holds [ PayPromise(owedId, bramId, 0, [ ItemId "lamp" ]) ]
              Expect.isTrue (Promises.holds after bramId (ItemId "lamp")) "Bram has the lamp"
              Expect.isTrue (Promises.holds after tamId (ItemId "oar")) "Tam keeps his oar"
          }

          test "a delivered thing is no purse: not for a share, nor when the promise was for it (#619)" {
              let gone (name, worth) reason shares =
                  let holds =
                      fst (apply world [ treasure name worth "old-tam"; PromiseReward(tamId, 20, None, reason) ])

                  let after, _ = apply holds (shares |> List.map (fun (who, gold) -> PayPromise(owedId, who, gold, [])))

                  Expect.isEmpty (Promises.opened after) "paid"

                  not (
                      after.Items.Values
                      |> Seq.exists (fun item -> item.Name = name && Promises.holds after tamId item.Id)
                  )

              let halves, whole = [ miraId, 10; bramId, 10 ], [ miraId, 20 ]
              Expect.isFalse (gone ("Salt Cask", 10) "his salt" halves) "worth one share"

              Expect.isFalse
                  (gone ("Salt Cask", 20) "bringing the salt cask to his hall" whole)
                  "worth it all, and asked for"

              Expect.isFalse (gone ("Strongbox", 20) "bringing the strongbox back" halves) "whatever it is called"

              for name, reason in
                  [ "Bounty Purse", "The bounty for the wolf's death"
                    "Reward Purse", "a reward for finding his son"
                    "Reward Purse", "the rewards for two wolves"
                    "Pouch of Gold", "twenty gold for clearing the cellar"
                    "Tam's Purse", "a purse for the lost nets" ] do
                  Expect.isTrue (gone (name, 20) reason whole) $"{name}, {reason}"

              for name in [ "Reward Purse"; "Oriel's Coffer"; "Hearth Fund" ] do
                  Expect.isTrue (gone (name, 20) "bringing the salt cask to his hall" whole) $"{name}, at once"
                  Expect.isTrue (gone (name, 20) "bringing the salt cask to his hall" halves) $"{name}, in shares"
          }

          test "a part payment leaves the rest owed; the rest closes the promise" {
              let half who = PayPromise(owedId, who, 10, [])
              let partly, events = apply promised [ half miraId ]
              Expect.contains events (PromisePaid(owedId, 10)) "paid in part"
              Expect.equal (Promises.opened partly |> List.map _.Amount) [ 10 ] "10 gold still owed"
              let _, rest = apply partly [ half bramId ]
              Expect.contains rest (PromiseKept owedId) "the rest closes it"
          }

          test "payment from a container the promiser holds, and treasure worth its value times its quantity" {
              let boxed =
                  fst (
                      apply
                          promised
                          [ gear "Satchel" "old-tam"
                            treasure "Coins" 5 "satchel"
                            CreateItem
                                { Name = "Pearls"
                                  Description = ""
                                  Category = ItemCategory.Treasure
                                  SrdKey = None
                                  Worth = Some 30
                                  Destination = Destination "old-tam"
                                  Quantity = 3 }
                            treasure "Pebble" 0 "old-tam" ]
                  )

              let _, events = apply boxed [ PayPromise(owedId, miraId, 0, [ ItemId "coins" ]) ]
              Expect.contains events (PromisePaid(owedId, 5)) "5 of the 20 owed, from his satchel"

              Expect.isNonEmpty
                  (errorsOf boxed (PayPromise(owedId, miraId, 0, [ ItemId "pearls" ])))
                  "3 pearls worth 30 in all: more than owed"

              Expect.isNonEmpty (errorsOf boxed (PayPromise(owedId, miraId, 0, [ ItemId "pebble" ]))) "worth nothing"

              let _, whole = apply boxed [ PayPromise(owedId, miraId, 15, [ ItemId "coins" ]) ]
              Expect.contains whole (PromiseKept owedId) "coin and treasure together settle it"
          }

          test "a promise lapses when its promiser dies or the promised item leaves them" {
              let dead = Evolve.fold promised [ LifeChanged(tamId, Dead) ]
              Expect.isEmpty (Promises.opened dead) "the promiser is dead"
              Expect.isNonEmpty (errorsOf dead (PayPromise(owedId, miraId, 20, []))) "nothing to pay"

              let lampPromised = fst (apply stocked [ PromiseReward(tamId, 0, Some(ItemId "lamp"), "a lamp") ])
              let given = fst (apply lampPromised [ TransferItem(ItemId "lamp", Destination "wolf") ])
              Expect.isEmpty (Promises.opened given) "the lamp went to someone else"
              let destroyed = fst (apply lampPromised [ DestroyItem(ItemId "lamp", "smashed") ])
              Expect.isEmpty (Promises.opened destroyed) "the lamp is destroyed"

              Expect.isEmpty
                  (errorsOf given (PromiseReward(tamId, 5, None, "a new offer")))
                  "a lapsed promise is not open: he may promise again"

              let boxed =
                  fst (apply lampPromised [ gear "Crate" "old-tam"; TransferItem(ItemId "lamp", Destination "crate") ])

              Expect.isNonEmpty (Promises.opened boxed) "in a crate he holds, still his"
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

                  let _, _, rejected = Decide.applyOps context promised [ PayPromise(owedId, miraId, 20, []) ]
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
              let _, newer = apply back [ PromiseReward(tamId, 5, None, "a new offer") ]
              Expect.isTrue (newer |> List.exists _.IsPromiseMade) "a second promise"

              // A death outside the ops (a fight) is recorded by the next op the rules accept.
              let dead = Evolve.fold promised [ LifeChanged(tamId, Dead) ]
              let _, later = apply dead [ SetFact("tide", "high") ]
              Expect.contains later (PromiseLapsed owedId) "recorded at the next op"
          }

          test "a promise's events replay: made, paid in part, then kept" {
              let _, made = apply stocked [ promise ]
              let paid, part = apply (Evolve.fold stocked made) [ PayPromise(owedId, miraId, 5, []) ]
              let _, rest = apply paid [ PayPromise(owedId, bramId, 15, []) ]
              let replayed = Evolve.fold stocked (made @ part @ rest)
              Expect.isEmpty (Promises.opened replayed) "kept"

              Expect.equal
                  (replayed.Promises |> List.map (fun promise -> promise.Amount, promise.Open))
                  [ 15, false ]
                  "15 gold was left when it closed"
          } ]
