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
        [ test "words that stay here keep the party, unless they go on from here themselves" {
              for words in
                  [ "We stay here."
                    "We stay here while Tam climbs down to the water."
                    "Enough walking. We wait here, and if somebody comes we call out."
                    "We stay here. Tam, do you see anything?"
                    $"We remain at {World.placeName world world.PartyLocation} but Mira looks over the edge first." ] do
                  Expect.isTrue (PartyMove.staysHere world words) words

              for words in
                  [ "Should we stay here?"
                    "We stay here?"
                    "We wait here until dawn, then go to the cave."
                    "We stay here for an hour. After that we walk to the cave."
                    "Tam stays here. We look around."
                    "We go to the cave and stay there."
                    "We do not stay here." ] do
                  Expect.isFalse (PartyMove.staysHere world words) words
          }

          test "a party that got away stays where it ran to, and the people of the fight are made once (#585)" {
              let foe name =
                  CreateCharacter
                      { Name = name
                        Pronouns = None
                        Concept = "a robber"
                        Visual = "a robber"
                        Description = "a robber"
                        StatBlock = Some "bandit"
                        Attitude = Hostile
                        Place = Place "here"
                        Carrying = [] }

              let ops =
                  [ foe "Old Tam"
                    foe "Rask"
                    seen "Low Tunnel" true
                    seen "Old Ferry" false
                    MoveParty(LocationId "nowhere")
                    MoveCharacter(mira, Place "ledge-cave")
                    SetFact("tide", "rising") ]

              let fled = [ PartyMoved(cave, world.Party); FightEnded FightEnd.Fled ]
              let after = Evolve.fold world fled
              let kept, dropped = PartyMove.afterFlight world after fled ops

              Expect.equal
                  kept
                  [ foe "Rask"; seen "Low Tunnel" false; seen "Old Ferry" false; SetFact("tide", "rising") ]
                  "what is left: the new place is made, and nobody is in it"

              Expect.equal dropped.Length 4 "the others"
              Expect.isTrue (PartyMove.isStopped dropped) "they stop"
              Expect.isFalse (PartyMove.isStopped [ foe "Old Tam" ]) "only a person made twice"

              Expect.isTrue (PartyMove.isAway world fled) "they got away"
              Expect.isFalse (PartyMove.isAway world [ FightEnded FightEnd.Won ]) "they won"

              Expect.equal (PartyMove.afterFlight world world [ FightEnded FightEnd.Won ] ops) (ops, []) "a won fight"

              Expect.equal (PartyMove.afterFlight world world [] ops) (ops, []) "a fight that goes on"

              let onTo = [ MoveParty beach; foe "Rask" ]
              Expect.equal (PartyMove.afterFlight world after fled onTo) (onTo, []) "on to a place that is there"

              // The walk that the page began with is no getting away (#574): `after` is where they walked to.
              let walked = [ PartyMoved(cave, world.Party); FightEnded FightEnd.Won ]
              Expect.equal (PartyMove.afterFlight after after walked ops) (ops, []) "walked there, then fought"

              let elsewhere =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.map (fun id person ->
                              if List.contains id world.Party then person else { person with Location = cave }) }

              Expect.equal
                  (PartyMove.afterFlight elsewhere after fled [ foe "Old Tam" ])
                  ([ foe "Old Tam" ], [])
                  "one of the same name who was not there"
          }

          test "asked only when the answer shows a move that does not land" {
              let asked ops = PartyMove.question world ops

              Expect.isNone (asked [ SetFact("tide", "rising") ]) "no sign of a move"
              Expect.isNone (asked [ MoveParty cave ]) "a move that lands is the Resolver's own"
              Expect.isNone (asked [ seen "Old Ferry" true ]) "an entering CreateLocation lands"
              Expect.isNone (asked [ seen "Old Ferry" false; MoveParty cave ]) "a place seen, and a move that lands"
              Expect.isNone (asked [ MoveCharacter(mira, Place "here") ]) "a member moved here is not a sign"

              Expect.equal
                  (asked [ MoveParty beach ])
                  (Some
                      { Here = beach
                        Created = []
                        Known = None })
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
                  (Some
                      { Here = beach
                        Created = []
                        Known = None })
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

          test
              "an answer that works at a known place near by which the words name is asked about, and sure answers move them" {
              let tag = SetTag(Location cave, "barred")
              let known = SetFact("tide", "rising")
              let asked words ops = PartyMove.atKnown [] world words ops
              let words = "We carry Tam to the cave and sleep there."
              let question = Expect.wantSome (asked words [ known; tag ]) "asked"
              Expect.equal question.WhereWords [ "ONE"; "NEW" ] "that place, or somewhere else"

              for words, ops in
                  [ "We carry Tam away and sleep.", [ tag ]
                    words, [ known ]
                    words, [ SetTag(Location beach, "wet") ]
                    words, [ tag; MoveParty cave ]
                    words, [ tag; seen "Old Ferry" false ] ] do
                  Expect.isNone (asked words ops) $"{words} {ops}"

              let where one = [ odds [ "ONE", one; "NEW", 1.0 - one ]; odds [ "ONE", one; "NEW", 1.0 - one ] ]
              Expect.equal (PartyMove.choose question true (where 0.9)) (PartyMove.GoKnown cave) "sure"
              Expect.equal (PartyMove.choose question true (where 0.6)) PartyMove.Stay "a doubt"

              Expect.equal
                  (PartyMove.choose question true (where 0.1))
                  PartyMove.Stay
                  "on the way: no new place is made"

              Expect.equal (PartyMove.choose question false (where 0.9)) PartyMove.Stay "somebody is still here"

              Expect.equal
                  (PartyMove.rewrite world [ known; tag ] (PartyMove.GoKnown cave) None)
                  (Some [ known; MoveParty cave; tag ])
                  "what came before happens here"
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
                  "a name that is taken is no refusal"

              let known, _ = apply world [ (PartyMove.newPlace { sketch with Name = "Ledge Cave" }).Value ]
              Expect.equal known.PartyLocation cave "the cave there is, never a second one (#368)"
          }

          test "the button for a place near by takes them there, unless something stops them (#435)" {
              let page number events : Page =
                  { NotebookTests.blank with
                      Number = number
                      Events = events }

              let after events = [ page 0 (setupEvents @ events) ]

              let goes events rolls toward =
                  let pages = after events
                  PartyMove.press pages (Evolve.ofPages pages) [] rolls toward = Some(PartyMove.Goes toward)

              let rolledFor check who isWon =
                  let die =
                      { Faces = [ 10 ]
                        Kept = 10
                        Modifier = 0
                        Total = 10
                        Advantage = Normal }

                  Checked(who, check, 12, die, isWon)

              let rolled = rolledFor (SkillCheck Athletics)

              let road =
                  WayMeasured
                      { One = beach
                        Other = cave
                        Miles = 8
                        Terrain = Terrain.Open }

              Expect.isTrue (goes [] [] cave) "nothing stops them"
              Expect.isTrue (goes [] [ rolled mira true; rolled (CharacterId "wolf") false ] cave) "no hero lost a roll"
              Expect.isTrue (goes [ LifeChanged(mira, Dead) ] [] cave) "the dead hold nobody back"

              Expect.isTrue
                  (goes [ AttitudeChanged(CharacterId "wolf", Hostile) ] [] cave)
                  "a foe here has not attacked"

              for check in [ SkillCheck Perception; SkillCheck Investigation; SkillCheck Stealth; AbilityCheck Wisdom ] do
                  Expect.isTrue (goes [] [ rolledFor check mira false ] cave) $"{check}: they get there all the same"

              for check in [ SkillCheck Athletics; SkillCheck Survival; AbilityCheck Strength; SavingThrow Dexterity ] do
                  Expect.isFalse
                      (goes [] [ rolledFor check mira false ] cave)
                      $"{check}: a lost roll that the way asked for"

              Expect.isFalse (goes [ LifeChanged(mira, Down) ] [] cave) "a member down"
              Expect.isFalse (goes [ ConditionAdded(mira, Unconscious, None) ] [] cave) "one who cannot act"
              Expect.isFalse (goes [ ConditionAdded(mira, Grappled, None) ] [] cave) "one held"
              Expect.isFalse (goes [] [] beach) "they are there"
              Expect.isFalse (goes [] [] (LocationId "nowhere")) "no such place"
              Expect.isFalse (goes [ road ] [] cave) "a road is a journey"

              Expect.isFalse
                  (goes [ road; AttitudeChanged(CharacterId "wolf", Hostile) ] [] cave)
                  "a road that a foe bars is no few steps"
          }

          test
              "a press for a place near by rolls for nothing, unless a foe, a danger or captors stand against it (#435)" {
              let act kind : PlannedAction =
                  { Actor = mira
                    Intent = "climbs"
                    Kind = kind }

              let checks =
                  [ act (Check("slick rock", SkillCheck Athletics, Hard, Normal, None))
                    act (Contest(SkillCheck Athletics, CharacterId "wolf", SkillCheck Athletics)) ]

              let attack = act (Attack(CharacterId "wolf", None))

              let planned events toward =
                  let pages =
                      [ { NotebookTests.blank with
                            Events = setupEvents @ events } ]

                  PartyMove.withoutRolls pages (Evolve.ofPages pages) toward (checks @ [ attack ])

              let foe = AttitudeChanged(CharacterId "wolf", Hostile)
              let free = planned [] cave
              Expect.isTrue (free |> List.truncate 2 |> List.forall _.Kind.IsNoRoll) "no die for the going"
              Expect.equal (List.last free) attack "an attack is not the going"
              Expect.equal (planned [ foe ] cave) (checks @ [ attack ]) "a foe here who can attack"

              Expect.notEqual
                  (planned [ foe; ConditionAdded(CharacterId "wolf", Unconscious, None) ] cave)
                  (checks @ [ attack ])
                  "one who cannot"

              Expect.equal (planned [] beach) (checks @ [ attack ]) "nowhere to go"
          }

          test "a member down or held keeps them there, by name (#435)" {
              let kept events =
                  let pages =
                      [ { NotebookTests.blank with
                            Events = setupEvents @ events } ]

                  match PartyMove.press pages (Evolve.ofPages pages) [] [] cave with
                  | Some(PartyMove.Kept(_, why)) -> why
                  | _ -> ""

              Expect.equal
                  (kept [ LifeChanged(mira, Down) ])
                  $"{(Evolve.fold Evolve.empty setupEvents).Characters[mira].Name} cannot walk and nobody leaves without them"
                  "down"

              Expect.equal
                  (kept [ ConditionAdded(mira, Restrained, None) ])
                  $"{(Evolve.fold Evolve.empty setupEvents).Characters[mira].Name} is held fast and nobody leaves without them"
                  "held"

              Expect.equal (kept []) "" "nobody"
          }

          test "code makes the button's move where the answer left it out, and the rules never refuse it (#435)" {
              let goTo = PartyMove.goTo world cave
              let fact = SetFact("tide", "rising")
              Expect.isNone (goTo [ fact; MoveParty cave ]) "the answer's own"
              Expect.isNone (goTo [ MoveCharacter(mira, Place "ledge-cave") ]) "and by a member's name"
              Expect.isNone (goTo [ StartFight([ CharacterId "wolf" ], false, "It leaps.") ]) "a fight that begins"
              Expect.equal (goTo []) (Some [ MoveParty cave ]) "nothing written"
              Expect.equal (goTo [ MoveParty beach; fact ]) (Some [ MoveParty cave; fact ]) "a move to where they were"

              Expect.equal
                  (goTo [ fact; seen "Old Ferry" true; fact ])
                  (Some [ fact; MoveParty cave; seen "Old Ferry" false; fact ])
                  "elsewhere: the place is made, and they are not in it"

              for ops in
                  [ []
                    [ MoveParty beach ]
                    [ seen "Old Ferry" true ]
                    [ seen "Ledge Cave" true ]
                    [ MoveParty cave; MoveParty beach ] ] do
                  let after, _ = apply world (goTo ops |> Option.defaultValue ops)
                  Expect.equal after.PartyLocation cave $"{ops}"
          }

          test "what the answer finds here lies where the button took them, not where they left (#582)" {
              let tamId = CharacterId "old-tam"

              let ledger destination =
                  CreateItem
                      { Name = "Sodden Ledger"
                        Description = "A wet book."
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination destination
                        Quantity = 1 }

              let played ops = apply world (PartyMove.goTo world cave ops |> Option.get) |> fst
              let holder (after: World) = after.Items[ItemId "sodden-ledger"].Holder
              let found = played [ SetFact("tide", "rising"); ledger "here"; SetFact("wind", "north") ]
              Expect.equal (holder found) (InLocation cave) "found on the way or on arrival"
              // One that lay there already: the rules drop the copy only while the party stands there (`FoundTwice.standing`).
              let known, _ = apply world [ ledger "here" ]

              Expect.equal
                  (PartyMove.goTo known cave [ ledger "here" ])
                  (Some [ ledger "here"; MoveParty cave ])
                  "known"

              let met = PartyMove.goTo world cave [ npc "Harl" None ]
              Expect.equal met (Some [ npc "Harl" None; MoveParty cave ]) "a person"

              let side = played [ seen "Side Cave" false ]

              Expect.isTrue
                  (side.Locations[cave].Exits |> List.exists (fun way -> way.To = LocationId "side-cave"))
                  "a way seen there"

              // What the answer does with it, it does before they go, with whoever is there.
              let given =
                  played [ ledger "here"; TransferItem(ItemId "sodden-ledger", Destination(Id.character tamId)) ]

              Expect.equal (holder given) (HeldBy tamId) "given to somebody they leave"

              let taken =
                  played [ ledger "here"; TransferItem(ItemId "sodden-ledger", Destination(Id.character mira)) ]

              Expect.equal (holder taken) (HeldBy mira) "picked up"

              Expect.equal
                  (holder (played [ ledger (Id.location beach) ]))
                  (InLocation beach)
                  "named as where they left"

              let dropped =
                  played [ ledger (Id.character mira); TransferItem(ItemId "sodden-ledger", Destination "here") ]

              Expect.equal (holder dropped) (InLocation beach) "put down before they go"
          } ]
