module RPGGen.Core.Tests.PartyMoveTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira = CharacterId "mira"
let private beach = world.PartyLocation
let private cave = LocationId "ledge-cave"

let private seen name entered : Op =
    CreateLocation
        { Name = name
          Description = name
          Visual = name
          ConnectTo = Some(Place "here")
          WayThere = "that way"
          WayBack = "back"
          PartyEntersNow = entered }

let private sketch: PartyMove.Sketch =
    { Name = "Driftwood Cove"
      Description = "A sheltered cove."
      Visual = "a cove of grey driftwood"
      WayThere = "along the shore path"
      WayBack = "back along the shore" }

let private odds (pairs: (string * float) list) = Some(Map pairs)

[<Tests>]
let tests =
    testList
        "party move (#182)"
        [ test "asked only when the answer shows a move that does not land" {
              let asked ops = PartyMove.question world ops

              Expect.isNone (asked [ SetFact("tide", "rising") ]) "no sign of a move"
              Expect.isNone (asked [ MoveParty cave ]) "a move that lands is the Resolver's own"
              Expect.isNone (asked [ seen "Old Ferry" true ]) "an entering CreateLocation lands"
              Expect.isNone (asked [ seen "Old Ferry" false; MoveParty cave ]) "a place seen, and a move that lands"

              Expect.equal
                  (asked [ MoveCharacter(mira, Place "here") ])
                  (Some { Here = beach; Created = [] })
                  "a member's move to here is a sign (#188)"

              Expect.equal
                  (asked [ MoveCharacter(mira, Place(Id.location beach)) ])
                  (Some { Here = beach; Created = [] })
                  "a member's move to the party's place by id"

              Expect.isNone (asked [ MoveCharacter(mira, Place "ledge-cave") ]) "a member's move elsewhere lands"

              Expect.equal
                  (asked [ MoveParty beach ])
                  (Some { Here = beach; Created = [] })
                  "a MoveParty to where the party stands"

              Expect.equal
                  (asked [ MoveParty beach ] |> Option.map _.WhereWords)
                  (Some [ "NEW" ])
                  "the words with no place made"

              let made = asked [ seen "Old Ferry" false; MoveParty beach; seen "Pine Woods" false ]

              Expect.equal
                  (made |> Option.map _.Created)
                  (Some [ "ONE", "Old Ferry"; "TWO", "Pine Woods" ])
                  "places made and not entered, by word"

              Expect.equal (made |> Option.map _.WhereWords) (Some [ "ONE"; "TWO"; "NEW" ]) "the places, then NEW"

              let four = [ "A"; "B"; "C"; "D" ] |> List.map (fun name -> seen name false)

              Expect.equal
                  (asked four |> Option.map _.Created |> Option.map List.length)
                  (Some 3)
                  "at most three places"
          }

          test "a place made and joined somewhere other than here is not offered (its route may fail)" {
              let joined target =
                  CreateLocation
                      { Name = "Upper Ledge"
                        Description = "a ledge"
                        Visual = "a ledge"
                        ConnectTo = target
                        WayThere = "up"
                        WayBack = "down"
                        PartyEntersNow = false }

              let offered target = PartyMove.question world [ joined target ] |> Option.map _.Created

              Expect.isNone (offered (Some(Place "ledge-cave"))) "joined to the cave: not asked"
              Expect.equal (offered None) (Some [ "ONE", "Upper Ledge" ]) "joined to nothing"
              Expect.equal (offered (Some(Place "Here"))) (Some [ "ONE", "Upper Ledge" ]) "joined to here"

              Expect.equal
                  (offered (Some(Place(Id.location beach))))
                  (Some [ "ONE", "Upper Ledge" ])
                  "joined to the party's place by id"

              Expect.equal
                  (PartyMove.question world [ joined (Some(Place "ledge-cave")); MoveParty beach ])
                  (Some { Here = beach; Created = [] })
                  "with a dropped move to here: STAY or NEW"
          }

          test "no two words of one question share a two-letter prefix" {
              for words in [ PartyMove.stillWords; PartyMove.goneWords; PartyMove.somewhereNew :: PartyMove.placeWords ] do
                  let prefixes = words |> List.map (fun word -> word.Substring(0, 2))
                  Expect.equal (List.distinct prefixes) prefixes "distinct prefixes"
          }

          test "all away: NO's mean share over the orders at least 0.7, half the mass in every order" {
              Expect.isTrue
                  (PartyMove.allAway [ odds [ "YES", 0.1; "NO", 0.9 ]; odds [ "YES", 0.4; "NO", 0.6 ] ])
                  "mean 0.75"

              Expect.isTrue
                  (PartyMove.allAway [ odds [ "YES", 0.53; "NO", 0.47 ]; odds [ "YES", 0.04; "NO", 0.96 ] ])
                  "an order flip with mean 0.715 is away"

              Expect.isFalse
                  (PartyMove.allAway [ odds [ "YES", 0.2; "NO", 0.8 ]; odds [ "YES", 0.5; "NO", 0.5 ] ])
                  "mean 0.65"

              Expect.isTrue
                  (PartyMove.allAway [ odds [ "YES", 0.1; "NO", 0.4 ]; odds [ "YES", 0.1; "NO", 0.4 ] ])
                  "normalised: 0.8"

              Expect.isFalse
                  (PartyMove.allAway [ odds [ "NO", 0.3 ]; odds [ "NO", 0.9 ] ])
                  "under half the mass in one order"

              Expect.isFalse (PartyMove.allAway [ odds [ "NO", 0.9 ]; None ]) "missing odds"
              Expect.isFalse (PartyMove.allAway []) "no odds at all"
          }

          test "left: every member away and gone (#188 section 13)" {
              let away = [ odds [ "YES", 0.1; "NO", 0.9 ]; odds [ "NO", 0.9; "YES", 0.1 ] ]
              let still = [ odds [ "YES", 0.9; "NO", 0.1 ]; odds [ "NO", 0.1; "YES", 0.9 ] ]
              let goneOdds = [ odds [ "GONE", 0.9; "PLANNED", 0.1 ]; odds [ "PLANNED", 0.2; "GONE", 0.8 ] ]
              let plannedOdds = [ odds [ "GONE", 0.2; "PLANNED", 0.8 ]; odds [ "PLANNED", 0.9; "GONE", 0.1 ] ]
              Expect.isTrue (PartyMove.left away goneOdds) "away and gone"
              Expect.isFalse (PartyMove.left away plannedOdds) "away but only planned stays"
              Expect.isFalse (PartyMove.left still goneOdds) "someone still here stays"
              Expect.isFalse (PartyMove.left away []) "the gone question not asked stays"
              Expect.isFalse (PartyMove.left away [ odds [ "GONE", 0.9 ]; None ]) "a missing order stays"
              Expect.isTrue (PartyMove.leftEveryOrder away goneOdds) "every order agrees"

              Expect.isFalse
                  (PartyMove.leftEveryOrder
                      away
                      [ odds [ "GONE", 0.9; "PLANNED", 0.1 ]; odds [ "GONE", 0.6; "PLANNED", 0.4 ] ])
                  "the every-order rule needs each order at 0.7"
          }

          test "the choice: Stay unless left; NEW with no place made; else the top mean word" {
              let shore = PartyMove.question world [ MoveParty beach ] |> Option.get
              let made = PartyMove.question world [ seen "Old Ferry" false; seen "Pine Woods" false ] |> Option.get
              Expect.equal made.WhereWords [ "ONE"; "TWO"; "NEW" ] "places, then NEW"

              Expect.equal (PartyMove.choose shore false []) PartyMove.Stay "not left"
              Expect.equal (PartyMove.choose shore true []) PartyMove.GoNew "left, nothing made: NEW without asking"
              Expect.equal (PartyMove.choose made false []) PartyMove.Stay "not left, places made"

              Expect.equal
                  (PartyMove.choose
                      made
                      true
                      [ odds [ "TWO", 0.5; "ONE", 0.3; "NEW", 0.2 ]; odds [ "ONE", 0.5; "TWO", 0.4; "NEW", 0.1 ] ])
                  (PartyMove.Enter "Pine Woods")
                  "the top mean word (TWO 0.45 over ONE 0.4)"

              Expect.equal
                  (PartyMove.choose made true [ odds [ "NEW", 0.9; "ONE", 0.1 ]; odds [ "NEW", 0.6; "TWO", 0.3 ] ])
                  PartyMove.GoNew
                  "NEW"

              Expect.equal
                  (PartyMove.choose made true [ odds [ "NEW", 0.9 ]; None ])
                  PartyMove.Stay
                  "missing where odds"

              Expect.equal (PartyMove.choose made true []) PartyMove.Stay "where not answered"
          }

          test "NEW: the new place goes where the move to here stood; the moves go" {
              let place = PartyMove.newPlace sketch
              let before = SetFact("tide", "rising")
              let after = npc "Hermit" None
              let ops = [ before; MoveParty beach; MoveCharacter(mira, Place "here"); after ]

              Expect.equal
                  (PartyMove.rewrite world ops PartyMove.GoNew place)
                  (Some [ before; place.Value; after ])
                  "in place of the MoveParty"

              Expect.isNone (PartyMove.rewrite world ops PartyMove.GoNew None) "no place made: unchanged"
              Expect.isNone (PartyMove.rewrite world ops PartyMove.Stay place) "STAY: unchanged"

              let moved, events = apply world (PartyMove.rewrite world ops PartyMove.GoNew place).Value
              let cove = LocationId "driftwood-cove"
              Expect.equal moved.PartyLocation cove "the party is in the new place"
              Expect.equal moved.Characters[CharacterId "hermit"].Location cove "ops after the move happen there"

              Expect.isTrue
                  (moved.Locations[cove].Exits |> List.exists (fun exit -> exit.To = beach))
                  "joined to where the party was"

              Expect.isTrue (events |> List.exists _.IsPartyMoved) "a PartyMoved event"
          }

          test "NEW on a member's move to here: the new place goes where that move stood (#188)" {
              let place = PartyMove.newPlace sketch
              let before = SetFact("tide", "rising")
              let after = npc "Hermit" None
              let ops = [ before; MoveCharacter(mira, Place "here"); after ]

              Expect.equal
                  (PartyMove.rewrite world ops PartyMove.GoNew place)
                  (Some [ before; place.Value; after ])
                  "in place of the member's move"

              let moved, _ = apply world (PartyMove.rewrite world ops PartyMove.GoNew place).Value
              Expect.equal moved.PartyLocation (LocationId "driftwood-cove") "the party is in the new place"
              Expect.equal moved.Characters[mira].Location (LocationId "driftwood-cove") "Mira with it"
          }

          test "a place made and not entered: the chosen one enters, joined to here if it was joined to nothing" {
              let loose =
                  CreateLocation
                      { Name = "Pine Woods"
                        Description = "pines"
                        Visual = "dark pines"
                        ConnectTo = None
                        WayThere = "up the slope"
                        WayBack = "down to the beach"
                        PartyEntersNow = false }

              let ops = [ seen "Old Ferry" false; MoveParty beach; loose ]
              let rewritten = PartyMove.rewrite world ops (PartyMove.Enter "Pine Woods") None

              Expect.equal
                  rewritten
                  (Some
                      [ seen "Old Ferry" false
                        CreateLocation
                            { Name = "Pine Woods"
                              Description = "pines"
                              Visual = "dark pines"
                              ConnectTo = Some(Place "here")
                              WayThere = "up the slope"
                              WayBack = "down to the beach"
                              PartyEntersNow = true } ])
                  "entered, the move to here gone"

              let moved, _ = apply world rewritten.Value
              Expect.equal moved.PartyLocation (LocationId "pine-woods") "the party is there"

              Expect.isNone
                  (PartyMove.rewrite world ops (PartyMove.Enter "Nowhere") None)
                  "a name the answer did not make: unchanged"
          }

          test "a sketch Decide would refuse is no place" {
              Expect.isNone (PartyMove.newPlace { sketch with Name = "  " }) "blank name"
              Expect.isNone (PartyMove.newPlace { sketch with Visual = "" }) "blank visual"
              Expect.isNone (PartyMove.newPlace { sketch with Name = "!!" }) "a name with no id"

              Expect.isSome
                  (PartyMove.newPlace { sketch with Name = "Ledge Cave" })
                  "a name that clashes gets its own id, not a refusal"

              let clash, _ = apply world [ (PartyMove.newPlace { sketch with Name = "Ledge Cave" }).Value ]
              Expect.notEqual clash.PartyLocation cave "a new place, not the old cave"
          } ]
