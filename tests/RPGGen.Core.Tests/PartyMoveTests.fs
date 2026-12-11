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
              Expect.isNone (asked [ MoveCharacter(mira, Place "here") ]) "a member moved here is not a sign"

              Expect.equal
                  (asked [ MoveParty beach ])
                  (Some { Here = beach; Created = [] })
                  "a MoveParty to where the party stands: STAY or NEW"

              Expect.equal
                  (asked [ MoveParty beach ] |> Option.map _.Words)
                  (Some [ "STAY"; "NEW" ])
                  "the words with no place made"

              let made = asked [ seen "Old Ferry" false; MoveParty beach; seen "Pine Woods" false ]

              Expect.equal
                  (made |> Option.map _.Created)
                  (Some [ "ONE", "Old Ferry"; "TWO", "Pine Woods" ])
                  "places made and not entered, by word"

              Expect.equal (made |> Option.map _.Words) (Some [ "STAY"; "ONE"; "TWO" ]) "NEW is not offered then"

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

          test "no two answer words share a two-letter prefix" {
              let words = PartyMove.stay :: PartyMove.somewhereNew :: PartyMove.placeWords
              let prefixes = words |> List.map (fun word -> word.Substring(0, 2))
              Expect.equal (List.distinct prefixes) prefixes "distinct prefixes"
          }

          test "the choice needs one word, not STAY, on top in every order with half the mass" {
              let shore = PartyMove.question world [ MoveParty beach ] |> Option.get
              let choose = PartyMove.choose shore

              Expect.equal
                  (choose [ odds [ "NEW", 0.8; "STAY", 0.2 ]; odds [ "NEW", 0.6; "STAY", 0.3 ] ])
                  PartyMove.GoNew
                  "NEW twice"

              Expect.equal
                  (choose [ odds [ "NEW", 0.8; "STAY", 0.2 ]; odds [ "NEW", 0.3; "STAY", 0.6 ] ])
                  PartyMove.Stay
                  "orders disagree"

              Expect.equal
                  (choose [ odds [ "STAY", 0.9; "NEW", 0.1 ]; odds [ "STAY", 0.9; "NEW", 0.1 ] ])
                  PartyMove.Stay
                  "STAY"

              Expect.equal (choose [ odds [ "NEW", 0.3 ]; odds [ "NEW", 0.3 ] ]) PartyMove.Stay "under half the mass"
              Expect.equal (choose [ odds [ "NEW", 0.8; "STAY", 0.2 ]; None ]) PartyMove.Stay "missing odds"
              Expect.equal (choose []) PartyMove.Stay "no odds at all"

              let made = PartyMove.question world [ seen "Old Ferry" false; seen "Pine Woods" false ] |> Option.get
              let three = [ "STAY", 0.25; "ONE", 0.4; "TWO", 0.35 ]
              Expect.equal (PartyMove.choose made [ odds three; odds three ]) PartyMove.Stay "top under the threshold"

              Expect.equal
                  (PartyMove.choose made [ odds [ "TWO", 0.7; "STAY", 0.3 ]; odds [ "TWO", 0.9 ] ])
                  (PartyMove.Enter "Pine Woods")
                  "a place made, by its word"

              Expect.equal
                  (PartyMove.choose made [ odds [ "NEW", 0.9 ]; odds [ "NEW", 0.9 ] ])
                  PartyMove.Stay
                  "a word not offered counts for nothing"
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
