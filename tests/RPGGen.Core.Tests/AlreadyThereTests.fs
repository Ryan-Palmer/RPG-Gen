/// "We are already there" (#589, docs/design/already-there.md): which words say it, of which place, and when it may be so.
module RPGGen.Core.Tests.AlreadyThereTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private beach = world.PartyLocation
let private cave = LocationId "ledge-cave"
let private wolf = CharacterId "wolf"

let private way toward tags : Exit =
    { To = toward
      Label = "that way"
      Tags = Set.ofList tags }

/// A place beside `next`, with a way to it and back.
let private beside next id name tags =
    let place =
        { world.Locations[cave] with
            Id = LocationId id
            Name = name
            Exits = [ way next [] ] }

    [ LocationCreated place; ExitAdded(next, way place.Id tags) ]

let private storyOf events : Page list =
    [ { NotebookTests.blank with
          Events = setupEvents @ events } ]

let private read events words =
    let pages = storyOf events
    AlreadyThere.read pages (Evolve.ofPages pages) words

let private may events place =
    let pages = storyOf events
    AlreadyThere.may pages (Evolve.ofPages pages) place

let private isAt place =
    function
    | Some(AlreadyThere.At found) -> found = place
    | _ -> false

[<Tests>]
let tests =
    testList
        "we are already there (#589)"
        [ test "the words that say where the party is" {
              for words in
                  [ "GM, we are already at the Ledge Cave."
                    "GM, we're already at the cave"
                    "dm: we’re in the ledge cave now!"
                    "Hey DM, we are at the cave already."
                    "We are already at the cave, GM."
                    "We are both at the cave, not on the beach."
                    "GM, we have already arrived at the Ledge Cave."
                    "GM, we've reached the cave."
                    "We are already at Ledge Cave."
                    "GM, we are already at the Ledge Cave, with Mira."
                    "GM, we are at the cave together with the old smith." ] do
                  Expect.isTrue (isAt cave (read [] words)) words

              for words in
                  [ "GM, are we already at the cave?"
                    "GM, we are already at the cave?"
                    "GM, we are not at the cave."
                    "GM, we are almost at the cave."
                    "GM, we are going to the cave."
                    "GM, we should be at the cave."
                    "GM, they are in the cave."
                    "GM, the wolf is in the cave."
                    "GM, we are already at the cave and Mira lights a torch."
                    "GM, we are already at the cave. Mira lights a torch."
                    "GM, we are already at the cave mouth."
                    "GM, we are at the cave with the wolf and Mira lights a torch."
                    "GM, we are at the mill."
                    "GM, we are already there."
                    "GM, we are in trouble."
                    "GM, we are at the ledge."
                    "Mira is at the cave." ] do
                  Expect.isNone (read [] words) words
          }

          test "two places of one name: the DM asks which" {
              let another = beside beach "sea-cave" "Sea Cave" []

              match read another "GM, we are already at the cave." with
              | Some(AlreadyThere.OneOf places) ->
                  Expect.equal (Set.ofList places) (Set.ofList [ cave; LocationId "sea-cave" ]) "both"
                  let asked = AlreadyThere.which (Evolve.ofPages (storyOf another)) places
                  Expect.stringContains asked "Sea Cave" "by name"
                  Expect.stringContains asked "Ledge Cave" "and the other"
              | other -> failtest $"{other}"

              Expect.isTrue (isAt cave (read another "GM, we are already at the Ledge Cave.")) "the whole name"

              let twin = beside beach "ledge-cave-2" "Ledge Cave" []

              match read twin "GM, we are already at the Ledge Cave." with
              | Some(AlreadyThere.OneOf places) ->
                  let asked = AlreadyThere.which (Evolve.ofPages (storyOf twin)) places
                  Expect.stringContains asked "on the map" "the same name: only the map can tell"
              | other -> failtest $"{other}"
          }

          test "a place that the players do not know is not read, so its name is not told" {
              Expect.isNone
                  (read (beside beach "vault" "Silent Vault" [ "hidden" ]) "GM, we are already at the vault.")
                  "hidden"
          }

          test "near by, with nothing in the way: they are there, those with them too, and no time goes by" {
              let pages = storyOf []
              let before = Evolve.ofPages pages
              let told = AlreadyThere.answer pages before " We are already at the cave. " cave
              let after = Evolve.fold before told.Events
              Expect.equal after.PartyLocation cave "there"
              Expect.isTrue (after.Party |> List.forall (fun id -> after.Characters[id].Location = cave)) "all of them"
              Expect.equal after.Clock before.Clock "no time"
              Expect.equal (told.Question, told.Requested) ("We are already at the cave.", []) "the player's words"
              Expect.stringContains told.Answer "Ledge Cave" "named"

              let told =
                  [ { pages.Head with
                        Asides = Some [ told ] } ]

              let stored = Evolve.ofPages told
              Expect.equal stored.PartyLocation cave "from the log"
              Expect.isTrue ((Road.known told stored).Been.Contains cave) "they have been there"

              let onMap = (Chart.ofPages told stored).Places |> List.find (fun place -> place.Id = cave)
              Expect.isTrue onMap.Here "the map has it so"
              Expect.equal onMap.Pages [ 0 ] "on this page"
              Expect.isTrue onMap.State.IsVisited "as a place where they have been"

              Expect.equal
                  (PartyMove.walkFor told stored "We go back to Cliff Foot.")
                  (Some beach)
                  "and they can walk back"

              Expect.isEmpty (Invariants.check before stored) "invariants"
          }

          test "two places on, through one that they know and that has nothing in it" {
              let inner = beside cave "inner-hall" "Inner Hall" []
              let hall = LocationId "inner-hall"
              let been = inner @ [ PartyMoved(cave, world.Party); PartyMoved(beach, world.Party) ]
              Expect.equal (may been hall) (Ok()) "open"
              Expect.equal (may inner hall) (Error AlreadyThere.NotReached) "through one where they have not been"

              Expect.equal
                  (may (been @ [ CharacterMoved(wolf, cave); AttitudeChanged(wolf, Hostile) ]) hall)
                  (Error AlreadyThere.NotReached)
                  "a foe between"
          }

          test "not where a foe waits, over a road, by a hidden, shut or hard way" {
              let refused events = may events cave = Error AlreadyThere.NotReached
              let foe = AttitudeChanged(wolf, Hostile)
              Expect.isTrue (refused [ CharacterMoved(wolf, cave); foe ]) "a foe there"

              Expect.isTrue
                  (refused
                      [ WayMeasured
                            { One = beach
                              Other = cave
                              Miles = 8
                              Terrain = Terrain.Open } ])
                  "a road"

              let toLocked = beside beach "loft" "Loft" [ "locked" ]
              Expect.equal (may toLocked (LocationId "loft")) (Error AlreadyThere.NotReached) "shut"
              let toHidden = beside beach "nook" "Nook" [ "hidden" ]
              Expect.equal (may toHidden (LocationId "nook")) (Error AlreadyThere.NotReached) "hidden"

              let hard =
                  DcSet
                      { Against = Obstacles.way beach cave
                        Check = SkillCheck Athletics
                        Difficulty = Medium }

              Expect.isTrue (refused [ hard ]) "hard"
              Expect.equal (may [ foe ] cave) (Ok()) "a foe where the log still has them is left behind"
              Expect.equal (may [] beach) (Error AlreadyThere.AlreadySo) "here"
              Expect.equal (may [] (LocationId "nowhere")) (Error AlreadyThere.NotReached) "no such place"
          }

          test "a foe who fled to the way between bars no place where they have been, as on the map" {
              let hall = LocationId "inner-hall"

              let been =
                  beside cave "inner-hall" "Inner Hall" []
                  @ [ PartyMoved(cave, world.Party)
                      PartyMoved(hall, world.Party)
                      PartyMoved(beach, world.Party)
                      AttitudeChanged(wolf, Hostile) ]

              Expect.equal (may (been @ [ CharacterMoved(wolf, cave) ]) hall) (Ok()) "between"
              Expect.equal (may (been @ [ CharacterMoved(wolf, hall) ]) hall) (Error AlreadyThere.NotReached) "there"
          }

          test "the DM's answer never has them where the log has not" {
              let pages = storyOf []
              let before = Evolve.ofPages pages

              let corrected question answer =
                  (AlreadyThere.corrected
                      pages
                      before
                      { Question = question
                        Answer = answer
                        Requested = []
                        Rejected = []
                        Events = [] })
                      .Answer

              for question, answer in
                  [ "Are we at the cave now?", "You are standing at the Ledge Cave, out of the rain."
                    "GM, we are already at the Ledge Cave, and Mira is cold.", "You're already in the Ledge Cave."
                    "Where are we?", "You are both at the Ledge Cave." ] do
                  let told = corrected question answer

                  if question.Contains "the cave" then
                      Expect.equal told answer "the whole name only"
                  else
                      Expect.stringContains told "Cliff Foot" question
                      Expect.stringContains told "We are already at" "and how to put it right"

              for question, answer in
                  [ "Where are we?", "You are at Cliff Foot."
                    "Where are we?", "You are at Cliff Foot, and the Ledge Cave is above you."
                    "How far is the Ledge Cave?", "You are at the Ledge Cave in an hour."
                    "Are we at the Ledge Cave?", "You are not at the Ledge Cave yet." ] do
                  Expect.equal (corrected question answer) answer question
          }

          test "every refusal of a place says the same, and nothing of what waits" {
              let pages = storyOf [ CharacterMoved(wolf, cave); AttitudeChanged(wolf, Hostile) ]
              let told = AlreadyThere.answer pages (Evolve.ofPages pages) "GM, we are at the cave." cave
              Expect.isEmpty told.Events "nothing changes"
              Expect.isFalse (told.Answer.Contains "Wolf") "no word of it"

              let hard =
                  storyOf
                      [ DcSet
                            { Against = Obstacles.way beach cave
                              Check = SkillCheck Athletics
                              Difficulty = Medium } ]

              let other = AlreadyThere.answer hard (Evolve.ofPages hard) "GM, we are at the cave." cave
              Expect.equal other.Answer told.Answer "the same words"
          }

          test "not in a fight, nor when nobody can walk" {
              let pages = storyOf []
              let before = Evolve.ofPages pages

              let fight =
                  { Round = 1
                    Order = []
                    Timers = []
                    StartedOnPage = 0
                    Fled = None
                    Edges = None }

              let fighting = Evolve.fold before [ FightBegan fight ]
              Expect.equal (AlreadyThere.may pages fighting cave) (Error AlreadyThere.InAFight) "a fight"

              match may [ for hero in before.Party -> ConditionAdded(hero, Unconscious, None) ] cave with
              | Error(AlreadyThere.Held _) -> ()
              | other -> failtest $"{other}"
          }

          test "not where an event waits, and free beside it" {
              let arced = ArcTests.placed ()
              let there = LocationId "gull-inn"
              let home = arced.PartyLocation

              let inn =
                  { arced.Locations[home] with
                      Id = there
                      Name = "The Gull Inn"
                      Exits = [ way home [] ] }

              let yard =
                  { inn with
                      Id = LocationId "yard"
                      Name = "Back Yard" }

              let world =
                  Evolve.fold
                      arced
                      [ LocationCreated inn
                        LocationCreated yard
                        ExitAdded(home, way there [])
                        ExitAdded(home, way yard.Id [])
                        BeatReached(BeatKey "a2", 2) ]

              let turning = Evolve.fold world [ BeatReached(BeatKey "a4", 3); BeatReached(BeatKey "a1", 3) ]
              let waits place = StoryArc.atParty { turning with PartyLocation = place } |> List.isEmpty |> not
              Expect.isTrue (waits there) "the turning point waits at the inn"
              Expect.equal (AlreadyThere.may [] turning there) (Error AlreadyThere.NotReached) "so they must go there"
              Expect.equal (AlreadyThere.may [] turning yard.Id) (Ok()) "the yard is free"
          } ]
