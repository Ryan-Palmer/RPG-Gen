/// #287, #490, a price is an entry of its own (docs/design/price-or-offer.md): it moves nothing, and a promise of the same
/// sum by the same person goes with no repair.
module RPGGen.Core.Tests.PriceTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira = CharacterId "mira"
let private tam = CharacterId "old-tam"

/// The answer judged as a page's is.
let private page ops =
    Decide.applyInOrder
        { ctx [ 4 ] with
            Denials = Some(Denials.ofPage world []) }
        world
        ops

let private asks = NamePrice(Some tam, 3, "a ride round the point")
let private promises gold = PromiseReward(tam, gold, None, "a ride round the point")

let private isPromise (event: Event) = event.IsPromiseMade

[<Tests>]
let tests =
    testList
        "a price named (#287, #490)"
        [ test "a price is kept as a fact and moves no coin" {
              let applied = page [ asks ]

              Expect.equal
                  applied.Events
                  [ FactSet("price-old-tam-a-ride-round-the-point", "Old Tam asks 3 gold: a ride round the point") ]
                  "only the fact"

              Expect.isEmpty applied.Rejected "nothing to repair"
          }
          test "a seller who is not in the state has a price too" {
              Expect.equal
                  (page [ NamePrice(None, 5, "a boat for the day") ]).Events
                  [ FactSet("price-a-boat-for-the-day", "the price is 5 gold: a boat for the day") ]
                  "no name"
          }
          test "a promise of the same sum by the same person goes, in either order, with no repair" {
              for ops in [ [ asks; promises 3 ]; [ promises 3; asks ] ] do
                  let applied = page ops
                  Expect.isFalse (applied.Events |> List.exists isPromise) "no promise"
                  Expect.isEmpty applied.Rejected "nothing to repair"
          }
          test "a promise of another sum beside a price stands, and so does one with no price" {
              for ops in [ [ asks; promises 5 ]; [ promises 3 ] ] do
                  Expect.isTrue ((page ops).Events |> List.exists isPromise) "an offer"
          }
          test "asking the price and buying keeps the charge" {
              let applied = page [ asks; ChangeGold(mira, -3) ]
              Expect.contains applied.Events (GoldChanged(mira, -3)) "paid"
          }
          test "a price of nothing is dropped, not repaired" {
              let applied = page [ NamePrice(Some tam, 0, "a ride"); NamePrice(Some tam, 2, " ") ]
              Expect.isEmpty applied.Events "nothing kept"
              Expect.isEmpty applied.Rejected "nothing to repair"
          }
          test "a long price has a key that fits" {
              match (page [ NamePrice(Some tam, 3, String.replicate 20 "waiting ") ]).Events with
              | [ FactSet(key, _) ] -> Expect.isTrue (Slug.isValid key) key
              | events -> failtest $"{events}"
          } ]
