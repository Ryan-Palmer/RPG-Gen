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

          test "two places on" {
              let inner = beside cave "inner-hall" "Inner Hall" []
              let hall = LocationId "inner-hall"
              let been = inner @ [ PartyMoved(cave, world.Party); PartyMoved(beach, world.Party) ]
              Expect.equal (may been hall) (Ok()) "open"
              Expect.equal (may inner hall) (Ok()) "through one where they have not been"
          }

          test
              "the page is believed past a foe, a walk and a hard way; not past a shut way or a march of days, and the answer says which" {
              let foe = AttitudeChanged(wolf, Hostile)

              let road miles =
                  WayMeasured
                      { One = beach
                        Other = cave
                        Miles = miles
                        Terrain = Terrain.Open }

              let hard =
                  DcSet
                      { Against = Obstacles.way beach cave
                        Check = SkillCheck Athletics
                        Difficulty = Hard }

              for name, events in
                  [ "a foe there", [ CharacterMoved(wolf, cave); foe ]
                    "a foe left behind", [ foe ]
                    "two hours of road", [ road 6 ]
                    "a hard way", [ hard ] ] do
                  Expect.equal (may events cave) (Ok()) name

              let refused events place bar (says: string) =
                  let pages = storyOf events
                  let world = Evolve.ofPages pages
                  Expect.equal (AlreadyThere.may pages world place) (Error bar) says
                  let told = AlreadyThere.answer pages world "GM, we are there." place
                  Expect.isEmpty told.Events "nothing changes"
                  Expect.stringContains told.Answer says "and why"

              refused [ road 60 ] cave AlreadyThere.TooFar "more than a day's march"

              refused
                  (beside beach "loft" "Loft" [ "locked" ])
                  (LocationId "loft")
                  AlreadyThere.NoWay
                  "no way that you know"

              refused
                  (beside beach "nook" "Nook" [ "hidden" ])
                  (LocationId "nook")
                  AlreadyThere.NoWay
                  "no way that you know"

              Expect.equal (may [] beach) (Error AlreadyThere.AlreadySo) "here"
              Expect.equal (may [] (LocationId "nowhere")) (Error AlreadyThere.NoWay) "no such place"
          }

          test "a line for the next page that says it first begins that page there, however it goes on" {
              let world = Evolve.ofPages (storyOf [])
              let begins words = AlreadyThere.begins (storyOf []) world words
              let put words = AlreadyThere.put (storyOf []) world false words

              for words in
                  [ "We are already at the Ledge Cave, at the mouth, with Old Tam. Mira kneels and feels the sand."
                    "We are already at Ledge Cave, standing before the wolf. 'Here, boy.'"
                    "We're already in the cave and Mira lights a torch."
                    "We have already reached the Ledge Cave. \"Hello?\""
                    "We are at the cave already. Mira lights a torch."
                    "We are both already at the cave, so Bram sits down. What is that smell?" ] do
                  match begins words with
                  | Some said ->
                      Expect.equal (Evolve.fold world said.Events).PartyLocation cave words
                      Expect.isNone (put words) "the line is played"
                  | None -> failtest words

              for words in
                  [ "We are already at the Ledge Cave."
                    "We are at the cave already!"
                    "We are already at the cave, out on the ledge." ] do
                  Expect.isNone (begins words) words

                  Expect.equal (put words) (Some(SheetTalk.whole words)) "the DM's, with no page"

              for words in
                  [ "We are almost at the cave. Mira lights a torch."
                    "We are already almost at the cave. Mira lights a torch."
                    "We are not at the cave. Mira lights a torch."
                    "We are not already at the cave, so we go there."
                    "Are we already at the cave? Mira lights a torch."
                    "We are already at the cave, aren't we? Mira lights a torch."
                    "If we are already at the cave, Mira lights a torch."
                    "We are already at the cave mouth. Mira lights a torch."
                    "We are already at the cave's edge. Mira lights a torch."
                    "We are already on our way to the cave. Mira lights a torch."
                    "We are at the cave and the wolf has already gone."
                    "We were already at the cave when it rained. Mira lights a torch."
                    "\"We are already at the cave,\" says Mira. Bram laughs."
                    "Mira is already at the cave. Bram waits."
                    "They are already at the cave. Bram waits."
                    "We are already at the mill. Mira lights a torch."
                    "We are already at Cliff Foot. Mira lights a torch." ] do
                  Expect.isNone (begins words) words
                  Expect.isNone (put words) words
          }

          test "a line that cannot be so is the DM's: why, and no page that argues" {
              let pages =
                  storyOf
                      [ WayMeasured
                            { One = beach
                              Other = cave
                              Miles = 60
                              Terrain = Terrain.Open } ]

              let world = Evolve.ofPages pages

              for words, question in
                  [ "We are already at the cave, out of the rain. Mira lights a torch.",
                    "We are already at the cave, out of the rain."
                    "We are already at the cave and Mira lights a torch.", "We are already at Ledge Cave." ] do
                  Expect.isNone (AlreadyThere.begins pages world words) words

                  match AlreadyThere.put pages world false words with
                  | Some put ->
                      Expect.equal (put.Question, put.Act) (question, None) words
                      Expect.isSome (AlreadyThere.read pages world put.Question) "which the DM's code reads"
                  | None -> failtest words
          }

          test "whom the plot step took from the place is there again, and whom the words name comes along" {
              let tam = CharacterId "old-tam"

              // The page has the party with Tam in the cave; the log has them on the beach, and the plot step took him there.
              let pages =
                  storyOf [ CharacterMoved(tam, cave) ]
                  @ [ { NotebookTests.blank with
                          Number = 1
                          Narration = "In the Ledge Cave Old Tam counts the coins."
                          Arced = Some [ CharacterMoved(tam, beach) ] } ]

              let after pages words place =
                  let world = Evolve.ofPages pages
                  Evolve.fold world (AlreadyThere.answer pages world words place).Events

              let world = after pages "We are already at the cave." cave
              Expect.equal (world.PartyLocation, world.Characters[tam].Location) (cave, cave) "back"

              // Taken from a third place, they were met where the log has the party: they stay.
              let elsewhere =
                  pages
                  |> List.map (fun page ->
                      if page.Number = 0 then
                          { page with
                              Events =
                                  page.Events
                                  @ beside cave "nook" "Nook" []
                                  @ [ CharacterMoved(tam, LocationId "nook") ] }
                      else
                          page)

              let world = after elsewhere "We are already at the cave." cave
              Expect.equal (world.PartyLocation, world.Characters[tam].Location) (cave, beach) "stays"

              let named = after (storyOf []) "We are already at the cave, with Old Tam." cave
              Expect.equal named.Characters[tam].Location cave "named"
              let other = after (storyOf []) "We are already at the cave." cave
              Expect.equal other.Characters[tam].Location beach "not named, and there by himself"
          }

          test "where are we: the log's place, and what to say when the last page names another" {
              let told narration =
                  let pages =
                      storyOf []
                      @ [ { NotebookTests.blank with
                              Number = 1
                              Narration = narration } ]

                  AlreadyThere.whereText pages (Evolve.ofPages pages)

              Expect.equal (told "The rain falls.") "You are at Cliff Foot." "nothing else named"

              Expect.equal
                  (told "They reached the Ledge Cave at last.")
                  "You are at Cliff Foot. If the page has you at Ledge Cave, say \"We are already at Ledge Cave\"."
                  "another named"

              // The player's words of the page before, when the last names no place.
              let pages =
                  storyOf []
                  @ [ for number, words in [ 1, "Back at the Ledge Cave, Mira lights a torch."; 2, "Mira listens." ] do
                          { NotebookTests.blank with
                              Number = number
                              Input = words
                              Narration = "The wind is cold." } ]

              Expect.stringContains
                  (AlreadyThere.whereText pages (Evolve.ofPages pages))
                  "say \"We are already at Ledge Cave\""
                  "a page later"

              Expect.equal (told "\"The Ledge Cave is dry,\" says Old Tam.") "You are at Cliff Foot." "only spoken of"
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

          test "what waits there does not bar it: the page has them there" {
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

              let turning = Evolve.fold world [ BeatReached(BeatKey "a4", 3); BeatGone(BeatKey "a1", 3) ]
              let waits place = StoryArc.atParty { turning with PartyLocation = place } |> List.isEmpty |> not
              Expect.isTrue (waits there) "the turning point waits at the inn"
              Expect.equal (AlreadyThere.may [] turning there) (Ok()) "and it is met"
              Expect.equal (AlreadyThere.may [] turning yard.Id) (Ok()) "the yard is free"
          } ]
