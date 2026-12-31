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

/// The heroes with nobody else who could give them coin.
let private alone events =
    let gone =
        World.present world
        |> List.filter (fun person -> not (List.contains person.Id world.Party))
        |> List.map (fun person -> CharacterMoved(person.Id, LocationId "elsewhere"))

    withThe (gone @ events)

let private making' name description worth destination =
    CreateItem
        { Name = name
          Description = description
          Category = ItemCategory.Treasure
          SrdKey = None
          Worth = Some worth
          Destination = Destination destination
          Quantity = 1 }

let private making name = making' name "Coins in a pouch."

/// The answer's events as the rules judged it, and after the rule.
let private settled start said ops =
    let context =
        { ctx [ 4 ] with
            Denials =
                Some
                    { Denials.ofPage start [] with
                        Said = said } }

    let applied = Decide.applyInOrder context start ops
    let refused = (applied.Rejected @ List.map snd applied.Idle) |> List.map _.Op
    applied.Events, FoundCoin.settle start said refused applied.Events

/// What Mira, Bram and Jorn have more or less, and what treasure is left anywhere that was not there at the start.
let private play start said ops =
    let after = Evolve.fold start (snd (settled start said ops))

    let gained who =
        match after.Characters.TryFind who, start.Characters.TryFind who with
        | Some now, Some was -> now.Purse - was.Purse
        | _ -> 0

    let left =
        after.Items.Values
        |> Seq.filter (fun item ->
            Worth.treasure item > 0
            && not (item.Tags.Contains "destroyed")
            && not (world.Items.ContainsKey item.Id))
        |> Seq.map _.Name
        |> Seq.toList

    [ gained miraId; gained bramId; gained jorn ], left

let private up who gold = ChangeGold(who, gold)

/// An answer that the rule must leave as the others judged it.
let private stays start said ops =
    let judged, now = settled start said ops
    Expect.equal now judged said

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
                  (alone [ treasure "old-purse" "Leather Purse" 10 (HeldBy bramId) ])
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
              let start = alone [ GoldChanged(bramId, 8 - world.Characters[bramId].Purse); LifeChanged(bramId, Dead) ]

              play start "Mira takes Bram's three gold to keep." [ up miraId 3 ]
              |> Flip.Expect.equal "from the body" ([ 3; -3; 0 ], [])
          }

          test "what lies on a body goes like what lies on the floor" {
              play
                  (withThe [ person Dead; treasure "old-purse" "Leather Purse" 9 (HeldBy jorn) ])
                  "They share the coins in the dead man's purse."
                  [ up miraId 4; up bramId 4 ]
              |> Flip.Expect.equal "9 coins" ([ 5; 4; 0 ], [])
          }

          test "coin that the rules refuse, or a part of it, empties nothing" {
              let purse = withThe [ treasure "old-purse" "Leather Purse" 300 here ]
              stays purse "Bram empties the purse." [ up bramId 300 ]
              stays purse "They share the purse." [ up miraId 150; up bramId 150 ]
              let body = alone [ person Dead; GoldChanged(jorn, 292) ]
              stays body "They take Jorn's gold." [ up miraId 150; up bramId 150 ]
              stays world "We share the stash." [ making "Stash" 300 "here"; up miraId 150; up bramId 150 ]
          }

          test "a hero's own treasure is not somebody else's pay" {
              let owned = alone [ person Alive; treasure "old-ring" "Gold Ring" 10 (HeldBy bramId) ]
              stays owned "We ask Jorn for the five gold each he owes us." [ up miraId 5; up bramId 5 ]
              let purse = withThe [ person Alive; treasure "old-purse" "Leather Purse" 10 (HeldBy bramId) ]
              stays purse "We show Jorn the purse and take five gold each from him." [ up miraId 5; up bramId 5 ]
              let locket = withThe [ treasure "old-locket" "Silver Locket" 10 (HeldBy bramId) ]
              stays locket "We share the find." [ up miraId 5; up bramId 5 ]
          }

          test "a hero's jewellery is no coin, though nobody else is here" {
              let locket = alone [ treasure "old-locket" "Silver Locket" 10 (HeldBy bramId) ]
              stays locket "We search the desk and share the silver coins we find." [ up miraId 5; up bramId 5 ]
              let ring = alone [ treasure "old-ring" "Gold Ring" 11 (HeldBy bramId) ]
              stays ring "We split the gold in the drawer." [ up miraId 5; up bramId 5 ]
          }

          test "a purse on the floor does not pay for somebody whom the words name, nor for one who comes on this page" {
              let floor = withThe [ person Alive; treasure "old-purse" "Leather Purse" 9 here ]
              stays floor "Mira leaves the purse where it lies and asks Jorn for her wage." [ up miraId 9 ]

              let held = alone [ treasure "old-purse" "Leather Purse" 10 (HeldBy bramId) ]
              let paid = [ GoldChanged(miraId, 5); GoldChanged(bramId, 5) ]

              Expect.equal
                  (FoundCoin.settle held "Bram ties up his purse. We ask at the gate." [] (person Alive :: paid))
                  (person Alive :: paid)
                  "Jorn has just come"
          }

          test "what the answer makes for another reason stands" {
              stays world "We are paid." [ making' "Golden Idol" "A squat little god." 10 "here"; up miraId 10 ]

              stays
                  world
                  "Bram opens the strongbox."
                  [ making "Strongbox" 15 "here"; making "Sealed Letter" 0 "strongbox"; up bramId 15 ]

              stays
                  world
                  "Bram takes the stash."
                  [ making "Stash" 15 "here"; TransferItem(ItemId "stash", Destination "bram"); up bramId 15 ]
          }

          test "the dead do not pay for somebody living whom the words name" {
              let start =
                  withThe
                      [ person Alive
                        GoldChanged(bramId, 8 - world.Characters[bramId].Purse)
                        LifeChanged(bramId, Dead) ]

              stays start "Mira tells Jorn that Bram fell, and asks what he can spare." [ up miraId 3 ]
          }

          test "in doubt nobody dead pays" {
              let two =
                  alone [ person Dead; treasure "one" "Leather Purse" 3 here; treasure "two" "Silk Purse" 3 here ]

              stays two "Mira takes the coins from a purse beside Jorn." [ up miraId 3 ]

              let purse = alone [ person Dead; treasure "one" "Leather Purse" 3 here ]
              stays purse "Mira empties the purse beside Jorn." [ DestroyItem(ItemId "one", "emptied"); up miraId 3 ]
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
              let body = alone [ person Dead ]
              stays body "Mira searches the shelf." [ up miraId 3 ]
              stays body "Mira takes Jorn's gold." [ up miraId 60 ]
              stays (withThe [ person Alive ]) "Mira takes Jorn's gold." [ up miraId 3 ]
          } ]
