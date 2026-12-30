/// A thing that lay there and a hero has now, with no op for it (#450, #455, docs/design/picked-up-put-down.md § 9).
module RPGGen.Core.Tests.PickedUpTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private hero, other = world.Party[0], world.Party[1]

let private item id name holder tags =
    { Id = ItemId id
      Name = name
      Kind = Gear
      Description = ""
      Holder = holder
      Quantity = 1
      Tags = Set.ofList tags }

let private here = InLocation world.PartyLocation

let private strewn =
    { world with
        Items =
            [ item "ledger" "Water-stained Ledger" here []
              item "gem" "Hidden Gem" here [ "hidden" ]
              item "ash" "Burnt Letter" here [ "destroyed" ]
              item "own-rope" "Hempen Rope" (HeldBy hero) [] ]
            |> List.fold (fun items item -> items |> Map.add item.Id item) world.Items }

let private reads: PlannedAction =
    { Actor = hero
      Intent = "examine the contents of the water-stained ledger"
      Kind = NoRoll "reading" }

let private said = "She picks up the discarded ledger to read it."

let private askedOf world actions input ops =
    PickedUp.asked (fun _ -> true) world actions input ops |> List.map (_.Id >> Id.item)

let private asked = askedOf strewn

let private make name destination =
    CreateItem
        { Name = name
          Description = ""
          Category = ItemCategory.Gear
          SrdKey = None
          Worth = None
          Destination = Destination destination
          Quantity = 1 }

[<Tests>]
let tests =
    testList
        "PickedUp"
        [ test "a thing lying there that the player names is asked about; one held, hidden, burnt or not named is not" {
              Expect.equal (asked [ reads ] said []) [ "ledger" ] "the ledger"
              Expect.isEmpty (asked [ reads ] "She looks about." []) "not named"
              Expect.isEmpty (asked [] "I take the gem, the letter and my rope." []) "hidden, burnt, in hand already"
          }

          test
              "not when the answer moves it, moves one of its name or gives a hero one; one made on the ground settles nothing" {
              Expect.isEmpty
                  (asked [ reads ] said [ TransferItem(ItemId "ledger", Destination(Id.character hero)) ])
                  "moved"

              Expect.isEmpty (asked [ reads ] said [ DestroyItem(ItemId "ledger", "it falls apart") ]) "ended"

              Expect.isEmpty
                  (asked [ reads ] said [ make "Ledger Pages" (Id.character hero) ])
                  "a double, given to a hero"

              Expect.equal (asked [ reads ] said [ make "Old Ledger" "here" ]) [ "ledger" ] "a double on the ground"
          }

          test "not when coin changes hands, the rules keep it there, it is a pile or a weapon thrown in the fight" {
              Expect.isEmpty (asked [ reads ] said [ ChangeGold(hero, 5) ]) "coin"
              Expect.isEmpty (PickedUp.asked (fun _ -> false) strewn [ reads ] said []) "kept there"
              let ledger = strewn.Items[ItemId "ledger"]

              let pile =
                  { strewn with
                      Items = strewn.Items.Add(ledger.Id, { ledger with Quantity = 3 }) }

              Expect.isEmpty (askedOf pile [ reads ] said []) "a pile"

              let left isThrown =
                  { strewn with
                      Lying =
                          Map
                              [ ledger.Id,
                                { Owner = hero
                                  WasReady = true
                                  IsThrown = isThrown } ] }

              Expect.isEmpty (askedOf (left true) [ reads ] said []) "thrown: it comes back by itself"
              Expect.equal (askedOf (left false) [ reads ] said []) [ "ledger" ] "laid down"
          }

          test "not when another of its kind lies there or is with a hero: that one may be meant" {
              let beside holder =
                  { strewn with
                      Items = strewn.Items.Add(ItemId "old", item "old" "Old Ledger" holder []) }

              Expect.isEmpty (askedOf (beside here) [ reads ] said []) "two lie there"
              Expect.isEmpty (askedOf (beside (HeldBy other)) [ reads ] said []) "a hero has one"
              let elsewhere = beside (InLocation(LocationId "far-away"))
              Expect.equal (askedOf elsewhere [ reads ] said []) [ "ledger" ] "one far away is not meant"
          }

          test "not when the page refused the act on it" {
              let refused =
                  { reads with
                      Kind = Impossible "it is nailed down" }

              Expect.isEmpty (asked [ refused ] said []) "refused"
          }

          test "a hero has it only when both orders name the same one, surely" {
              let order = PickedUp.spots strewn
              let letters = Creatures.letters order.Length

              let letterOf spot listed = letters[List.findIndex ((=) spot) listed]

              let says spot odds listed =
                  listed, Some(Map [ letterOf PickedUp.Lies listed, 1.0 - odds; letterOf spot listed, odds ])

              let forth, back = order, List.rev order
              let has = PickedUp.With hero
              Expect.equal (PickedUp.taker [ says has 0.95 forth; says has 0.95 back ]) (Some hero) "sure"
              Expect.isNone (PickedUp.taker [ says has 0.95 forth; says has 0.8 back ]) "one doubt"
              Expect.isNone (PickedUp.taker [ says has 0.95 forth; says (PickedUp.With other) 0.95 back ]) "two heroes"

              Expect.isNone
                  (PickedUp.taker [ says PickedUp.Lies 1.0 forth; says PickedUp.Lies 1.0 back ])
                  "it lies there"

              Expect.isNone (PickedUp.taker [ says PickedUp.Unsaid 1.0 forth ]) "not said"
              Expect.isNone (PickedUp.taker [ forth, None ]) "no odds"
          }

          test "a hero who is elsewhere is no answer" {
              let place = LocationId "far-away"

              let apart =
                  { strewn with
                      Characters =
                          strewn.Characters
                          |> Map.change other (Option.map (fun person -> { person with Location = place })) }

              Expect.isFalse (PickedUp.spots apart |> List.contains (PickedUp.With other)) "not here"
              Expect.contains (PickedUp.spots apart) (PickedUp.With hero) "here"
          } ]
