/// The coin of the heroes' purse shared out by the player's words (docs/design/split-purse.md).
module RPGGen.Core.Tests.SplitPurseTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId, bramId, jornId = CharacterId "mira", CharacterId "bram", CharacterId "jorn"

let private purse =
    { Id = ItemId "bandit-s-purse"
      Name = "Bandit's Purse"
      Kind = Treasure 15
      Description = "A small leather pouch."
      Holder = HeldBy bramId
      Quantity = 1
      Tags = Set.empty }

let private jorn life attitude =
    CharacterCreated
        { world.Characters[miraId] with
            Id = jornId
            Name = "Jorn"
            Kind = NonPlayer
            Attitude = attitude
            Life = life }

let private withAll events = Evolve.fold world events
let private words = "Bram counts what is in the pouch and we split it."
let private isAsked world ops = (SplitPurse.asked world words ops).IsSome
let private here = InLocation world.PartyLocation

[<Tests>]
let tests =
    testList
        "Split purse"
        [ test "a purse that a hero has is asked about when nobody is paid" {
              let held = withAll [ ItemCreated purse ]
              Expect.isTrue (isAsked held []) "no op"
              Expect.isTrue (isAsked held [ TransferItem(purse.Id, Destination "here") ]) "put down"
              Expect.isTrue (isAsked held [ TransferItem(purse.Id, Destination "mira") ]) "to another hero"
              Expect.isFalse (isAsked held [ ChangeGold(miraId, 7); ChangeGold(bramId, 7) ]) "paid already"
              Expect.isFalse (isAsked world []) "no purse"
          }

          test "a purse that is somebody else's is not" {
              let asks why expected events = Expect.equal (isAsked (withAll events) []) expected why
              let lies = { purse with Holder = here }
              asks "Old Tam is here" false [ ItemCreated lies ]
              let alone = LifeChanged(CharacterId "old-tam", Dead)
              asks "lies here, nobody by but a wolf" true [ alone; ItemCreated lies ]
              asks "somebody is here" false [ alone; jorn Alive Friendly; ItemCreated lies ]
              asks "only a dead man" true [ alone; jorn Dead Friendly; ItemCreated lies ]
              asks "on his body" true [ alone; jorn Dead Friendly; ItemCreated { purse with Holder = HeldBy jornId } ]
              asks "in his hand" false [ alone; jorn Alive Hostile; ItemCreated { purse with Holder = HeldBy jornId } ]
              asks "named after him" false [ jorn Alive Friendly; ItemCreated { purse with Name = "Jorn's Purse" } ]
              asks "an enemy's" true [ jorn Alive Hostile; ItemCreated { purse with Name = "Jorn's Purse" } ]

              let bound = ConditionAdded(jornId, Restrained, None)

              asks
                  "a prisoner's"
                  true
                  [ jorn Alive Indifferent; bound; ItemCreated { purse with Name = "Jorn's Purse" } ]

              asks
                  "a locket"
                  false
                  [ ItemCreated
                        { purse with
                            Name = "Silver Locket"
                            Description = "" } ]

              asks "a keepsake" false [ ItemCreated { purse with Kind = Treasure 1 } ]

              let given = [ jorn Alive Hostile; ItemCreated purse ]

              Expect.isFalse (isAsked (withAll given) [ TransferItem(purse.Id, Destination "jorn") ]) "given away whole"

              let owed =
                  { Id = PromiseId "p"
                    From = miraId
                    Amount = 0
                    Item = Some purse.Id
                    For = "help"
                    Made = world.Clock
                    Open = true }

              asks "promised" false [ ItemCreated purse; PromiseMade owed ]
          }

          test "of two purses only the one that the words name" {
              let two =
                  withAll
                      [ ItemCreated purse
                        ItemCreated
                            { purse with
                                Id = ItemId "hoard"
                                Name = "Goblin Hoard" } ]

              Expect.isNone (SplitPurse.asked two words []) "either"
              let named = SplitPurse.asked two "We split the hoard." []
              Expect.equal (named |> Option.map _.Name) (Some "Goblin Hoard") "the hoard"
          }

          test "equal shares with the rest to the first, or all to the one whom the words name" {
              let held = withAll [ ItemCreated purse ]
              let pays said answer = SplitPurse.payout held said purse answer |> Option.map _.Shares
              Expect.equal (pays words (Some "EVERY")) (Some [ miraId, 8; bramId, 7 ]) "15 for two"
              Expect.equal (pays "Bram empties the pouch into his own." (Some "ONE")) (Some [ bramId, 15 ]) "Bram"
              Expect.isNone (pays "Bram and Mira look; she takes it all." (Some "ONE")) "which one is in doubt"
              Expect.isNone (pays "I take it all." (Some "ONE")) "nobody named"
              Expect.isNone (pays words (Some "NO")) "no"
              Expect.isNone (pays words (Some "OTHER")) "a part goes to somebody else"
              Expect.isNone (pays words None) "no clear answer"

              let little = { purse with Kind = Treasure 2 }

              let three =
                  { withAll [ ItemCreated little ] with
                      Party = [ miraId; bramId; jornId ] }

              let three = Evolve.fold three [ jorn Alive Friendly ]
              let shares = SplitPurse.payout three words little (Some "EVERY") |> Option.map _.Shares
              Expect.equal shares (Some [ miraId, 2 ]) "too little to go round"
          }

          test "the coin is paid and the purse is gone, wherever the answer put it" {
              let held = withAll [ ItemCreated purse ]
              let payout = SplitPurse.payout held words purse (Some "EVERY")
              let settle = SplitPurse.settle held payout

              let paid =
                  [ GoldChanged(miraId, 8); GoldChanged(bramId, 7); ItemDestroyed(purse.Id, FoundCoin.takenOut) ]

              Expect.equal (settle []) paid "no event"
              Expect.equal (settle [ ItemTransferred(purse.Id, here) ]) paid "put down"
              Expect.equal (settle [ ItemDestroyed(purse.Id, "emptied") ]) paid "used up"
              let already = [ GoldChanged(miraId, 5) ]
              Expect.equal (settle already) already "coin moved after all"
              Expect.equal (SplitPurse.settle held None []) [] "nothing to pay"
          }

          test "a clear answer in both orders" {
              let odds word share = Some(Map [ word, share; "NO", 1.0 - share ])
              Expect.equal (SplitPurse.verdict [ odds "EVERY" 0.95; odds "EVERY" 0.93 ]) (Some "EVERY") "clear"
              Expect.isNone (SplitPurse.verdict [ odds "EVERY" 0.95; odds "EVERY" 0.8 ]) "one in doubt"
              Expect.isNone (SplitPurse.verdict [ odds "EVERY" 0.95; None ]) "a call that failed"
          } ]
