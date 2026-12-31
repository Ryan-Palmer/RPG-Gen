/// Found coin leaves where it lay and reaches the heroes whole (docs/design/found-coin.md).
module RPGGen.Core.Tests.FoundCoinTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId, bramId, jorn = CharacterId "mira", CharacterId "bram", CharacterId "jorn"

let private person life =
    CharacterCreated
        { world.Characters[miraId] with
            Id = jorn
            Name = "Jorn"
            Kind = NonPlayer
            Attitude = Friendly
            Purse = 8
            Life = life }

let private treasure id name worth holder =
    ItemCreated
        { Id = ItemId id
          Name = name
          Kind = Treasure worth
          Description = ""
          Holder = holder
          Quantity = 1
          Tags = Set.empty }

let private here = InLocation world.PartyLocation
let private withThe events = Evolve.fold world events

let private making name worth destination =
    CreateItem
        { Name = name
          Description = "Coins in a pouch."
          Category = ItemCategory.Treasure
          SrdKey = None
          Worth = Some worth
          Destination = Destination destination
          Quantity = 1 }

/// What Mira, Bram and Jorn have more or less, and what treasure is left anywhere that was not there at the start.
let private play start said ops =
    let context =
        { ctx [ 4 ] with
            Denials =
                Some
                    { Denials.ofPage start [] with
                        Said = said } }

    let applied = Decide.applyInOrder context start (FoundCoin.settle start said ops)

    let gained who =
        match applied.World.Characters.TryFind who, start.Characters.TryFind who with
        | Some now, Some was -> now.Purse - was.Purse
        | _ -> 0

    let left =
        applied.World.Items.Values
        |> Seq.filter (fun item ->
            Worth.treasure item > 0
            && not (item.Tags.Contains "destroyed")
            && not (world.Items.ContainsKey item.Id))
        |> Seq.map _.Name
        |> Seq.toList

    [ gained miraId; gained bramId; gained jorn ], left

let private up who gold = ChangeGold(who, gold)

/// A line that the rule must leave as it is.
let private stays start said ops = Expect.equal (FoundCoin.settle start said ops) ops said

[<Tests>]
let tests =
    testList
        "Found coin"
        [ test
              "a stash that the answer makes on the floor and shares out is not on the floor, and the rest goes to the front hero" {
              play
                  world
                  "Bram lifts the loose board. We share what is there between the two of us."
                  [ making "Smuggler's Stash" 15 "here"; up miraId 7; up bramId 7 ]
              |> Flip.Expect.equal "15 coins" ([ 8; 7; 0 ], [])
          }

          test "a stash made on the floor that one hero takes whole" {
              play world "Bram takes the coins." [ making "Smuggler's Stash" 15 "here"; up bramId 15 ]
              |> Flip.Expect.equal "once" ([ 0; 15; 0 ], [])
          }

          test "a purse that lay here, named and shared out" {
              play
                  (withThe [ treasure "old-purse" "Leather Purse" 9 here ])
                  "They share the coins in the purse."
                  [ up miraId 4; up bramId 4 ]
              |> Flip.Expect.equal "9 coins" ([ 5; 4; 0 ], [])
          }

          test "a purse that a hero has carried since an earlier page, named and shared out" {
              play
                  (withThe [ treasure "old-purse" "Leather Purse" 10 (HeldBy bramId) ])
                  "Bram empties the purse and they split it."
                  [ up miraId 5; up bramId 5 ]
              |> Flip.Expect.equal "10 coins" ([ 5; 5; 0 ], [])
          }

          test "the coins in a chest go, and the chest stays" {
              play
                  (withThe
                      [ treasure "old-chest" "Wet Chest" 50 here
                        treasure "old-coins" "Silver Coins" 50 (InContainer(ItemId "old-chest")) ])
                  "Bram takes the silver from the chest."
                  [ up bramId 50 ]
              |> Flip.Expect.equal "once" ([ 0; 50; 0 ], [ "Wet Chest" ])
          }

          test "a dead man's coin leaves his body" {
              play (withThe [ person Dead ]) "Mira takes Jorn's three gold to keep." [ up miraId 3 ]
              |> Flip.Expect.equal "from the body" ([ 3; 0; -3 ], [])
          }

          test "a dead hero's coin leaves their body" {
              let start =
                  withThe [ GoldChanged(bramId, 8 - world.Characters[bramId].Purse); LifeChanged(bramId, Dead) ]

              play start "Mira takes Bram's three gold to keep." [ up miraId 3 ]
              |> Flip.Expect.equal "from the body" ([ 3; -3; 0 ], [])
          }

          test "a purse whose coin the rules refuse is still there" {
              let start = withThe [ treasure "old-purse" "Leather Purse" 300 here ]
              let gains, left = play start "Bram empties the purse." [ up bramId 300 ]

              Expect.isTrue
                  ((gains, left) = ([ 0; 0; 0 ], [ "Leather Purse" ]) || (gains, left) = ([ 0; 300; 0 ], []))
                  $"the coin or the purse, not neither: %A{gains}, %A{left}"
          }

          test "a purse stays when its coin is refused as a reward asked for again" {
              let start =
                  withThe
                      [ treasure "old-purse" "Reward Purse" 50 (HeldBy miraId)
                        person Alive
                        PromiseMade
                            { Id = PromiseId "jorn-1"
                              From = jorn
                              Amount = 50
                              Item = None
                              For = "carrying his nets"
                              Made = world.Clock
                              Open = true }
                        PromiseKept(PromiseId "jorn-1") ]

              let said = "We hold out the reward purse and want our fifty gold again."
              let ops = [ up miraId 25; up bramId 25 ]

              let context =
                  { ctx [ 4 ] with
                      Denials =
                          Some
                              { Denials.ofPage start [] with
                                  Said = said
                                  Finished = Some "paid before" } }

              let applied = Decide.applyInOrder context start (FoundCoin.settle start said ops)
              Expect.equal applied.World.Characters[miraId].Purse start.Characters[miraId].Purse "no coin"
              Expect.isFalse (applied.World.Items[ItemId "old-purse"].Tags.Contains "destroyed") "the purse is hers"
          }

          test "a body whose coin the rules refuse keeps it" {
              let start = withThe [ person Dead; GoldChanged(jorn, 292) ]

              let gains, _ = play start "Bram takes Jorn's gold." [ up bramId 300 ]
              Expect.equal (List.sum gains) 0 $"%A{gains}"
          }

          test "coin that is from elsewhere takes nothing" {
              let purse = withThe [ treasure "old-purse" "Leather Purse" 3 here; person Alive ]
              stays purse "Bram lends Mira three gold." [ up miraId 3 ]
              stays purse "Mira looks at the purse and asks Jorn for three gold." [ up miraId 3; up jorn -3 ]
              stays purse "Mira takes a few coins from the purse." [ up miraId 2 ]

              stays
                  purse
                  "Mira picks up the purse and sells her sword for three gold."
                  [ TransferItem(ItemId "mira-shortsword", Destination "jorn"); up miraId 3 ]

              stays world "We take the reward." [ making "Spilled Gold" 5 "here"; up bramId 50 ]

              stays world "We take it." [ making "Heavy Purse" 15 "mira"; up bramId 15 ]
          }

          test "one hero's own purse is not taken for coin they get" {
              stays
                  (withThe [ treasure "old-purse" "Leather Purse" 10 (HeldBy bramId) ])
                  "Bram shows the purse and is paid ten gold more."
                  [ up bramId 10 ]
          }

          test "a body pays nothing that it has not, and nobody else's debt" {
              let body = withThe [ person Dead ]
              stays body "Mira searches the shelf." [ up miraId 3 ]
              stays body "Mira takes Jorn's gold." [ up miraId 60 ]
              stays (withThe [ person Alive ]) "Mira takes Jorn's gold." [ up miraId 3 ]
          } ]
