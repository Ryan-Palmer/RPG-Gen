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

              let purse =
                  Evolve.fold
                      promised
                      [ ItemCreated
                            { shield with
                                Id = ItemId "purse"
                                Name = "Purse"
                                Kind = Treasure 20
                                Holder = HeldBy(CharacterId "old-tam") } ]

              Expect.equal
                  (Payments.fill purse [ TransferItem(ItemId "purse", Destination "mira") ])
                  [ PayPromise(owedId, bramId, 0, [ ItemId "purse" ]) ]
                  "a purse that is the payment"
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
              let sum = sumOf Small

              let third =
                  { world.Characters[bramId] with
                      Id = CharacterId "hild"
                      Name = "Hild" }

              let dog =
                  { third with
                      Id = CharacterId "dog"
                      Name = "Dog"
                      StatBlock = Some "mastiff"
                      Class = None }

              let coin ops =
                  ops
                  |> List.sumBy (function
                      | ChangeGold(_, gold) -> gold
                      | _ -> 0)

              let withDead = [ CharacterCreated third; died miraId ]
              let living = [ ChangeGold(bramId, sum); ChangeGold(third.Id, sum) ]

              for name, more, pay in
                  [ "the two who live", withDead, living
                    "the dead one too", withDead, ChangeGold(miraId, sum) :: living
                    "two heroes with a dog",
                    [ CharacterCreated dog ],
                    [ ChangeGold(miraId, sum); ChangeGold(bramId, sum) ] ] do
                  let pages =
                      [ { start with
                            Events = start.Events @ more } ]

                  let world = Evolve.ofPages pages

                  // Orla is there and named, so the coin may be hers.
                  let settled =
                      JobPaid.settle
                          world
                          (JobPayment.terms pages)
                          Set.empty
                          "It is done, and Orla can see it."
                          ""
                          false
                          (ending first :: pay)

                  Expect.equal (coin settled.Ops) sum $"{name}: the pay once"

                  // Written before the job is done, with nothing else on the page, it is refused as before.
                  let _, _, rejected = Decide.applyOps (context pages "We go on.") world pay
                  Expect.equal rejected.Length pay.Length $"{name}: ahead of the end"

                  // The next page knows that the job has been paid, though a won search may bring coin too.
                  let paid =
                      { ArcTests.blank with
                          Number = 2
                          Input = "Wend, you owe us our pay."
                          Beat = "Wend counts out the coin."
                          Rolls =
                              [ Checked(
                                    bramId,
                                    SkillCheck Investigation,
                                    10,
                                    { Faces = [ 15 ]
                                      Kept = 15
                                      Modifier = 0
                                      Total = 15
                                      Advantage = Normal },
                                    true
                                ) ]
                          Events =
                              pay
                              |> List.choose (function
                                  | ChangeGold(who, gold) -> Some(GoldChanged(who, gold))
                                  | _ -> None) }

                  let given = JobPayment.terms (pages @ [ paid ]) |> List.find (fun terms -> terms.Quest = first)

                  Expect.equal given.Given (coin pay) $"{name}: known as given"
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
