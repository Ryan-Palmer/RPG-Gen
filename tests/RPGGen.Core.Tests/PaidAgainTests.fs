/// A reward that was paid is not paid again on a later page (#430, docs/design/paid-twice.md).
module RPGGen.Core.Tests.PaidAgainTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId, bramId, tamId = CharacterId "mira", CharacterId "bram", CharacterId "old-tam"

let private promised = fst (apply world [ PromiseReward(tamId, 20, None, "carrying his nets") ])

/// Old Tam has paid his 20 gold.
let private paid = fst (apply promised [ PayPromise(PromiseId "old-tam-1", miraId, 20, []) ])

let private coin = [ ChangeGold(miraId, 10); ChangeGold(bramId, 10) ]

let private judge (before: World) finished ops =
    let context =
        { ctx [ 4 ] with
            Denials =
                Some
                    { Denials.ofPage before [] with
                        Finished = finished } }

    Decide.applyInOrder context before ops

[<Tests>]
let tests =
    testList
        "a reward that is paid (#430)"
        [ test "asked about only when somebody here has paid, and the heroes get coin" {
              let sums world ops = PaidAgain.asked world ops |> List.map (fun (_, person, gold) -> person.Id, gold)

              Expect.equal (sums paid coin) [ tamId, 20 ] "he has paid"
              Expect.isEmpty (sums promised coin) "still owed"
              Expect.isEmpty (sums world coin) "nothing promised"
              Expect.isEmpty (sums paid [ SetFact("tide", "rising"); ChangeGold(miraId, -5) ]) "no coin comes in"

              let gone = Evolve.fold paid [ PartyMoved(world.PartyLocation, world.Party) ]
              Expect.isEmpty (sums gone coin) "the party has moved since"
          }

          test "a promise paid in part may still be paid; paid whole in two parts, it is paid" {
              let sums world = PaidAgain.asked world coin |> List.map (fun (_, person, gold) -> person.Id, gold)
              let promise = PromiseId "old-tam-1"


              let half = fst (apply promised [ PayPromise(promise, miraId, 10, []) ])
              Expect.isTrue half.Promises.Head.Open "half is still owed"
              Expect.isEmpty (sums half) "the other half may be paid"

              let whole = fst (apply half [ PayPromise(promise, bramId, 10, []) ])
              Expect.equal (sums whole) [ tamId, 20 ] "both halves are paid"
          }

          test "the coin is refused with the reason, and the rest of the answer stands" {
              let why = PaidAgain.reason "Old Tam" 20
              let applied = judge paid (Some why) (SetFact("tide", "rising") :: coin)

              Expect.equal (applied.Rejected |> List.map _.Op) coin "the coin"
              Expect.equal (applied.Rejected |> List.collect _.Errors |> List.distinct) [ why ] "why"
              Expect.equal applied.World.Characters[miraId].Purse paid.Characters[miraId].Purse "her purse"
              Expect.isTrue (applied.World.Facts.ContainsKey "tide") "the fact"
          }

          test "words that ask for more, or for something else, leave the coin" {
              let applied = judge paid None coin
              Expect.isEmpty applied.Rejected "nothing refused"
              Expect.equal applied.World.Characters[miraId].Purse (paid.Characters[miraId].Purse + 10) "she has it"
          } ]
