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

let private bram = CharacterId "bram"
let private odds (pairs: (string * float) list) = Some(Map pairs)
let private asked ops = (PartyMove.question world ops).Value
let private both word = [ odds [ word, 0.95 ]; odds [ word, 0.9 ] ]

[<Tests>]
let tests =
    testList
        "party move (#182, #391)"
        [ test "asked on every page outside a fight, with the heroes who can walk" {
              let question = asked [ SetFact("tide", "rising") ]
              Expect.equal question.Walking [ mira, "Mira"; bram, "Bram" ] "both heroes"
              Expect.equal question.WhoWords [ "ALL"; "ONE"; "TWO"; "NOBODY" ] "the words"
              Expect.isNone question.Moved "the answer moved nobody"
              Expect.equal question.Places [ "ONE", PartyMove.Known cave, "Ledge Cave" ] "the way out"

              let fallen =
                  { world with
                      Characters = world.Characters.Add(bram, { bram' world with Life = Dead }) }

              Expect.equal (PartyMove.question fallen []).Value.WhoWords [ "ALL"; "NOBODY" ] "one who can walk"
          }

          test "where the answer's own ops take the party" {
              Expect.equal (asked [ MoveParty cave ]).Moved (Some cave) "a MoveParty"
              Expect.equal (asked [ MoveCharacter(mira, Place "ledge-cave") ]).Moved (Some cave) "a member's own move"
              Expect.equal (asked [ seen "Old Ferry" true ]).Moved (Some(LocationId "old-ferry")) "a place entered"
              Expect.isNone (asked [ MoveParty beach ]).Moved "a move to here is none"
              Expect.isNone (asked [ seen "Old Ferry" false ]).Moved "a place only seen"
          }

          test "the places: made and joined to here first, then the ways out" {
              let joined target =
                  match seen "Upper Ledge" false with
                  | CreateLocation place -> CreateLocation { place with ConnectTo = target }
                  | other -> other

              let names ops = (asked ops).Places |> List.map (fun (_, _, name) -> name)
              Expect.equal (names [ joined (Some(Place "Here")) ]) [ "Upper Ledge"; "Ledge Cave" ] "joined to here"
              Expect.equal (names [ joined None ]) [ "Upper Ledge"; "Ledge Cave" ] "joined to nothing"
              Expect.equal (names [ joined (Some(Place "ledge-cave")) ]) [ "Ledge Cave" ] "its route may fail"

              let many = [ 1..12 ] |> List.map (fun number -> seen $"Hut {number}" false)
              Expect.equal (asked many).Places.Length 8 "as many as there are words"
          }

          test "no two words of one question share a two-letter prefix" {
              let many = asked ([ 1..12 ] |> List.map (fun number -> seen $"Hut {number}" false))
              let crowd = [ 1..8 ] |> List.map (fun number -> CharacterId $"{number}", $"{number}")

              for words in [ { many with Walking = crowd }.WhoWords; many.WhereWords ] do
                  let prefixes = words |> List.map (fun word -> word.Substring(0, 2))
                  Expect.equal (List.distinct prefixes) prefixes "distinct prefixes"
          }

          test "who: a mean share of 0.7 over the orders, half the mass in each, else unclear" {
              let question = asked []
              let who = PartyMove.who question
              Expect.equal (who (both "ALL")) PartyMove.Everyone "all"
              Expect.equal (who (both "TWO")) (PartyMove.Alone bram) "the second hero"
              Expect.equal (who (both "NOBODY")) PartyMove.Nobody "nobody"

              Expect.equal
                  (who [ odds [ "ALL", 0.53; "ONE", 0.47 ]; odds [ "ALL", 0.96 ] ])
                  PartyMove.Everyone
                  "an order flip with mean 0.76"

              Expect.equal (who [ odds [ "ALL", 0.6; "ONE", 0.4 ] ]) PartyMove.Unclear "0.6"
              Expect.equal (who [ odds [ "ALL", 0.3 ]; odds [ "ALL", 0.9 ] ]) PartyMove.Unclear "too little mass"
              Expect.equal (who [ odds [ "ALL", 0.9 ]; None ]) PartyMove.Unclear "missing odds"
              Expect.equal (who []) PartyMove.Unclear "no odds"

              let crowd =
                  { question with
                      Walking = question.Walking @ [ CharacterId "old-tam", "Old Tam" ] }

              Expect.equal (PartyMove.who crowd (both "SOME")) PartyMove.Unclear "two of three: nothing changes"
          }

          test "one order settles a quiet page only" {
              let quiet = odds [ "NOBODY", 0.98 ]
              let apart = { Who = mira; Place = None; Pages = 1 }
              Expect.isTrue (PartyMove.settles (asked []) quiet) "nothing moved, plainly nobody"
              Expect.isFalse (PartyMove.settles (asked []) (odds [ "NOBODY", 0.9; "ALL", 0.1 ])) "not plain"
              Expect.isFalse (PartyMove.settles (asked [ MoveParty cave ]) quiet) "the answer moved the party"
              Expect.isFalse (PartyMove.settles { asked [] with Apart = Some apart } quiet) "somebody was away"
          }

          test "the choice" {
              let still, moved = asked [], asked [ MoveParty cave ]
              let known = PartyMove.Known cave
              let choose question who odds = PartyMove.choose question who odds

              Expect.equal (choose still PartyMove.Nobody []) PartyMove.Leave "nobody, nothing moved"
              Expect.equal (choose moved PartyMove.Nobody []) PartyMove.Stay "nobody, but moved: taken out"
              Expect.equal (choose moved PartyMove.Everyone []) PartyMove.Leave "all, and moved"
              Expect.equal (choose still PartyMove.Everyone (both "ONE")) (PartyMove.Go(Some known)) "all, to the cave"
              Expect.equal (choose still PartyMove.Everyone (both "NEW")) (PartyMove.Go None) "all, on the way"
              Expect.equal (choose still PartyMove.Everyone [ None ]) PartyMove.Leave "where not answered"

              Expect.equal
                  (choose { still with Places = [] } PartyMove.Everyone [])
                  (PartyMove.Go None)
                  "no place to choose"

              Expect.equal
                  (choose moved (PartyMove.Alone bram) [])
                  (PartyMove.Ahead(bram, Some known))
                  "one hero, where the move went"

              Expect.equal
                  (choose still (PartyMove.Alone bram) (both "NEW"))
                  (PartyMove.Ahead(bram, None))
                  "one hero, on the way"

              Expect.equal (choose moved PartyMove.Unclear []) PartyMove.Leave "unclear: the answer stands"

              let away =
                  { still with
                      Apart =
                          Some
                              { Who = bram
                                Place = Some cave
                                Pages = 1 } }

              Expect.equal (choose away PartyMove.Nobody []) PartyMove.Stay "back together"

              Expect.equal
                  (choose away PartyMove.Unclear [])
                  (PartyMove.Ahead(bram, Some known))
                  "unclear: still away, and the page counts"
          }

          test "everybody went: the move is made where the move to here stood" {
              let before, after = SetFact("tide", "rising"), npc "Hermit" None
              let ops = [ before; MoveParty beach; MoveCharacter(mira, Place "here"); after ]
              let place = PartyMove.newPlace sketch

              Expect.equal
                  (PartyMove.rewrite world ops (PartyMove.Go None) place)
                  (Some [ before; place.Value; after ])
                  "the new place"

              Expect.isNone (PartyMove.rewrite world ops (PartyMove.Go None) None) "no place made: unchanged"
              Expect.isNone (PartyMove.rewrite world ops PartyMove.Leave place) "left alone"

              Expect.equal
                  (PartyMove.rewrite world ops (PartyMove.Go(Some(PartyMove.Known cave))) None)
                  (Some [ before; MoveParty cave; after ])
                  "a known place"

              let moved, _ = apply world (PartyMove.rewrite world ops (PartyMove.Go None) place).Value
              let cove = LocationId "driftwood-cove"
              Expect.equal moved.PartyLocation cove "the party is in the new place"
              Expect.equal moved.Characters[CharacterId "hermit"].Location cove "ops after the move happen there"
          }

          test "everybody went to a place the answer made: it is entered" {
              let ops = [ seen "Old Ferry" false; MoveParty beach; seen "Pine Woods" false ]
              let go = PartyMove.Go(Some(PartyMove.Made "Pine Woods"))

              Expect.equal
                  (PartyMove.rewrite world ops go None)
                  (Some [ seen "Old Ferry" false; seen "Pine Woods" true ])
                  "entered, the move to here gone"
          }

          test "nobody went: the move is taken out, and a new place stays seen" {
              let ops = [ seen "Old Ferry" true; npc "Hermit" None ]
              let rewritten = PartyMove.rewrite world ops PartyMove.Stay None
              Expect.equal rewritten (Some [ seen "Old Ferry" false; npc "Hermit" None ]) "made, not entered"
              let after, _ = apply world rewritten.Value
              Expect.equal after.PartyLocation beach "the party stays"
              Expect.isTrue (after.Locations.ContainsKey(LocationId "old-ferry")) "the place is there"
              Expect.equal after.Characters[CharacterId "hermit"].Location beach "who was met is here"

              let known = PartyMove.rewrite world [ seen "Ledge Cave" true ] PartyMove.Stay None
              let after, _ = apply world known.Value
              Expect.equal after.Locations.Count world.Locations.Count "a place there is, never a second one (#368)"
          }

          test "one hero went: the party stays, a line says where, and what they find is there" {
              let ops = [ MoveParty cave; npc "Hermit" None ]
              let ahead = PartyMove.Ahead(bram, Some(PartyMove.Known cave))
              let after, events = apply world (PartyMove.rewrite world ops ahead None).Value
              Expect.equal after.PartyLocation beach "the party stays"

              Expect.equal
                  after.Apart
                  (Some
                      { Who = bram
                        Place = Some cave
                        Pages = 1 })
                  "the line"

              Expect.equal (bram' after).Location beach "the party never splits"
              Expect.equal after.Characters[CharacterId "hermit"].Location cave "met where the hero went"
              Expect.isTrue (events |> List.exists _.IsWentAhead) "an event"

              let made = [ seen "Old Ferry" true ]
              let question = asked made
              let choice = PartyMove.choose question (PartyMove.Alone bram) []
              let after, _ = apply world (PartyMove.rewrite world made choice None).Value

              Expect.equal
                  (after.Apart |> Option.bind _.Place)
                  (Some(LocationId "old-ferry"))
                  "a new place, not entered"

              Expect.equal after.PartyLocation beach "and the party stays"
          }

          test "the line: counts its pages, and goes when they are together, move or fight" {
              let once, _ = apply world [ GoAhead(bram, Some cave) ]
              let twice, _ = apply once [ GoAhead(bram, None) ]
              Expect.equal twice.Apart (Some { Who = bram; Place = None; Pages = 2 }) "the same hero"
              let other, _ = apply once [ GoAhead(mira, None) ]
              Expect.equal (other.Apart |> Option.map _.Pages) (Some 1) "another hero starts again"
              Expect.isNone (apply once [ Reunite ] |> fst).Apart "together"
              Expect.isNone (apply once [ MoveParty cave ] |> fst).Apart "moved"
              Expect.isEmpty (Invariants.check world once) "no broken invariant"

              let refused op =
                  let _, _, rejected = Decide.applyOps (ctx []) world [ op ]
                  Expect.isNonEmpty rejected $"{op}"

              refused (GoAhead(CharacterId "old-tam", None))
              refused (GoAhead(bram, Some beach))
          }

          test "why an act fails: the others are not with the hero who is away" {
              let there, _ = apply world [ MoveCharacter(CharacterId "old-tam", Place "ledge-cave") ]
              let away, _ = apply there [ GoAhead(bram, Some cave) ]
              let tam = away.Characters[CharacterId "old-tam"]

              Expect.equal
                  (World.notHere away (bram' away) tam)
                  "the others are not with Bram yet, where Old Tam is"
                  "Bram stands beside him"

              Expect.equal (World.notHere away (mira' away) tam) "Old Tam is not here" "Mira does not"
          }

          test "a sketch Decide would refuse is no place" {
              Expect.isNone (PartyMove.newPlace { sketch with Name = "  " }) "blank name"
              Expect.isNone (PartyMove.newPlace { sketch with Visual = "" }) "blank visual"
              Expect.isNone (PartyMove.newPlace { sketch with Name = "!!" }) "a name with no id"

              Expect.isSome
                  (PartyMove.newPlace { sketch with Name = "Ledge Cave" })
                  "a name that is taken is no refusal"

              let known, _ = apply world [ (PartyMove.newPlace { sketch with Name = "Ledge Cave" }).Value ]
              Expect.equal known.PartyLocation cave "the cave there is, never a second one (#368)"
          } ]
