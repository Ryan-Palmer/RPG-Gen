/// A dead hero stays in the party, and nothing is handed to them or counted for them (docs/design/growth-read.md).
module RPGGen.Core.Tests.FallenTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture
open RPGGen.Core.Tests.JobCoinTests

let private died who = LifeChanged(who, Dead)

/// Old Tam promised them 20 gold, and Mira, the first of the party, has died.
let private promised =
    let made = fst (apply world [ PromiseReward(CharacterId "old-tam", 20, None, "carrying his nets") ])

    Evolve.fold made [ died miraId ]

let private owedId = PromiseId "old-tam-1"

[<Tests>]
let tests =
    testList
        "a dead hero of the party"
        [ test "takes no promised coin" {
              let paid shares = Payments.fill promised [ KeepPromise(owedId, true, shares) ]
              let bramTakes = [ PayPromise(owedId, bramId, 20, []) ]
              Expect.equal (paid []) bramTakes "nobody named"
              Expect.equal (paid [ { Member = miraId; Amount = 20 } ]) bramTakes "the dead one named"

              Expect.equal
                  (paid [ { Member = miraId; Amount = 10 }; { Member = bramId; Amount = 10 } ])
                  bramTakes
                  "a share each"

              let part = [ { Member = miraId; Amount = 5 }; { Member = bramId; Amount = 5 } ]

              Expect.equal
                  (Payments.fill promised [ KeepPromise(owedId, false, part) ])
                  [ PayPromise(owedId, bramId, 10, []) ]
                  "nothing of a part is lost"
          }

          test "is not handed what the party is to carry for a job" {
              let start = Evolve.ofPages [ town [ jobOf "h1" wend Small first ] ]

              let parcel =
                  { shield with
                      Id = ItemId "parcel"
                      Name = "Parcel"
                      Holder = HeldBy wend }

              let now = Evolve.fold start [ ItemCreated parcel; died miraId ]
              let offer = hook "h2" wend Small None

              let carrying =
                  { offer with
                      Place = offer.Place |> Option.map (fun place -> { place with Carried = Some parcel.Id }) }

              Expect.contains
                  (SideQuests.take now 1 carrying)
                  (ItemTransferred(parcel.Id, HeldBy bramId))
                  "the living one has it"
          }

          test "is no taker when a job's whole pay is written for each hero" {
              let start = both Small

              let alone =
                  { start with
                      Events = start.Events @ [ died miraId ] }

              let page, _ = play [ alone ] "We are done, Wend." [ ending first; ChangeGold(bramId, sumOf Small) ]
              Expect.equal (coin page) (sumOf Small) "one hero left: the pay once"

              let third =
                  { world.Characters[bramId] with
                      Id = CharacterId "hild"
                      Name = "Hild" }

              let three =
                  { start with
                      Events = start.Events @ [ CharacterCreated third; died miraId ] }

              let each = [ ChangeGold(bramId, sumOf Small); ChangeGold(third.Id, sumOf Small) ]

              let settled =
                  JobPaid.settle
                      (Evolve.ofPages [ three ])
                      (JobPayment.terms [ three ])
                      Set.empty
                      "It is done, and Orla can see it."
                      false
                      (ending first :: each)

              let paid =
                  settled.Ops
                  |> List.sumBy (function
                      | ChangeGold(_, gold) -> gold
                      | _ -> 0)

              Expect.equal paid (sumOf Small) "two left: the pay once, though Orla is there to be thanked"
          }

          test "does not make a skeleton fair to the casters who are left" {
              let casters =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.map (fun id one -> if id = bramId then { one with Class = Some "wizard" } else one) }

              Expect.isTrue (Dangers.suits casters (Some "skeleton")) "with the rogue it is fair"

              Expect.isFalse
                  (Dangers.suits (Evolve.fold casters [ died miraId ]) (Some "skeleton"))
                  "without her it is not"
          } ]
