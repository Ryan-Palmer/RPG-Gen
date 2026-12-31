/// Coin that the answer moves once too often, or once too little (docs/design/coin-again.md).
module RPGGen.Core.Tests.CoinOnceTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId, bramId = CharacterId "mira", CharacterId "bram"
let private jorn, tobias = CharacterId "jorn", CharacterId "tobias"

let private person id name joined =
    { world.Characters[miraId] with
        Id = id
        Name = name
        Kind = NonPlayer
        Attitude = Friendly
        Joined = joined }

let private owed =
    { Id = PromiseId "tobias-1"
      From = tobias
      Amount = 15
      Item = None
      For = "the crutch"
      Made = world.Clock
      Open = true }

/// Jorn the Ferryman goes with the party; Tobias is only here, and owes them 15.
let private before =
    { Evolve.fold world [ CharacterCreated(person tobias "Tobias" None); PromiseMade owed ] with
        Party = world.Party @ [ jorn ] }
    |> fun world ->
        { world with
            Characters = world.Characters.Add(jorn, person jorn "Jorn the Ferryman" (Some world.Clock)) }

let private coin who gold = ChangeGold(who, gold)

/// The answer without repeats, when its beat says this.
let private onceTold told said ops expected = Expect.equal (fst (CoinOnce.repeated before said told ops)) expected said

let private once said = onceTold "They agree." said
let private stays said ops = once said ops ops

let private does who intent =
    { Actor = who
      Intent = intent
      Kind = NoRoll "ordinary" }

let private gives acts ops expected why = Expect.equal (CoinOnce.toCompanion before acts ops) expected why

[<Tests>]
let tests =
    testList
        "Coin once"
        [ test "one payment written twice is taken once" {
              let paid = coin miraId -3
              let said = "\"I'll give you three gold for the room and three bowls of stew,\" says Mira."
              once said [ paid; paid ] [ paid ]
              once "Mira pays two gold for the room." [ coin miraId -2; coin miraId -2 ] [ coin miraId -2 ]
              onceTold "She pays three gold." said [ paid; paid ] [ paid ]
              once "Mira pays Tobias three gold." [ paid; coin tobias 3; paid; coin tobias 3 ] [ paid; coin tobias 3 ]
          }

          test "two payments stay two" {
              let paid = coin miraId -3
              stays "Mira pays three gold for the room and three gold for the stew." [ paid; paid ]
              stays "Mira gives the guards three gold each." [ paid; paid ]
              stays "Mira pays for the room and for the stew." [ paid; paid ]
              stays "Mira pays three gold a night for two nights." [ paid; paid ]
              stays "Mira gives Tobias and Jorn three gold." [ paid; coin tobias 3; paid; coin jorn 3 ]
              stays "Mira gives them three gold." [ paid; paid; coin tobias 6 ]
              stays "Mira and Bram pay three gold." [ paid; coin bramId -3 ]
              stays "Mira pays three gold for the room and three for the stew." [ paid; paid ]
              stays "Mira pays three gold for the ale, and three more." [ paid; paid ]
              stays "Mira pays the three gold toll for herself and for Bram." [ paid; paid ]
              stays "Mira pays three gold for both of them." [ paid; paid ]
              stays "Mira pays three gold twice, for the room and for the stable." [ paid; paid ]
              stays "Mira pays one gold for the ale and a gold for the bed." [ coin miraId -1; coin miraId -1 ]

              let thing name =
                  CreateItem
                      { Name = name
                        Description = "Of wood."
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination "mira"
                        Quantity = 1 }

              stays
                  "Mira buys the owl for three gold and takes the whistle."
                  [ paid; paid; thing "Owl"; thing "Whistle" ]

              stays "They get three gold." [ coin miraId 3; coin miraId 3 ]
              let twice = "Mira pays three gold, and the same again for the stable."
              onceTold "He takes the six gold." twice [ paid; paid ] [ paid; paid ]
              onceTold "He takes three gold, then three gold more." twice [ paid; paid ] [ paid; paid ]
          }

          test "coin that a companion takes from a hero is theirs" {
              let paid = coin miraId -2
              let takes = does jorn "He accepts the gold and goes home."
              gives [ does jorn "takes the payment with a nod" ] [ paid ] [ paid; coin jorn 2 ] "in other words"
              gives [ takes; does miraId "stands her ground" ] [ paid ] [ paid; coin jorn 2 ] "his act takes it"
          }

          test "coin that no companion takes goes to nobody else" {
              let paid = coin miraId -2
              let same acts ops why = gives acts ops ops why
              let takes = does jorn "He accepts the gold and goes home."
              same [ does miraId "pays two gold for Jorn's supper" ] [ paid ] "he does nothing"
              same [ does jorn "eats his supper"; does miraId "pays two gold" ] [ paid ] "his act takes no coin"

              for act in
                  [ "pays the ferryman two gold"
                    "hands the innkeeper the coins"
                    "counts his silver"
                    "takes his silver dagger in hand"
                    "refuses the gold"
                    "takes the gold and gives it back"
                    "takes the gold to pay the innkeeper"
                    "flips a coin" ] do
                  same [ does jorn act ] [ paid ] act

              same [ takes ] [ coin miraId -(before.Characters[miraId].Purse + 1) ] "more than she has"
              same [ takes ] [ paid; coin jorn 2 ] "written already"
              same [ takes ] [ paid; coin tobias 2 ] "somebody else gets it"
              same [ takes ] [ paid; coin miraId -1 ] "two charges"
              same [ does bramId "takes the gold" ] [ paid ] "a hero: the sum may be his share of a price"
              same [ does tobias "takes the gold" ] [ paid ] "not in the party"

              same
                  [ takes ]
                  [ paid
                    CreateItem
                        { Name = "Rope"
                          Description = "Fifty feet."
                          Category = ItemCategory.Gear
                          SrdKey = None
                          Worth = None
                          Destination = Destination "jorn"
                          Quantity = 1 } ]
                  "a rope is bought"
          }

          test "a reward that is paid does not go to a stranger as well" {
              let kept = PromiseKept owed.Id
              let shares = [ GoldChanged(miraId, 8); GoldChanged(bramId, 7) ]
              let settle = CoinOnce.strayReward before
              Expect.equal (settle (GoldChanged(tobias, 15) :: shares @ [ kept ])) (shares @ [ kept ]) "once"

              // A finished quest's pay is written as a promise made and kept on one page.
              let paidNow = shares @ [ PromiseMade owed; kept ]
              let unowed = { before with Promises = [] }
              Expect.equal (CoinOnce.strayReward unowed (GoldChanged(tobias, 15) :: paidNow)) paidNow "a quest's pay"

              for why, events in
                  [ "no promise is kept", GoldChanged(tobias, 15) :: shares
                    "another sum", GoldChanged(tobias, 5) :: shares @ [ kept ]
                    "somebody pays", [ GoldChanged(tobias, 15); GoldChanged(miraId, -15) ] @ shares @ [ kept ] ] do
                  Expect.equal (settle events) events why

              let more =
                  Evolve.fold
                      world
                      [ CharacterCreated(person tobias "Tobias" None); PromiseMade { owed with Amount = 30 } ]

              let half = GoldChanged(tobias, 15) :: shares @ [ kept ]
              Expect.equal (CoinOnce.strayReward more half) half "half of thirty is his share"
          }

          test "coin that nobody pays does not go to somebody who is not here" {
              let away =
                  { before with
                      Characters =
                          before.Characters.Add(
                              tobias,
                              { before.Characters[tobias] with
                                  Location = LocationId "far-away" }
                          ) }

              let settle world events = CoinOnce.toNobody world events
              let price = GoldChanged(tobias, 2)
              let hour = TimeAdvanced 60
              Expect.equal (settle away [ hour; price ]) [ hour ] "the price of the beds"

              for why, world, events in
                  [ "he is here", before, [ price ]
                    "a hero pays: she may send it to him", away, [ price; GoldChanged(miraId, -2) ]
                    "somebody else pays", away, [ price; GoldChanged(jorn, -2) ]
                    "a purse is sent to him", away, [ price; ItemDestroyed(ItemId "purse", "sent") ]
                    "a trader's till pays",
                    away,
                    [ price
                      ShopSet(
                          jorn,
                          { Stock = Map.empty
                            Goods = []
                            Till = 1
                            Mood = Plain
                            Haggled = None }
                      ) ]
                    "he hands over his purse too",
                    away,
                    [ GoldChanged(tobias, -2); ItemTransferred(ItemId "purse", HeldBy miraId) ]
                    "a share of what the heroes get", away, [ price; GoldChanged(miraId, 2) ]
                    "they go to where he is", away, [ PartyMoved(LocationId "far-away", [ miraId; bramId ]); price ]
                    "he comes to them", away, [ CharacterMoved(tobias, before.PartyLocation); price ] ] do
                  Expect.equal (settle world events) events why
          }

          test "who is hired on the page does not pay for it" {
              let hired = [ CompanionJoined before.Characters[tobias] ]
              let wage = coin tobias -1
              let note = SetFact("hired", "Tobias walks with them.")
              Expect.equal (CoinOnce.ofHired hired [ wage; note ]) ([ note ], [ wage ]) "nobody gets it"

              for why, mechanics, ops in
                  [ "he was with them", [], [ wage ]
                    "somebody gets it", hired, [ wage; coin miraId 1 ]
                    "he is paid", hired, [ coin tobias 1 ]
                    "another pays", hired, [ coin bramId -1 ]
                    "he hands something over", hired, [ wage; TransferItem(ItemId "rope", Destination "mira") ] ] do
                  Expect.equal (CoinOnce.ofHired mechanics ops) (ops, []) why
          }

          test "the pay that somebody promised is not charged to the heroes" {
              let cask =
                  { Id = ItemId "cask"
                    Name = "Salt Cask"
                    Kind = Gear
                    Description = ""
                    Holder = HeldBy miraId
                    Quantity = 1
                    Tags = Set.empty }

              let world = Evolve.fold before [ ItemCreated cask ]
              let pay who gold = PayPromise(owed.Id, who, gold, [])
              let charge = coin miraId -15
              let brings = TransferItem(cask.Id, Destination "tobias")
              let settle ops = CoinOnce.payCharged world ops

              Expect.equal
                  (settle [ brings; pay miraId 15; charge ])
                  [ brings; pay miraId 15 ]
                  "his coin, written for her"

              let shares = [ brings; pay miraId 8; pay bramId 7 ]
              Expect.equal (settle (shares @ [ coin miraId -8; coin bramId -7 ])) shares "in shares"

              let has = Evolve.fold world [ ItemTransferred(cask.Id, HeldBy tobias) ]
              let again = [ brings; pay miraId 15; charge ]
              Expect.equal (CoinOnce.payCharged has again) [ brings; pay miraId 15 ] "he has it from the page before"

              let rope target =
                  CreateItem
                      { Name = "Rope"
                        Description = ""
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination target
                        Quantity = 1 }

              for why, ops in
                  [ "another sum: she buys something", [ brings; pay miraId 15; coin miraId -2 ]
                    "she gives it back to him", [ brings; pay miraId 15; charge; coin tobias 15 ]
                    "she gives it to Bram", [ brings; pay miraId 15; charge; coin bramId 15 ]
                    "she buys a rope with it", [ brings; pay miraId 15; charge; rope "mira" ]
                    "a rope made on the counter", [ brings; pay miraId 15; charge; rope "here" ]
                    "Bram pays for his bed", [ brings; pay miraId 15; coin bramId -15 ]
                    "a fare", [ brings; pay miraId 15; charge; MoveParty(LocationId "the-ferry") ]
                    "nothing is brought: she may give it away", [ pay miraId 15; charge ]
                    "it is brought to somebody else",
                    [ TransferItem(cask.Id, Destination "bram"); pay miraId 15; charge ]
                    "nothing is paid", [ brings; charge ] ] do
                  Expect.equal (settle ops) ops why
          } ]
