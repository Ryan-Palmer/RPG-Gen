/// A page that is only a journey (#348, docs/design/travel.md section 13), and the lengths asked for behind the page.
module RPGGen.Engine.Tests.JourneyStepTests

open System.Net.Http
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private here = world.PartyLocation
let private ford = LocationId "far-ford"

let private made =
    let exit toward label : Exit =
        { To = toward
          Label = label
          Tags = Set.empty }

    [ LocationCreated
          { world.Locations[here] with
              Id = ford
              Name = "Far Ford"
              Exits = [] }
      ExitAdded(here, exit ford "the long road")
      ExitAdded(ford, exit here "the road back") ]

let private road count =
    WayMeasured
        { One = here
          Other = ford
          Miles = count
          Terrain = Terrain.Open }

let private pagesWith events =
    [ { blank 0 with
          Events = setupEvents @ made @ events } ]

let private header = PipelineTests.header

let private draftWith seed pages =
    let journey = Expect.wantSome (Road.alone pages (Evolve.ofPages pages) ford) "a road"
    JourneyStep.draft { header with Seed = seed } pages "We go to Far Ford." journey

let private stopIn (page: Page) =
    page.Events
    |> List.tryPick (function
        | RoadStopped stop -> Some stop
        | _ -> None)

/// Drafts over many seeds: with a stop, and without.
let private drafts =
    lazy
        ([ 1UL .. 400UL ]
         |> List.map (fun seed -> draftWith seed (pagesWith [ road 8 ]))
         |> List.partition (fun (page, _) -> (stopIn page).IsSome))

let private odds answer (words: string list) =
    Some(Map [ for word in words -> word, (if word = answer then 0.97 else 0.01) ])

let private measured answer =
    let asked = System.Collections.Concurrent.ConcurrentQueue<string>()

    let ask: RoadStep.Ask =
        fun agent _ _ words ->
            asked.Enqueue agent
            Task.FromResult(odds (if agent = "waycheck" then answer else "YES") words)

    let events = (RoadStep.measureNew ask (pagesWith [])).GetAwaiter().GetResult()

    events
    |> List.filter (function
        | WayMeasured way -> Set [ way.One; way.Other ] = Set [ here; ford ]
        | _ -> false),
    List.ofSeq asked

/// What every threat's words must say: how far off, and that nothing has happened yet.
let private distance = "(ay ahead|ay off|way to go|some way between)"

let private notYet = "(yet|came no closer|only the stare|no blow)"

/// One turn on the road to the ford, played with a Narrator that says one thing: the page and what it was asked.
let private playedBy (sent: Shared.PlayerTurn) pages seed (narration: string) =
    task {
        let requests = System.Collections.Concurrent.ConcurrentQueue<string>()
        let narrator = new NarrationTests.StubChat([ narration ]) :> IChatClient

        let listening =
            { new IChatClient with
                member _.GetResponseAsync(messages, options, ct) = narrator.GetResponseAsync(messages, options, ct)

                member _.GetStreamingResponseAsync(messages, options, ct) =
                    messages |> Seq.iter (fun message -> requests.Enqueue message.Text)
                    narrator.GetStreamingResponseAsync(messages, options, ct)

                member _.GetService(_, _) = null
                member _.Dispose() = () }

        let engine =
            { Shared.create (new HttpClient(new JoinStepTests.Answers([]))) Llm.defaults with
                Narrator = Llm.agent listening "narrator" "" 0.0f }

        let shown = System.Collections.Concurrent.ConcurrentQueue<string>()

        let! turned =
            Pipeline.turnOrAsk
                engine
                { header with Seed = seed }
                pages
                sent
                (function
                | Shared.NarrationDelta delta -> shown.Enqueue delta
                | _ -> ())
                CancellationToken.None

        match turned with
        | Ok(Shared.Written page) -> return page, String.concat "\n" requests, String.concat "" shown
        | other -> return failtest $"no page: {other}"
    }

let private playedOn pages seed narration =
    playedBy
        { Shared.PlayerTurn.first "We go to Far Ford." with
            Toward = Some ford }
        pages
        seed
        narration

let private played seed narration = playedOn (pagesWith [ road 8 ]) seed narration

/// The button for the cave above the beach (#435), with these answers of the Resolver: the page, where they are after it,
/// and what the Resolver and the side questions were asked.
let private cave = LocationId "ledge-cave"

let private caveBeside (place: LocationId) (location: Location) =
    [ LocationCreated
          { location with
              Id = cave
              Name = "Ledge Cave"
              Exits = [] }
      ExitAdded(
          place,
          { To = cave
            Label = "up the rock"
            Tags = Set.empty }
      )
      ExitAdded(
          cave,
          { To = place
            Label = "down the rock"
            Tags = Set.empty }
      ) ]

let private playedTaking (time: TimePassed) (pages: Page list) (act: ActionKind) (words: string) toward answers =
    task {
        let climb: PlannedAction =
            { Actor = (Evolve.ofPages pages).Party.Head
              Intent = "climbs the rock"
              Kind = act }

        let answer ops () =
            Json.serialize
                { Beat = "They climb."
                  Time = time
                  Ops = ops
                  Reply = None
                  Illustration = { Shot = "shot"; Mood = "mood" }
                  Summary = "They climbed." }

        let resolver = new AskPersonTests.Scripted(answers |> List.map answer)
        let side = new JoinStepTests.Answers([])
        let agent name client = Llm.agent client name "" 0.0f

        let engine =
            { Shared.create (new HttpClient(side)) Llm.defaults with
                Notebook = false
                Interpreter =
                    agent
                        "interpreter"
                        (new AskPersonTests.Scripted([ fun () -> Json.serialize { Actions = [ climb ] } ]))
                Resolver = agent "resolver" resolver
                Narrator = agent "narrator" (new NarrationTests.StubChat([ "The cave is dry." ])) }

        let! turned =
            Pipeline.turnOrAsk
                engine
                header
                pages
                { Shared.PlayerTurn.first words with
                    Toward = if toward then Some cave else None }
                ignore
                CancellationToken.None

        match turned with
        | Ok(Shared.Written page) ->
            return page, (Evolve.ofPages (pages @ [ page ])).PartyLocation = cave, resolver.Requests, side.Asked
        | other -> return failtest $"no page: {other}"
    }

let private playedFrom pages act words toward (answers: Op list list) =
    playedTaking (Moments 6) pages act words toward answers

let private playedWith (words: string) (isArcs: bool) (events: Event list) toward (answers: Op list list) =
    let made = caveBeside here world.Locations[here]

    let pages =
        if isArcs then
            pagesWith events
            |> List.map (fun page -> if page.Number = 0 then { page with Arced = Some made } else page)
        else
            pagesWith (made @ events)

    playedFrom pages (Check("slick rock", SkillCheck Athletics, Hard, Normal, None)) words toward answers

/// With words that name no place, unless the button is pressed.
let private pressedAfter isArcs events toward answers =
    playedWith (if toward then "We go to Ledge Cave." else "We look for a way on.") isArcs events toward answers

let private pressed = pressedAfter false []

/// The way up to the cave is shut.
let private caveShut =
    WayShut
        { One = here
          Other = LocationId "ledge-cave"
          Seen = "A rockfall fills the way."
          Open = "The way is clear."
          Until = Opener.Happened(BeatKey "b1") }

let private wolfHere =
    Decide.applyOps
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }
        world
        [ CreateCharacter
              { Name = "Wolf"
                Pronouns = None
                Concept = "a wolf"
                Visual = "a grey wolf"
                Description = "It waits."
                StatBlock = Some "wolf"
                Attitude = Hostile
                Place = Place "here"
                Carrying = [] } ]
    |> fun (_, events, _) -> events

[<Tests>]
let tests =
    testList
        "a journey's page (#348)"
        [ test "how long it takes, as somebody would say it" {
              for minutes, words in
                  [ 20, "half an hour"
                    60, "an hour"
                    95, "an hour and a half"
                    160, "two and a half hours"
                    480, "eight hours" ] do
                  Expect.equal (JourneyStep.howLong minutes) words $"{minutes}"
          }

          test "one with nothing on the way ends at the place, and says so" {
              for page, note in snd drafts.Value do
                  let note = Expect.wantSome note "the Narrator's"
                  let after = Evolve.ofPages (pagesWith [ road 8 ] @ [ page ])
                  Expect.equal after.PartyLocation ford "there"
                  Expect.stringContains page.Beat "they come to Far Ford" "told"
                  Expect.stringContains note "Nothing happens on the way" "and the Narrator is held to it"

                  Expect.stringContains note "they have come to Far Ford and are there" "arrived, not in sight of it"

                  Expect.equal page.Cast (Some []) "nobody new"
          }

          test "the nights are told in their order: the walking before each camp, and what is left after the last" {
              let beat miles =
                  [ 1UL .. 400UL ]
                  |> List.map (fun seed -> draftWith seed (pagesWith [ road miles ]) |> fst)
                  |> List.find (stopIn >> Option.isNone)
                  |> _.Beat

              Expect.stringContains
                  (beat 33)
                  "They walk for eight hours and camp by the road for the night. The day after, they walk for three hours,"
                  "one night"

              Expect.stringContains
                  (beat 60)
                  "camp by the road for the night. They walk all the next day and camp again. The day after, they walk for four hours,"
                  "two"

              Expect.stringContains (beat 84) "They walk all day for two days more and camp each night." "three"
          }

          test "code tells the whole of a page with nights, each as many as there were, and the hour it ends at" {
              for miles, words in
                  [ 33, [ "a night|second day" ]; 60, [ "two nights|third day" ]; 84, [ "three nights|fourth day" ] ] do
                  let ways =
                      [ 1UL .. 60UL ]
                      |> List.map (fun seed -> draftWith seed (pagesWith [ road miles ]))
                      |> List.filter (fun (page, _) -> (stopIn page).IsNone)

                  for page, note in ways do
                      Expect.isNone note "no other author"
                      Expect.stringContains page.Narration "Far Ford" "they come there"

                      for word in words do
                          Expect.isMatch (page.Narration.ToLower()) (word.ToLower()) $"{miles} miles"
          }

          test "an arrival after a night shows the place by the state's own words, but never by one that tells a secret" {
              let arrivalAt look =
                  let pages = pagesWith [ road 33; DescriptionUpdated(EntityRef.Location ford, look) ]

                  [ 1UL .. 400UL ]
                  |> List.map (fun seed -> draftWith seed pages |> fst)
                  |> List.filter (stopIn >> Option.isNone)
                  |> List.truncate 3

              for page in arrivalAt "A ford of flat stones. The water is cold." do
                  Expect.isMatch
                      page.Narration
                      "Far Ford(, at \\w+)?: a ford of flat stones\\.( |$)"
                      "its first sentence"

              for page in arrivalAt "Three huts by the water." do
                  Expect.isMatch
                      page.Narration
                      "Far Ford(, at \\w+)?: three huts by the water\\.( |$)"
                      "no verb, so no sentence of its own"

              for page in arrivalAt "Far End smokes on the other bank." do
                  Expect.stringContains page.Narration ": Far End smokes on the other bank." "a name keeps its capital"

              for page in arrivalAt "A chapel to St. Orla on the bank. It is dark." do
                  Expect.stringContains page.Narration ": a chapel to St. Orla on the bank." "not cut in a name (#479)"

              for page in arrivalAt "Bells ring over the water! Birds rise." do
                  Expect.isMatch page.Narration ": bells ring over the water!( |$)" "one mark at its end (#479)"

              for page in arrivalAt "" do
                  Expect.isMatch page.Narration "Far Ford(, at \\w+)?\\.( |$)" "nothing to show"
          }

          test "on the way back to a companion who waits, nobody goes on without them (#582)" {
              let tam = CharacterId "old-tam"

              let companion =
                  { world.Characters[tam] with
                      Kind = PlayerCharacter
                      Class = Some "fighter"
                      Joined = Some world.Clock }

              let heroes = world.Party

              let left place =
                  pagesWith [ road 8; CompanionJoined companion; CharacterMoved(tam, place); PartyMoved(here, heroes) ]

              let isTold pages =
                  [ 1UL .. 60UL ]
                  |> List.exists (fun seed ->
                      let page, _ = draftWith seed pages
                      let text = page.Narration + page.Summary

                      Journeys.stayed
                      |> List.exists (fun way ->
                          text.Contains(
                              way
                                  .Replace("{Stayed}", "Old Tam")
                                  .Replace("{stayed}", "Old Tam")
                                  .Replace("{Party} ", "")
                          )))

              Expect.isFalse (isTold (left ford)) "he is where they go"
              Expect.isTrue (isTold (left (LocationId "ledge-cave"))) "he is somewhere else"
          }

          test "every way to tell a journey has its slots, and one hero or six fit it" {
              let ways =
                  let lit =
                      List.collect (fun (way: Journeys.ByLight) ->
                          Expect.isFalse (way.Day.Contains "{hour}") way.Day
                          Expect.isMatch way.Dark "\\{[hH]our\\}" "it says the hour"
                          [ way.Day; way.Dark.Replace("{hour}", "dusk").Replace("{Hour}", "Dusk") ])

                  [ lit Journeys.along, [ "party"; "goal" ], [ "walk" ]
                    lit Journeys.laterDay, [ "party"; "goal" ], [ "nights"; "day" ]
                    Journeys.quiet, [ "party"; "place" ], [ "nights"; "day"; "passing" ]
                    Journeys.passing, [], []
                    Journeys.further, [ "goal" ], []
                    Journeys.weather, [ "weather" ], []
                    Journeys.weatherTurned, [ "weather" ], []
                    Journeys.skyCleared, [], []
                    Journeys.stayed, [ "stayed" ], [ "party" ]
                    Journeys.cameAlong, [ "along"; "party" ], []
                    Journeys.wolves, [ "who" ], [ "party" ]
                    Journeys.robbers, [ "who" ], [ "party" ]
                    Journeys.others, [ "who" ], [ "party" ] ]

              for texts, needed, allowed in ways do
                  Expect.hasLength (List.distinct texts) texts.Length "none twice"

                  for text in texts do
                      let slots =
                          [ for found in Regex.Matches(text, @"\{(\w+)\}") -> found.Groups[1].Value.ToLowerInvariant() ]

                      Expect.isEmpty (List.except slots needed) text
                      Expect.isEmpty (List.except (needed @ allowed) slots) text

                      Expect.isFalse
                          (Regex.IsMatch(
                              text,
                              @"(^|[.,] |and )\{party\} (was|were|is|are|has|have)\b|\b(they|them)\b|[;–—]"
                          ))
                          text

              for text in Journeys.quiet do
                  Expect.stringEnds text "{place}" "what it looks like may follow"
          }

          test "a journey with nights that nothing stopped tells the weather in every way it is told, after the place" {
              let pages =
                  [ 1UL .. 60UL ]
                  |> List.map (fun seed -> draftWith seed (pagesWith [ road 33 ]) |> fst)
                  |> List.filter (stopIn >> Option.isNone)

              let begins (page: Page) = page.Narration.Split("Far Ford") |> Array.head

              Expect.isGreaterThanOrEqual
                  (pages |> List.map begins |> List.distinct).Length
                  Journeys.quiet.Length
                  "every way is met"

              for page in pages do
                  Expect.isMatch page.Narration "Far Ford.*cold rain off the sea" page.Narration
          }

          test "every journey's page has the march in its events, however it is told: the browser's test reads that" {
              for miles in [ 8; 33; 60 ] do
                  for seed in 1UL .. 60UL do
                      let page, _ = draftWith seed (pagesWith [ road miles ])
                      Expect.exists page.Events _.IsRoadTaken $"{miles} miles, seed {seed}"
          }

          test "every threat is a danger, some way off, and nothing has happened yet" {
              for text in Journeys.wolves @ Journeys.robbers @ Journeys.others do
                  Expect.isMatch text distance text
                  Expect.isMatch text notYet text
          }

          test "a place that a journey's page has shown is not shown again in the same words" {
              let pages = pagesWith [ road 33; DescriptionUpdated(EntityRef.Location ford, "A ford of flat stones.") ]

              let page =
                  [ 1UL .. 400UL ]
                  |> List.map (fun seed -> draftWith seed pages |> fst)
                  |> List.find (stopIn >> Option.isNone)

              Expect.stringContains page.Narration "a ford of flat stones" "the first time"

              let back =
                  { blank 2 with
                      Events = [ PartyMoved(here, world.Party) ] }

              for seed in 1UL .. 40UL do
                  let again, _ = draftWith seed (pages @ [ page; back ])
                  Expect.isFalse (again.Narration.Contains "a ford of flat stones") again.Narration
          }

          test "a short road that the night falls on is not called longer than a day" {
              for seed in 1UL .. 60UL do
                  let page, _ = draftWith seed (pagesWith [ road 8; RoadTaken([], 400) ])
                  // One that is stopped before the night has none to tell of.
                  Expect.isFalse (page.Narration.Contains "longer than a day") page.Narration
          }

          test "only those on their feet are said to walk: not the dead, nor one who is carried" {
              let bram = world.Characters.Values |> Seq.find (fun someone -> someone.Name = "Bram")

              for fell in
                  [ [ LifeChanged(bram.Id, Down); LifeChanged(bram.Id, Dead) ]
                    [ LifeChanged(bram.Id, Down); DeathSaveRolled(bram.Id, { Successes = 3; Failures = 0 }) ] ] do
                  for seed in 1UL .. 60UL do
                      let page, _ = draftWith seed (pagesWith (road 40 :: fell))
                      Expect.isFalse (page.Narration.Contains "Bram") page.Narration
                      Expect.isFalse (page.Shot.Value.Shot.Contains "Bram") page.Shot.Value.Shot
          }

          test "a stop on the long road to a place that no page has named is called by both its ends (#536)" {
              let pages =
                  pagesWith []
                  |> List.map (fun page ->
                      { page with
                          Events = setupEvents
                          Arced = Some(made @ [ road 8 ]) })

              let stops =
                  [ 1UL .. 100UL ]
                  |> List.choose (fun seed ->
                      let page, _ = draftWith seed pages

                      stopIn page
                      |> Option.map (fun stop -> (Evolve.ofPages (pages @ [ page ])).Locations[stop.Place].Name))

              Expect.isNonEmpty stops "some are stopped"

              for name in stops do
                  Expect.stringContains name "Far Ford" "the button named it"
          }

          test "one that is stopped has one author; the next turn is shown what the page tells, and who is there" {
              let opened = pagesWith [ road 8 ]
              let before = Evolve.ofPages opened
              let stopped = fst drafts.Value
              Expect.isGreaterThan stopped.Length 20 "enough to look at"

              for page, note in stopped do
                  let stop = (stopIn page).Value
                  let after = Evolve.fold before page.Events
                  Expect.equal (Invariants.check before after) (Invariants.check before before) "nothing new is broken"
                  Expect.equal after.PartyLocation stop.Place "at the roadside"
                  Expect.equal after.Going (Some ford) "going on is to the ford"
                  Expect.isFalse ((page.Beat + page.Narration).Contains "{") "every slot is filled"
                  let ours = after.Locations[stop.Place].Name
                  Expect.isFalse (page.Beat.Contains ours || page.Narration.Contains ours) "our name is not told"

                  match stop.Row with
                  | Some id ->
                      let row = Tables.OnTheRoad.met |> List.find (fun row -> row.Id = id)
                      Expect.isNone note "code tells all of it"
                      Expect.stringContains page.Beat row.Choice "what is at stake"
                      Expect.equal page.Cast.Value.Length row.People.Length "its people are in the picture"
                      let told = Expect.wantSome row.Told "its words"

                      match stop.Kind with
                      | RoadKind.News _ -> ()
                      | _ -> Expect.stringEnds page.Narration told "the page ends with it"

                      // News names a place, so its words are taken from the page.
                      let told = page.Narration.Substring(page.Narration.Length - min 60 told.Length)
                      let seen = PlayersView.seen (opened @ [ page ]) "" after
                      let state = Slice.playersSlice seen (opened @ [ page ])
                      Expect.stringContains state told $"{id}: the Interpreter and the Resolver read it"

                      for CharacterId person in page.Cast.Value do
                          Expect.stringContains state $"[{person}]" $"{id}: who is there"
                  | None when stop.Kind.IsThreat ->
                      Expect.isNone note "code tells it"
                      Expect.isMatch page.Narration distance "how far off"
                      Expect.isMatch page.Narration notYet "and nothing has happened"

                      for foe in Encounter.foesAt after stop.Place do
                          Expect.stringContains page.Narration (foe.Name.ToLowerInvariant()) "who"
                  | None ->
                      Expect.isTrue stop.Kind.IsWeather "the only other"
                      Expect.equal page.Narration "" "the Narrator tells it"

                      Expect.stringContains
                          (Expect.wantSome note "its note")
                          "Do not tell what the party does"
                          "the choice is the player's"
          }

          test "a threat after a night is told by code: the foes, and how far off" {
              let page =
                  [ 1UL .. 3000UL ]
                  |> List.map (fun seed -> draftWith seed (pagesWith [ road 33 ]) |> fst)
                  |> List.find (fun page ->
                      page.Events |> List.exists _.IsLongRestEnded && stopIn page |> Option.exists _.Kind.IsThreat)

              Expect.isMatch page.Narration distance "how far off"
          }

          test "going on from a roadside, no part of the page has our own name for it (#451)" {
              let stopped, _ =
                  drafts.Value |> fst |> List.find (fun (page, _) -> not (Option.get (stopIn page)).Kind.IsThreat)

              let pages = pagesWith [ road 8 ] @ [ stopped ]
              Expect.isTrue (World.isRoadside (Evolve.ofPages pages) (Evolve.ofPages pages).PartyLocation) "at the spot"

              for seed in 1UL .. 40UL do
                  let page, note = draftWith seed pages

                  for text in [ page.Beat; page.Summary; page.Narration; Option.defaultValue "" note ] do
                      Expect.isFalse (text.Contains "Roadside") text
          }

          test "two threats in a row are told in two ways, for each kind of foe" {
              let earlier kind =
                  RoadStopped
                      { Place = LocationId "old-spot"
                        From = LocationId "old-from"
                        Next = LocationId "old-next"
                        Kind = kind
                        Row = None
                        Goal = LocationId "old-next"
                        At = GameTime 0 }

              // From the foes on, after the weather (cold rain off the sea).
              let told seed before =
                  let page =
                      draftWith seed (pagesWith (road 8 :: before @ [ earlier RoadKind.Sight; TimeAdvanced(48 * 60) ]))
                      |> fst

                  match stopIn page with
                  | Some stop when stop.Kind.IsThreat -> Some(page.Narration.Split("off the sea. ") |> Array.last)
                  | _ -> None

              let pairs =
                  [ 1UL .. 1500UL ]
                  |> List.choose (fun seed ->
                      Option.map2
                          (fun first second -> first, second)
                          (told seed [ earlier RoadKind.Weather ])
                          (told seed [ earlier RoadKind.Threat ]))

              Expect.isGreaterThan pairs.Length 20 "enough of them"
              Expect.all pairs (fun (first, second) -> first <> second) "never alike"

              Expect.hasLength
                  (pairs |> List.collect (fun (first, second) -> [ first; second ]) |> List.distinct)
                  (Journeys.wolves.Length + Journeys.robbers.Length)
                  "every way for wolves and for robbers"
          }

          test "a page that comes to another land tells its weather, not the road's (#592)" {
              let land name weather place =
                  RegionOpened
                      { Name = name
                        Places = Set.singleton place
                        World = None
                        Weather = Some weather }

              let arrived =
                  [ 1UL .. 60UL ]
                  |> List.map (fun seed ->
                      draftWith
                          seed
                          (pagesWith [ road 100; land "Here" "rain" here; land "Fords" "Dust and a high sun." ford ])
                      |> fst)
                  |> List.filter (fun page -> (stopIn page).IsNone)

              Expect.isGreaterThan arrived.Length 5 "some come there"

              for page in arrived do
                  Expect.stringContains page.Narration "dust and a high sun." "its own"
                  Expect.isFalse (page.Narration.Contains "cold rain off the sea") "not the road's"
          }

          test "no two pages in a row that code tells begin in the same way, nor tell the same weather" {
              let next (pages: Page list) =
                  let world = Evolve.ofPages pages
                  let goal = if world.PartyLocation = ford then here else ford

                  // A day of rest, so that the road may stop them again.
                  let rested =
                      { blank pages.Length with
                          Events = [ TimeAdvanced(48 * 60) ] }

                  let pages = pages @ [ rested ]
                  let journey = Road.alone pages (Evolve.ofPages pages) goal

                  // A threat would hold them there: such a journey is left out.
                  journey
                  |> Option.map (fun journey -> fst (JourneyStep.draft header pages "On." journey))
                  |> Option.filter (stopIn >> Option.forall _.Row.IsSome)
                  |> Option.map (fun page -> pages @ [ page ])
                  |> Option.defaultValue pages

              let told =
                  [ 1..200 ]
                  |> List.fold (fun pages _ -> next pages) (pagesWith [ road 20 ])
                  |> List.filter (fun page -> page.Narration <> "" && (stopIn page).IsSome)

              Expect.isGreaterThan told.Length 5 "enough in a row"

              let first (page: Page) = (page.Narration.Split(". ")[0]).Replace("Far Ford", "")

              for one, other in List.pairwise told do
                  Expect.notEqual (first one) (first other) "the first sentence"

              let weathers =
                  told
                  |> List.filter (fun page ->
                      Regex.IsMatch(page.Narration, "([Tt]he weather: |weather came along too)"))

              Expect.isLessThanOrEqual weathers.Length 1 "the same weather is told once"
          }

          test "only the button for a place with a real road is a journey; a place they cannot set out for is refused" {
              let turn toward : Shared.PlayerTurn =
                  { Shared.PlayerTurn.first "We go to Far Ford." with
                      Toward = toward }

              let journeyOf pages toward = Pipeline.journeyOf pages (turn toward)
              Expect.equal (journeyOf (pagesWith [ road 8 ]) None) (Ok None) "words alone"
              Expect.equal (journeyOf (pagesWith []) (Some ford)) (Ok None) "no length: as before"
              Expect.isTrue (Expect.wantOk (journeyOf (pagesWith [ road 8 ]) (Some ford)) "ok").IsSome "a journey"
              Expect.isError (journeyOf (pagesWith [ road 8 ]) (Some here)) "they are there"
              Expect.isError (journeyOf (pagesWith []) (Some(LocationId "nowhere"))) "no such place"
          }

          test "every place the map offers can be set out for, and no other: from the far end and from a roadside too" {
              let opened = pagesWith [ road 8 ]
              let went toward = PartyMoved(toward, world.Party)

              let more number events = { blank number with Events = events }

              let stopped = fst drafts.Value |> List.head |> fst |> _.Events |> more 1

              for pages in
                  [ opened
                    opened @ [ more 1 [ went ford ] ]
                    opened @ [ more 1 [ went ford; went here ] ]
                    opened @ [ stopped ] ] do
                  for place in (Chart.ofPages pages (Evolve.ofPages pages)).Places do
                      let sent: Shared.PlayerTurn =
                          { Shared.PlayerTurn.first "We go." with
                              Toward = Some place.Id }

                      Expect.equal (Pipeline.journeyOf pages sent).IsOk place.MaySetOut $"{place.Name}"
          }

          test "from a stop by the road, \"We walk on\" goes on to where they were going" {
              let stopped = fst drafts.Value |> List.map fst |> List.find (stopIn >> Option.isSome)

              let world = Evolve.ofPages (pagesWith [ road 8 ] @ [ stopped ])
              Expect.equal (PartyMove.setOutFor world "We walk on.") (Some ford) "on"
              Expect.isNone (PartyMove.setOutFor world "We walk on the grass and look around.") "not that"
              Expect.isNone (PartyMove.setOutFor world "Should we go on?") "nor a question"
              Expect.isNone (PartyMove.setOutFor world "We do not walk on.") "nor a no"
              Expect.isNone (PartyMove.setOutFor (Evolve.ofPages (pagesWith [ road 8 ])) "We walk on.") "nor at a place"
          }

          test "what the words do before the going is played before the road is taken" {
              let far = pagesWith [ road 40 ]
              let world = Evolve.ofPages far

              let goes line = (PartyMove.overRoad far world line [] [] [] None [ MoveParty ford ]).Value.IsSetsOut

              for line in
                  [ "Mira takes one pair of the slippers along, in case we meet him. Then we go on to the ford."
                    "Mira picks up the rusty bell and then we walk to the ford."
                    "Mira asks Tam for the key, and we go to the ford."
                    "\"Is it far, Tam?\" says Mira. We set out for the ford."
                    "We take one pair of the slippers and go on to the ford."
                    "Is there a boat, Tam? We go to the ford." ] do
                  Expect.isFalse (goes line) line

              for line in
                  [ "We go on to the ford."
                    // Nothing new is taken and nobody is waited for: they set out at once.
                    "Mira takes her staff and we set out for the ford."
                    "Mira takes the shortsword and we set out for the ford."
                    "Mira picks up the lantern and then we walk to the ford." // Bram's
                    "We take the road to the ford."
                    "Mira says goodbye and we go to the ford."
                    "\"Goodbye!\" says Mira. We set out for the ford."
                    "Mira says, \"Goodbye, Tam.\" We set out for the ford."
                    "We pick up our packs and head for the ford."
                    "We pick up the packs and head for the ford."
                    "Bram gives a nod and we walk on to the ford."
                    "Bram takes a last look at the yard and we go to the ford."
                    "Mira takes Bram's hand and we go to the ford."
                    "We take the old pass and go on to the ford."
                    "We take the left fork and go on to the ford."
                    "We take all we have and set out for the ford."
                    "Shall we? We go to the ford."
                    "They thank Tam. Then they go to the ford."
                    "We fill our waterskins, and we go to the ford."
                    "Mira asks the others to hurry, and we go to the ford."
                    "\"Ready?\" Mira grins. We set out for the ford."
                    "Mira decides to head toward the ford and look for the bell."
                    "We leave the yard. Then we go to the ford."
                    "We are done here. We set out for the ford."
                    "We have seen enough! Mira sets out for the ford."
                    "Enough of this place. We walk to the ford."
                    "We go to the ford. Mira looks for the ferryman there."
                    "We'll go to the ford. We follow the river road."
                    "We need a boat. We go to the ford."
                    "We can't stay here. We set out for the ford."
                    "We take the river road to the ford and we walk until dusk."
                    "Mira does not take the lantern. We go to the ford."
                    "\"Come on, let's go!\" says Mira. We set out for the ford."
                    "We return to the ford and Mira asks for the ferryman."
                    "Enough of this old place. We walk to the ford."
                    "" ] do
                  Expect.isTrue (goes line) line
          }

          test "a foe who stopped them by a road of days holds them there; one in a place they leave does not (#365)" {
              let robber =
                  { world.Characters[tam] with
                      Id = CharacterId "robber"
                      Name = "Robber"
                      Attitude = Hostile }

              let far = pagesWith [ road 40 ]

              let at place pages =
                  let pages =
                      pages
                      @ [ { blank (List.length pages) with
                              Events = [ CharacterCreated { robber with Location = place } ] } ]

                  let world = Evolve.ofPages pages
                  Expect.isNonEmpty (Road.enemiesAt world place) "a foe who could attack"
                  Road.alone pages world ford, PartyMove.overRoad pages world "" [] [] [] None [ MoveParty ford ]

              Expect.isSome (fst (at here far)) "from a place"

              let stopped =
                  [ 1..40 ]
                  |> List.map (fun seed -> fst (draftWith (uint64 seed) far))
                  |> List.find (fun page ->
                      let world = Evolve.ofPages (far @ [ page ])

                      World.isRoadside world world.PartyLocation && (Road.enemiesAt world world.PartyLocation).IsEmpty)

              let pages = far @ [ stopped ]
              let journey, over = at (Evolve.ofPages pages).PartyLocation pages
              Expect.isNone journey "by the road"

              match over with
              | Some(PartyMove.Stays told) -> Expect.stringContains told "Robber is in the way" "and the page says why"
              | other -> failtest $"{other}"

              // Whoever gets away from the fight is still on the road, and nothing there holds them any more.
              let fled =
                  [ CharacterCreated
                        { robber with
                            Location = (Evolve.ofPages pages).PartyLocation }
                    FightEnded FightEnd.Fled ]

              let pages =
                  pages
                  @ [ { blank pages.Length with
                          Events = fled } ]

              let world = Evolve.ofPages pages
              Expect.isEmpty (Road.gotAway world ford) "days of road are not run in a round"
              let back = Evolve.fold world (Road.gotAway world here)
              Expect.equal (back.PartyLocation, back.Going) (world.PartyLocation, Some here) "back is the way on now"
              Expect.isNonEmpty (Road.enemiesAt world world.PartyLocation) "the foe is still by the road"
              Expect.isSome (Road.alone pages world ford) "the journey goes on"

              Expect.isNonEmpty
                  (Road.gotAway (Evolve.ofPages (pagesWith [ road 8 ])) ford)
                  "from a place they go at once"
          }

          testTask "typed words that lead over a road of days are told by the journey's own page (#365)" {
              let! (page: Page), _, (requests: string list), _ =
                  pressedAfter false [ road 40 ] false [ [ MoveParty ford ] ]

              Expect.isTrue (page.Events |> List.exists _.IsRoadTaken) "a journey"
              Expect.isFalse (page.Beat.Contains "They climb") "the other page is gone"
              Expect.equal requests.Length 1 "asked once"

              let! (stays: Page), _, _, _ =
                  playedWith
                      "We pay for a guide, and look for a way on."
                      false
                      [ road 40 ]
                      false
                      [ [ MoveParty ford; ChangeGold(world.Party.Head, -1) ] ]

              Expect.isFalse (stays.Events |> List.exists (fun event -> event.IsPartyMoved || event.IsRoadTaken)) "here"
              Expect.stringContains stays.Beat "They climb." "the page stands"
              Expect.stringContains stays.Beat "have not set out for Far Ford" "and says so"
          }

          testTask "words that walk to where a road of days begins, and set out on it, are the journey" {
              let atCave =
                  pagesWith (caveBeside here world.Locations[here] @ [ road 40; PartyMoved(cave, world.Party) ])

              let words = $"We go down to {world.Locations[here].Name} and set out for Far Ford."
              let day = Travel(24, Pace.Normal, Terrain.Open)
              let look = NoRoll "walking"

              let! (page: Page), _, _, _ = playedTaking day atCave look words false [ [ MoveParty ford ] ]
              Expect.isTrue (page.Events |> List.exists _.IsRoadTaken) "a journey"
              Expect.isFalse (page.Beat.Contains "have not set out") "they have set out"

              // A prisoner goes along.
              let prisoner =
                  { world.Characters[world.Party.Head] with
                      Id = CharacterId "raider"
                      Name = "Raider"
                      Kind = NonPlayer
                      Location = cave }

              let withPrisoner =
                  pagesWith (
                      caveBeside here world.Locations[here]
                      @ [ road 40
                          PartyMoved(cave, world.Party)
                          CharacterCreated prisoner
                          BoundSet(prisoner.Id, true)
                          TagSet(EntityRef.Character prisoner.Id, "prisoner") ]
                  )

              let! (page: Page), _, _, _ = playedTaking day withPrisoner look words false [ [ MoveParty ford ] ]
              Expect.isTrue (page.Events |> List.exists _.IsRoadTaken) "a journey"

              Expect.isTrue
                  (page.Events
                   |> List.exists (function
                       | CharacterMoved(who, place) -> who = prisoner.Id && place <> here
                       | _ -> false))
                  "and the prisoner is on the road too"

              // Something stops the walk on its way to where the road begins: they do not get past it by the road.
              let nook = LocationId "nook"

              let climbs =
                  [ LocationCreated
                        { world.Locations[here] with
                            Id = nook
                            Name = "Old Nook"
                            Exits = [] }
                    ExitAdded(
                        cave,
                        { To = nook
                          Label = "in"
                          Tags = Set.empty }
                    )
                    ExitAdded(
                        nook,
                        { To = cave
                          Label = "out"
                          Tags = Set.empty }
                    ) ]

              let fromNook hard =
                  pagesWith (
                      caveBeside here world.Locations[here]
                      @ climbs
                      @ [ road 40; PartyMoved(cave, world.Party); PartyMoved(nook, world.Party) ]
                      @ [ if hard then
                              DcSet
                                  { Against = Obstacles.way cave here
                                    Check = SkillCheck Athletics
                                    Difficulty = Hard } ]
                  )

              let! (page: Page), _, _, _ = playedTaking day (fromNook false) look words false [ [ MoveParty ford ] ]
              Expect.isTrue (page.Events |> List.exists _.IsRoadTaken) "two places on the way, and the road"

              let! (page: Page), isAtCave, _, _ =
                  playedTaking day (fromNook true) look words false [ [ MoveParty ford ] ]

              Expect.isTrue isAtCave "the climb down stops them"
              Expect.isFalse (page.Events |> List.exists _.IsRoadTaken) "and no road takes them past it"

              // What they do on the way is not lost: a roll, a thing learnt, a talk.
              let tracks = Check("tracks", SkillCheck Survival, Medium, Normal, None)
              let! (rolled: Page), _, _, _ = playedTaking day atCave tracks words false [ [ MoveParty ford ] ]
              Expect.isTrue (rolled.Rolls |> List.exists _.IsChecked) "the roll is on the page"

              let start = Evolve.ofPages atCave
              let walk, _ = PartyMove.walk atCave start words here
              let there = Evolve.fold start walk

              let over reply ops = PartyMove.overRoad atCave there "" [] [] walk reply ops

              let says: Reply =
                  { Who = ReplierId "raider"
                    Says = "They went north." }

              for reply, ops, sets in
                  [ None, [], true; Some says, [], false; None, [ AddLore "The raiders went north." ], false ] do
                  let found = over reply (MoveParty ford :: ops)

                  Expect.equal (found |> Option.exists _.IsSetsOut) sets $"{found}"

              // The page keeps what else it did: then the road's hours do not pass where they stand.
              let learns = AddLore "The raiders went north."
              let! (stays: Page), _, _, _ = playedTaking day atCave look words false [ [ MoveParty ford; learns ] ]
              Expect.stringContains stays.Beat "have not set out for Far Ford" "still here"

              let took =
                  World.minutes (Evolve.ofPages (atCave @ [ stays ])).Clock
                  - World.minutes (Evolve.ofPages atCave).Clock

              Expect.isLessThan took 60 "no day on the road"
          }

          testTask
              "a road of days that is shut is no journey until it opens, and a shut way behind one ends it there (#567)" {
              let shut one other =
                  WayShut
                      { One = one
                        Other = other
                        Seen = "A rockfall fills the road from wall to wall."
                        Open = "The road is clear."
                        Until = Opener.Happened(BeatKey "b1") }

              let days = [ road 40; shut here ford ]
              let pages = pagesWith days
              let world = Evolve.ofPages pages
              Expect.isNone (Road.longMarch pages world ford) "no march"
              Expect.isNone (Road.alone pages world ford) "no journey"

              Expect.isError
                  (Pipeline.journeyOf
                      pages
                      { Shared.PlayerTurn.first "" with
                          Toward = Some ford })
                  "no button"

              let! (page: Page), _, _, _ = pressedAfter false days false [ [ MoveParty ford ]; [ MoveParty ford ] ]
              Expect.isFalse (page.Events |> List.exists (fun event -> event.IsPartyMoved || event.IsRoadTaken)) "here"
              Expect.stringContains page.Beat "A rockfall fills the road" "and the page says what is seen"
              Expect.isFalse (page.Beat.Contains "have not set out") "not that they only have not left yet"

              let clear = days @ [ WayOpened(here, ford, "The road is clear.") ]
              let! (page: Page), _, _, _ = pressedAfter false clear false [ [ MoveParty ford ] ]
              Expect.isTrue (page.Events |> List.exists _.IsRoadTaken) "open, it is a journey"

              // The refusal says how far they get, and the answer that takes them there is the journey's page.
              let beyond = LocationId "beyond"

              let behind =
                  [ LocationCreated
                        { world.Locations[here] with
                            Id = beyond
                            Name = "Beyond"
                            Exits = [] }
                    ExitAdded(
                        ford,
                        { To = beyond
                          Label = "on"
                          Tags = Set.empty }
                    )
                    ExitAdded(
                        beyond,
                        { To = ford
                          Label = "back"
                          Tags = Set.empty }
                    )
                    road 40
                    shut ford beyond ]

              let! (page: Page), _, (requests: string list), _ =
                  pressedAfter false behind false [ [ MoveParty beyond ]; [ MoveParty ford ] ]

              Expect.equal requests.Length 2 "refused once"
              Expect.stringContains (List.last requests) "as far as Far Ford" "with how far they get"
              Expect.isTrue (page.Events |> List.exists _.IsRoadTaken) "and they set out for there"

              // A long road round the shut way: they get there by it, and it takes its days.
              let round =
                  [ WayMeasured
                        { One = here
                          Other = beyond
                          Miles = 2
                          Terrain = Terrain.Open }
                    ExitAdded(
                        here,
                        { To = beyond
                          Label = "the short road"
                          Tags = Set.empty }
                    ) ]

              let pages = pagesWith ((behind |> List.filter (_.IsWayShut >> not)) @ round @ [ shut here beyond ])

              let journey = Expect.wantSome (Road.alone pages (Evolve.ofPages pages) beyond) "the way round"

              Expect.equal journey.Path.Head ford "by the ford"
          }

          testTask "the button for a place near by: the party is there, though the answer wrote no move (#435)" {
              for ops in [ []; [ MoveParty here ] ] do
                  let! (page: Page), isThere, (requests: string list), (asked: string list) = pressed true [ ops ]
                  Expect.isTrue isThere "there"
                  Expect.equal requests.Length 1 "no repair"
                  Expect.stringContains requests.Head "goes to Ledge Cave" "the Resolver was told"
                  Expect.isFalse (asked |> List.exists _.Contains("any member of the party still at")) "nothing to ask"
                  Expect.equal page.Timings["pressmoved"] 1.0 "counted"
                  Expect.stringContains page.Beat "comes to Ledge Cave" "told"
                  Expect.stringContains page.Summary "comes to Ledge Cave" "and kept for later pages"

              let! (page: Page), isThere, _, _ = pressed true [ [ MoveParty(LocationId "ledge-cave") ] ]
              Expect.isTrue isThere "the answer's own move"
              Expect.equal page.Timings["pressmoved"] 0.0 "is left alone"
              Expect.equal page.Beat "They climb." "in its words"
          }

          testTask "the button for a place next door that no page has named takes them there too (#536)" {
              let! _, isThere, _, _ = pressedAfter true [] true [ [] ]
              Expect.isTrue isThere "there"
              let! _, isThere, _, _ = pressedAfter true [] false [ [] ]
              Expect.isFalse isThere "typed words are played as before"
          }

          testTask "the button's move holds when the answer is repaired; other words send nobody (#435)" {
              let bad = SetAttitude(CharacterId "nobody", Friendly)
              let! (page: Page), isThere, (requests: string list), _ = pressed true [ [ bad ]; [] ]
              Expect.isTrue (isThere && page.Repaired) "there, by the repair's answer too"
              Expect.isTrue (requests |> List.forall _.Contains("goes to Ledge Cave")) "both were told"

              let! _, isThere, (requests: string list), _ = pressed false [ [] ]
              Expect.isFalse isThere "not by the words alone"
              Expect.isFalse (requests.Head.Contains "WHERE THEY GO") "and nothing is told"
          }

          testTask "a press for a place near by casts no die, and a foe here gives the roll back (#435)" {
              let isRolled (page: Page) = page.Rolls |> List.exists _.IsChecked
              let! (page: Page), isThere, _, _ = pressed true [ [] ]
              Expect.isTrue (isThere && not (isRolled page)) "they walk there"
              let! (page: Page), _, _, _ = pressed false [ [] ]
              Expect.isTrue (isRolled page) "typed words are rolled for"

              let! (page: Page), _, _, _ = pressedAfter false wolfHere true [ [] ]
              Expect.isTrue (isRolled page) "a foe stands against it"
          }

          testTask
              "typed words that go to a place near by begin the page there, and what else they do keeps its roll (#574)" {
              for ops in [ []; [ MoveParty(LocationId "ledge-cave") ]; [ MoveParty here ] ] do
                  let! (page: Page), isThere, (requests: string list), (asked: string list) =
                      playedWith "We go to Ledge Cave and look around." false [] false [ ops ]

                  Expect.isTrue page.Events.Head.IsPartyMoved "the walk is the page's first event"
                  Expect.equal isThere (ops <> [ MoveParty here ]) "there, unless the answer brings them back"
                  Expect.isTrue (page.Rolls |> List.exists _.IsChecked) "rolled for"
                  Expect.equal requests.Length 1 "no repair for a move that is made"
                  Expect.stringContains requests.Head "they are at Ledge Cave now" "the Resolver was told"
                  Expect.isFalse (asked |> List.exists _.Contains("any member of the party still at")) "nothing to ask"
                  Expect.equal page.Timings["walkedfirst"] 1.0 "counted"
          }

          test "a line that takes the road of days and camps on it is the journey; a camp here is not" {
              let goes miles words =
                  let pages = pagesWith [ road miles ]
                  PartyMove.travelsTo pages (Evolve.ofPages pages) words

              for words in
                  [ "We take the long road to Far Ford and make camp at dusk."
                    "We shoulder our packs and take the road to Far Ford, and make camp by the road when night comes."
                    "We walk the road to the Far Ford, camping by the way as we need to."
                    "We set off down the long road back to Far Ford. We camp when it gets dark."
                    "Mira and Bram set out for Far Ford, sleep by the roadside and go on in the morning."
                    "We travel to Far Ford camping along the road."
                    "We go to Far Ford." ] do
                  Expect.equal (goes 60 words) (Some ford) words
                  Expect.isNone (goes 8 words) $"no road of days: {words}"

              for words in
                  [ "We make camp here, then take the road to Far Ford tomorrow."
                    "We camp here for the night. In the morning we take the road to Far Ford."
                    "We camp by the road to Far Ford."
                    "We make camp at dusk."
                    "We take the road to Far Ford tomorrow and camp here tonight."
                    "We take the road to Far Ford and camp here."
                    "We take the road to Far Ford, but first we rest."
                    "We do not take the road to Far Ford and make camp."
                    "We take the road to Far Ford and camp by the road, and Mira keeps watch for wolves."
                    "We take the road toward Far Ford for an hour and make camp."
                    "Do we take the road to Far Ford and camp?"
                    "Mira takes the road to Far Ford and camps by the road."
                    "\"We take the road to Far Ford and make camp,\" says Bram."
                    "We ask Tam about the road to Far Ford and make camp." ] do
                  Expect.isNone (goes 60 words) words
          }

          testTask "the road and its camp, typed: the journey's page, with its nights on the road" {
              let pages = pagesWith [ road 30 ]

              let! (page: Page), _, _ =
                  playedBy
                      (Shared.PlayerTurn.first "We take the long road to Far Ford and make camp at dusk.")
                      pages
                      1UL
                      "They walked."

              let after = Evolve.ofPages (pages @ [ page ])
              Expect.notEqual after.PartyLocation here "gone from there"
              Expect.exists page.Events _.IsRoadTaken "over the road"

              // The log left them: what to type is told.
              let left =
                  pages
                  @ [ { blank 1 with
                          Input = "We wander off along the road to Far Ford." } ]

              Expect.equal
                  (AlreadyThere.whereText left (Evolve.ofPages left))
                  "You are at Cliff Foot. If the page has you on the road to Far Ford, say \"We go to Far Ford\"."
                  "the plain words"
          }

          testTask
              "a line that says first that they are there already begins its page there, with no walk and no time for it (#589)" {
              for ops in [ []; [ MoveParty(LocationId "ledge-cave") ] ] do
                  let! (page: Page), isThere, (requests: string list), _ =
                      playedWith
                          "We are already at Ledge Cave, out of the rain. Mira looks around."
                          false
                          []
                          false
                          [ ops ]

                  Expect.isTrue page.Events.Head.IsPartyMoved "first of all"
                  Expect.isTrue isThere "there"
                  Expect.equal (page.Events |> List.filter _.IsPartyMoved |> List.length) 1 "once"
                  Expect.isFalse (requests.Head.Contains "do not get to") "no word against it"
          }

          testTask
              "typed words that are only the walk roll nothing, whatever was planned: they press the map's button (#365)" {
              let isRolled (page: Page) = page.Rolls |> List.exists _.IsChecked

              for ops in [ []; [ MoveParty(LocationId "ledge-cave") ] ] do
                  let! (page: Page), isThere, (requests: string list), _ =
                      playedWith "We go to Ledge Cave." false [] false [ ops ]

                  Expect.isTrue isThere "they are there"
                  Expect.isFalse (isRolled page) "nobody rolls"
                  Expect.stringContains requests.Head "the whole party goes to Ledge Cave" "as the button says it"

              let! (page: Page), isThere, _, _ = playedWith "We creep to Ledge Cave." false [] false [ [] ]
              Expect.isTrue (isThere && isRolled page) "how they go is rolled for"
          }

          testTask
              "only a walk rolls nothing either where the map has no button: a place told of, and two steps off (#574)" {
              let nook = LocationId "old-nook"
              let told = "Behind Ledge Cave lies Old Nook."

              // The plan put it there, and they have been to the cave that lies between.
              let behind =
                  let exit toward label : Exit =
                      { To = toward
                        Label = label
                        Tags = Set.empty }

                  [ LocationCreated
                        { world.Locations[here] with
                            Id = nook
                            Name = "Old Nook"
                            Exits = [] }
                    ExitAdded(cave, exit nook "in")
                    ExitAdded(nook, exit cave "out") ]

              let been =
                  caveBeside here world.Locations[here]
                  @ [ PartyMoved(cave, world.Party); PartyMoved(here, world.Party) ]

              let pagesTold narration =
                  pagesWith been
                  |> List.map (fun page ->
                      { page with
                          Narration = narration
                          Arced = Some behind })

              let button =
                  { Shared.PlayerTurn.first "" with
                      Toward = Some nook }

              Expect.isError (Pipeline.journeyOf (pagesTold told) button) "no button"

              for narration, words, rolls in
                  [ told, "We go to Old Nook.", false
                    told, "We creep to Old Nook.", true
                    told, "We go to Old Nook and look around.", true
                    // Nobody has told them of it: that nothing is rolled would say that it is there.
                    "A beach.", "We go to Old Nook.", true ] do
                  let act = Check("slick rock", SkillCheck Athletics, Hard, Normal, None)
                  let! (page: Page), _, _, _ = playedFrom (pagesTold narration) act words false [ [ MoveParty nook ] ]
                  Expect.equal (page.Rolls |> List.exists _.IsChecked) rolls $"{narration} {words}"

                  Expect.equal
                      (Evolve.ofPages (pagesTold narration @ [ page ])).PartyLocation
                      nook
                      "the answer's own move"
          }

          testTask "/go is the map's button: the page ends there whatever the answer says, and keeps the words as typed" {
              for pages, goal in [ pagesWith (caveBeside here world.Locations[here]), cave; pagesWith [ road 8 ], ford ] do
                  let name = World.placeName (Evolve.ofPages pages) goal
                  let! (page: Page), _, _, _ = playedFrom pages (NoRoll "a look") $"/go {name}" false [ [] ]
                  Expect.equal (Evolve.ofPages (pages @ [ page ])).PartyLocation goal name
                  Expect.equal page.Input $"/go {name}" "as typed"
                  Expect.isNonEmpty (Commands.pageSaid (Evolve.ofPages pages) page) "what they did is told"
          }

          testTask "words that go back over a road of hours always arrive, and the march is counted" {
              let pages =
                  pagesWith [ road 8 ]
                  @ [ { blank 1 with
                          Events = [ PartyMoved(ford, world.Party) ] } ]

              let name = World.placeName world here
              let minutes pages = let (GameTime now) = (Evolve.ofPages pages).Clock in now

              for words in
                  [ $"We walk back to {name}, find the smith, and ask for our eight gold."
                    $"Enough of this place. We walk back to {name}, find the smith, and ask for our eight gold." ] do
                  let! (page: Page), _, (requests: string list), _ =
                      playedFrom pages (NoRoll "a question") words false [ [] ]

                  Expect.equal (Evolve.ofPages (pages @ [ page ])).PartyLocation here words
                  Expect.isGreaterThanOrEqual (minutes (pages @ [ page ]) - minutes pages) 160 "eight miles"
                  Expect.stringContains requests.Head $"they are at {name} now" "the Resolver was told"
          }

          testTask "words that say they stay here move nobody, whatever the answer has" {
              let pages = pagesWith [ road 8 ]
              let name = World.placeName world here

              let newPlace =
                  CreateLocation
                      { Name = "Lower Docks"
                        Description = "Wet planks."
                        Visual = "Planks over grey water."
                        ConnectTo = Some(Place "here")
                        WayThere = "down"
                        WayBack = "up"
                        PartyEntersNow = true }

              for words in [ $"We stay here at {name}. Somebody looks over the rail."; "We wait here and look around." ] do
                  for answer in [ [ MoveParty ford ]; [ newPlace ] ] do
                      let! (page: Page), _, _, _ = playedFrom pages (NoRoll "a look") words false [ answer ]
                      let after = Evolve.ofPages (pages @ [ page ])
                      Expect.equal after.PartyLocation here words

                      Expect.isLessThan
                          (let (GameTime late), (GameTime early) = after.Clock, (Evolve.ofPages pages).Clock in
                           late - early)
                          60
                          "no march"
          }

          testTask "typed words walk to any place that the players know, way by way (docs/design/walk-through.md)" {
              let middle, far = LocationId "salt-yard", LocationId "far-chapel"

              let placed (from: LocationId) id name =
                  [ LocationCreated
                        { world.Locations[here] with
                            Id = id
                            Name = name
                            Exits = [] }
                    ExitAdded(
                        from,
                        { To = id
                          Label = $"to {name}"
                          Tags = Set.empty }
                    )
                    ExitAdded(
                        id,
                        { To = from
                          Label = "back"
                          Tags = Set.empty }
                    ) ]

              let ways = placed here middle "Salt Yard" @ placed middle far "Far Chapel"

              // The players know of a place from a page that names it.
              let pages events =
                  pagesWith (ways @ events)
                  |> List.map (fun page ->
                      { page with
                          Narration = "Beyond the Salt Yard stands the Far Chapel." })

              let person name place attitude =
                  CharacterCreated
                      { world.Characters[tam] with
                          Id = CharacterId(Slug.ofName name)
                          Name = name
                          Location = place
                          Attitude = attitude }

              let been = [ PartyMoved(middle, world.Party); PartyMoved(here, world.Party) ]

              let beenFar =
                  [ PartyMoved(middle, world.Party); PartyMoved(far, world.Party); PartyMoved(here, world.Party) ]

              let holds check one other =
                  DcSet
                      { Against = Obstacles.way one other
                        Check = SkillCheck check
                        Difficulty = Medium }

              let hard = holds Athletics

              let measured one other miles =
                  WayMeasured
                      { One = one
                        Other = other
                        Miles = miles
                        Terrain = Terrain.Open }

              let ghoul = person "Pale Ghoul" middle Hostile
              let look = Check("a look", SkillCheck Perception, Easy, Normal, None)

              for name, events, words, ops, ends, moves in
                  [ "two ways off", [], "We go to the Far Chapel.", [], far, [ middle; far ]
                    "and an act there", [], "We go to the Far Chapel and knock.", [], far, [ middle; far ]
                    "over a place they know", been, "We go to the Far Chapel.", [], far, [ middle; far ]
                    "the answer cannot take them on past a foe",
                    [ ghoul ],
                    "We go to the Far Chapel.",
                    [ MoveParty far ],
                    middle,
                    [ middle ]
                    "nothing stops the way back", beenFar @ [ ghoul ], "We go back to the Far Chapel.", [], far, [ far ]
                    "a way once won is open",
                    hard here middle :: been,
                    "We go to the Far Chapel.",
                    [],
                    far,
                    [ middle; far ]
                    "a hard way from here is tried as before",
                    [ hard here middle ],
                    "We go to the Far Chapel.",
                    [],
                    here,
                    []
                    "somebody met there",
                    person "The Silent Reeve" far Friendly :: beenFar,
                    "We go back to the Silent Reeve.",
                    [],
                    far,
                    [ middle; far ]
                    "after something else",
                    beenFar,
                    "Ysolde wants to pray, so they visit the Far Chapel.",
                    [],
                    far,
                    [ far ]
                    "after a meal, and then they speak",
                    beenFar,
                    "After a quick meal we go to the Far Chapel. \"The job is done,\" says Mira.",
                    [],
                    far,
                    [ middle; far ]
                    "for a hero's reason",
                    beenFar,
                    "Mira wants to pray for better luck, so they visit the Far Chapel and see who tends it.",
                    [],
                    far,
                    [ middle; far ]
                    "a river that rose since they came",
                    beenFar @ [ hard here middle ],
                    "We go back to the Far Chapel.",
                    [],
                    here,
                    []
                    "a search made on the way",
                    beenFar @ [ holds Investigation here middle ],
                    "We go back to the Far Chapel.",
                    [],
                    far,
                    [ far ]
                    "others go", beenFar, "We tell the guards of Vane. They go to the Far Chapel.", [], here, []
                    "only if", beenFar, "If Tam agrees, then we go to the Far Chapel.", [], here, []
                    "somebody whom no page has shown",
                    beenFar
                    @ [ person "Old Reeve" far Friendly
                        TagSet(EntityRef.Character(CharacterId "old-reeve"), "hidden") ],
                    "We go to Old Reeve.",
                    [],
                    here,
                    []
                    "a foe on the way costs the walk to it only",
                    [ ghoul; measured here middle 3; measured middle far 9 ],
                    "We go to the Far Chapel.",
                    [],
                    middle,
                    [ middle ]
                    // No walk begins the page, and the answer goes nowhere; but nothing on the page stops them (docs/design/page-and-log.md).
                    "a foe here, who does nothing",
                    beenFar @ [ person "Pale Ghoul" here Hostile ],
                    "We search here and then go to the Far Chapel.",
                    [],
                    far,
                    [ far ]
                    "somebody who has moved unseen",
                    beenFar
                    @ [ person "Old Reeve" middle Friendly
                        PartyMoved(middle, world.Party)
                        PartyMoved(here, world.Party)
                        CharacterMoved(CharacterId "old-reeve", far) ],
                    "We go back to Old Reeve.",
                    [],
                    here,
                    []
                    "somebody whom they saw go there",
                    beenFar @ [ person "Old Reeve" here Friendly; CharacterMoved(CharacterId "old-reeve", far) ],
                    "We go to Old Reeve.",
                    [],
                    far,
                    [ middle; far ]
                    "put off", beenFar, "We go to the Far Chapel once we have rested.", [], here, []
                    "once they are there",
                    beenFar,
                    "We go to the Far Chapel and once we are there we knock.",
                    [],
                    far,
                    [ middle; far ]
                    "others whom they watch",
                    beenFar,
                    "We watch the monks as they rise and go to the Far Chapel.",
                    [],
                    here,
                    []
                    "there and back", beenFar, "We go to the Far Chapel and back.", [], here, []
                    "one is sent", beenFar, "We ask him to pack and go to the Far Chapel.", [], here, [] ] do
                  let! (page: Page), _, _, _ = playedFrom (pages events) look words false [ ops ]

                  let moved =
                      page.Events
                      |> List.choose (function
                          | PartyMoved(toward, _) -> Some toward
                          | _ -> None)

                  Expect.equal ((Evolve.ofPages (pages events @ [ { page with Number = 1 } ])).PartyLocation) ends name
                  Expect.equal (List.last (here :: moved)) ends name

                  if name.StartsWith "a foe on the way costs" then
                      let minutes events = World.minutes (Evolve.ofPages events).Clock
                      let before, after = minutes (pages events), minutes (pages events @ [ { page with Number = 1 } ])

                      Expect.isTrue
                          (after - before >= 60 && after - before < 90)
                          $"three miles: {after - before} minutes"

                  if not moved.IsEmpty then
                      Expect.equal moved moves $"{name}: way by way"
          }

          testTask "words that go up the only stairs here begin the page at their top, before any blow" {
              let stairs label =
                  caveBeside here world.Locations[here]
                  |> List.map (function
                      | ExitAdded(from, way) when from = here -> ExitAdded(from, { way with Label = label })
                      | event -> event)

              let bandit life =
                  CharacterCreated
                      { world.Characters[tam] with
                          Id = CharacterId "shadowy-bandit"
                          Name = "Shadowy Bandit"
                          Location = here
                          Life = life }

              let first = "Now up the stairs, all of us!"
              let blow = $"{first} We hit the nearest bandit."

              for words, label, life, goes in
                  [ blow, "up the stairs", Dead, true
                    "We charge up the stairs and hit the nearest bandit.", "the stone steps up", Dead, true
                    "Then we go upstairs and look around.", "climb the stairs", Dead, true
                    blow, "down the stairs", Dead, false
                    blow, "up the rock", Dead, false
                    // Somebody alive here whom the words may mean.
                    blow, "up the stairs", Alive, false
                    "We look up the stairs and wait.", "up the stairs", Dead, false
                    "We go up the stairs to the old gallery.", "up the stairs", Dead, false
                    "Tam, up the stairs!", "up the stairs", Dead, false
                    "We carry the dead bandit and go up the stairs.", "up the stairs", Dead, false ] do
                  let! (page: Page), isThere, _, _ =
                      playedFrom (pagesWith (stairs label @ [ bandit life ])) (NoRoll "a blow") words false [ [] ]

                  Expect.equal (isThere, page.Events.Head.IsPartyMoved) (goes, goes) $"{words} | {label} | {life}"
          }

          testTask "a page that tells the event waiting here ends here, whatever the answer has" {
              let opening, beat, _ = ArcStepTests.placedPages ()
              let before = Evolve.ofPages [ opening ]
              let place = before.PartyLocation

              let due =
                  { blank 1 with
                      Events = caveBeside place before.Locations[place] @ [ BeatDue(beat.Key, 1) ] }

              for words, isTold in [ "We look over the rail.", true; "We look for the cave.", true ] do
                  let! (page: Page), isThere, (requests: string list), _ =
                      playedFrom [ opening; due ] (NoRoll "a look") words false [ [ MoveParty cave ] ]

                  Expect.equal (requests.Head.Contains beat.What) isTold "the event is told"
                  Expect.isFalse isThere words
          }

          testTask "an event that waits where the words walk to is held on the page that rests there (#574)" {
              let opening, beat, _ = ArcStepTests.placedPages ()
              let before = Evolve.ofPages [ opening ]
              let place = before.PartyLocation

              let left =
                  { blank 1 with
                      Events = caveBeside place before.Locations[place] @ [ PartyMoved(cave, before.Party) ] }

              let name = World.placeName before place

              for act, words, isTold in
                  [ NoRoll "a look", $"We go back to {name} and look around.", true
                    TakeRest LongRest, $"We go back to {name} and sleep.", false ] do
                  let! (page: Page), _, (requests: string list), _ =
                      playedFrom [ opening; left ] act words false [ []; [] ]

                  Expect.equal page.Timings["walkedfirst"] 1.0 "they walked"
                  Expect.equal (requests.Head.Contains beat.What) isTold words
          }

          testTask "an event that waits on the way stops the walk, and code says so above the storyteller's words" {
              let opening, beat, _ = ArcStepTests.placedPages ()
              let before = Evolve.ofPages [ opening ]
              let place = before.PartyLocation
              let far = LocationId "far-chapel"

              // The story begins in the cave, so that they have never been where the event waits.
              let opening =
                  { opening with
                      Events =
                          opening.Events
                          |> List.map (function
                              | StoryBegan(bible, _) -> StoryBegan(bible, cave)
                              | event -> event) }

              let left =
                  { blank 1 with
                      Narration = $"Beyond {World.placeName before place} stands the Far Chapel."
                      Events =
                          caveBeside place before.Locations[place]
                          @ [ LocationCreated
                                  { before.Locations[place] with
                                      Id = far
                                      Name = "The Far Chapel"
                                      Exits = [] }
                              ExitAdded(
                                  place,
                                  { To = far
                                    Label = "on"
                                    Tags = Set.empty }
                              )
                              PartyMoved(cave, before.Party) ] }

              let! (page: Page), _, (requests: string list), _ =
                  playedFrom [ opening; left ] (NoRoll "a look") "We go to the Far Chapel." false [ [ MoveParty far ] ]

              let line = "On the way to the Far Chapel, at "
              Expect.equal (Evolve.ofPages [ opening; left; page ]).PartyLocation place "they stand where it waits"
              Expect.stringContains requests.Head beat.What "the event is told"
              Expect.stringStarts page.Narration line "and what stopped them"

              // A walk that nothing stops says nothing of it.
              let! (page: Page), _, _, _ =
                  playedFrom
                      [ opening; left ]
                      (NoRoll "a look")
                      $"We go to {World.placeName before place}."
                      false
                      [ [] ]

              Expect.isFalse (page.Narration.Contains "something stopped them") "nothing stopped them"
          }

          testTask "whom the party escorts walks with it, unless the line before told them to wait (#574, #604)" {
              let job =
                  QuestStarted
                      { Id = QuestId "job"
                        Title = "A Slow Walk"
                        Goal = "Escort Old Tam to Kiln."
                        Notes = []
                        Status = Active }

              let opening = pagesWith (caveBeside here world.Locations[here] @ [ job ])

              let told =
                  { blank 1 with
                      Input = "Old Tam, wait here."
                      Events = [ WaitSet(tam, Some here) ] }

              for pages, stands, why in
                  [ opening, cave, "nobody told him to wait"
                    opening @ [ told ], here, "told on the line before"
                    opening @ [ told; blank 2 ], cave, "the party stayed beside him: the wait is over" ] do
                  let! (page: Page), isThere, _, _ =
                      playedFrom pages (NoRoll "a look") "We go to Ledge Cave and look around." false [ [] ]

                  Expect.isTrue isThere "the party walks"
                  Expect.equal (Evolve.ofPages (pages @ [ page ])).Characters[tam].Location stands why
          }

          testTask "typed words walk nobody past what stops them (#574)" {
              let words = "We go to Ledge Cave and look around."

              for events, why in
                  [ [ caveShut ], "the way is shut"
                    wolfHere, "a foe is here"
                    [ LifeChanged(List.last world.Party, Down) ], "a hero is down"
                    [ DcSet
                          { Against = Obstacles.way here cave
                            Check = SkillCheck Athletics
                            Difficulty = Hard } ],
                    "the way has asked for a roll" ] do
                  let! (page: Page), isThere, (requests: string list), _ = playedWith words false events false [ [] ]
                  Expect.isFalse (isThere || page.Events |> List.exists _.IsPartyMoved) why
                  Expect.isFalse (requests.Head.Contains "WHERE THEY ARE") "and nobody is told that they went"
          }

          testTask "a hero who is down keeps them, and the Resolver is told why (#435)" {
              for ops in [ []; [ MoveParty(LocationId "ledge-cave") ] ] do
                  let! (page: Page), isThere, (requests: string list), _ =
                      pressedAfter false [ LifeChanged(List.last world.Party, Down) ] true [ ops ]

                  Expect.isFalse isThere "they stay, whatever the answer moves"
                  Expect.stringContains requests.Head "cannot walk and nobody leaves without them" "it is told why"
                  Expect.stringContains page.Beat "They do not get to Ledge Cave" "and so is the page"
          }

          testTask "on a quiet journey only the Narrator writes, and it is told the journey" {
              let! page, request, _ = played header.Seed "The road is long, and then the ford."
              Expect.equal page.Narration "The road is long, and then the ford." "told"
              Expect.isEmpty page.Actions "nothing was interpreted"
              Expect.stringContains request "JOURNEY:" "with its note"
          }

          testTask
              "a place that the journey is not about is not in what the Narrator is sent, though they have been there" {
              let mill = LocationId "old-mill"

              let went =
                  [ road 8
                    LocationCreated
                        { world.Locations[here] with
                            Id = mill
                            Name = "Gorse Mill"
                            Exits = [] }
                    ExitAdded(
                        here,
                        { To = mill
                          Label = "the lane to Gorse Mill"
                          Tags = Set.empty }
                    )
                    PartyMoved(mill, world.Party)
                    PartyMoved(here, world.Party) ]

              let! _, (request: string), _ = playedOn (pagesWith went) header.Seed "The road ran on."
              Expect.isFalse (request.Contains "Gorse Mill") "not listed, not a way out"
              Expect.stringContains request "Far Ford" "the goal is"
          }

          testTask "in a turn that the road table stops, the Narrator is not asked, and the reader sees code's page" {
              let seed =
                  [ 1UL .. 400UL ]
                  |> List.find (fun seed ->
                      stopIn (fst (draftWith seed (pagesWith [ road 8 ]))) |> Option.exists _.Row.IsSome)

              let! (page: Page), (request: string), (shown: string) = played seed "The road ran on."
              Expect.equal request "" "nothing is sent"
              Expect.equal page.Narration (fst (draftWith seed (pagesWith [ road 8 ]))).Narration "code's words"
              Expect.equal shown page.Narration "what the reader saw come in is the page"
          }

          test "a way read as a few steps is no short cut past a long road (#458)" {
              let hut = LocationId "hut"

              let exit toward =
                  { To = toward
                    Label = "a stair"
                    Tags = Set.empty }

              let steps: RoadStep.Ask = fun _ _ _ words -> Task.FromResult(odds "STEPS" words)

              // The hut is a few steps from the ford, and a page then joins it to the start.
              let given count =
                  let pages =
                      pagesWith
                          [ road count
                            LocationCreated
                                { (Evolve.ofPages (pagesWith [])).Locations[ford] with
                                    Id = hut
                                    Name = "Hut"
                                    Exits = [] }
                            ExitAdded(ford, exit hut)
                            ExitAdded(hut, exit ford) ]

                  let last =
                      { blank 1 with
                          Events = [ ExitAdded(here, exit hut); ExitAdded(hut, exit here) ] }

                  (RoadStep.measureNew steps (pages @ [ last ])).GetAwaiter().GetResult()
                  |> List.map (function
                      | WayMeasured way -> way.Miles
                      | other -> failtest $"%A{other}")

              Expect.equal (given 38) [ 19 ] "half the road"
              Expect.equal (given 3) [] "within a town, a stair is a stair"
          }

          test "a place known by its name alone is a short walk, and nothing is asked (a stair of seven miles)" {
              let ask: RoadStep.Ask = fun _ _ _ words -> Task.FromResult(odds "ROAD" words)

              let lengths description =
                  let stair =
                      [ LocationCreated
                            { world.Locations[here] with
                                Id = ford
                                Name = "The Cellar Steps"
                                Description = description
                                Exits = [] }
                        ExitAdded(
                            here,
                            { To = ford
                              Label = "the way to The Cellar Steps"
                              Tags = Set.empty }
                        ) ]

                  let page =
                      { blank 0 with
                          Events = setupEvents @ stair }

                  (RoadStep.measureNew ask [ page ]).GetAwaiter().GetResult()
                  |> List.filter (function
                      | WayMeasured way -> way.One = ford || way.Other = ford
                      | _ -> false)

              Expect.isEmpty (lengths "") "no words"
              Expect.isEmpty (lengths "The cellar steps") "its name again"
              Expect.isNonEmpty (lengths "A village a morning's walk off.") "words to go by"
          }

          test
              "a job's place is near the one who asks, unless the job's own words make it far (#589: ten miles for the wall in town)" {
              let asked = System.Collections.Concurrent.ConcurrentQueue<string>()

              let ask: RoadStep.Ask =
                  fun _ _ question words ->
                      asked.Enqueue question
                      Task.FromResult(odds "ROAD" words)

              let lengths goal =
                  let wall =
                      { world.Locations[here] with
                          Id = LocationId "wall"
                          Name = "The Wall of Letters"
                          Description = "People push letters into the gaps between the stones."
                          Exits = [] }

                  let hook: Hook =
                      { Key = HookKey "h1"
                        Title = "Letters"
                        Goal = goal
                        Holder = ContactPlace here
                        Pay = Small
                        Taken = None
                        Place =
                          Some
                              { At = wall.Id
                                Why = "The new road there is a mile longer."
                                Done = "they are brought"
                                Wants = []
                                Really = ""
                                Against = CharacterId "nobody"
                                Stood = false
                                Doubted = false
                                Told = false
                                Thing = None
                                Carried = None
                                Fetch = None
                                Shown = ""
                                InView = false } }

                  let page =
                      { blank 0 with
                          Beat = "They ride for two days."
                          Events = setupEvents
                          Arced =
                              Some
                                  [ LocationCreated wall
                                    ExitAdded(
                                        here,
                                        { To = wall.Id
                                          Label = "the way there"
                                          Tags = Set.empty }
                                    )
                                    HooksSeeded(here, 0, [ hook ]) ] }

                  (RoadStep.measureNew ask [ page ]).GetAwaiter().GetResult()
                  |> List.filter (function
                      | WayMeasured way -> way.One = wall.Id || way.Other = wall.Id
                      | _ -> false)

              Expect.isEmpty (lengths "Go to the wall and bring the letters.") "in the town"

              Expect.isNonEmpty
                  (lengths "Go to the wall, two days' ride from here, and bring the letters.")
                  "far by its words"

              Expect.isTrue (asked |> Seq.exists _.Contains("two days' ride")) "and asked of those words"
              Expect.isFalse (asked |> Seq.exists _.Contains("They ride for two days")) "not of the page's road"
          }

          test "the next book asks nothing about the ways it takes over from the last one (#479)" {
              let ask: RoadStep.Ask = fun _ _ _ _ -> failtest "asked"
              let opening = pagesWith [ SecretsCarried [] ]
              Expect.equal ((RoadStep.measureNew ask opening).GetAwaiter().GetResult()) [] "no lengths"
          }

          test "after more than a week on the road, the day is not the next one (#479)" {
              for seed in 1UL .. 60UL do
                  let page, _ = draftWith seed (pagesWith [ road 200 ])
                  Expect.isFalse (page.Narration.Contains "the next day") page.Narration
          }

          test "a new way is measured from the answer: a few steps has no miles, a day is asked about its land" {
              Expect.equal (measured "STEPS" |> fst) [] "steps"
              let day, asked = measured "ROAD"
              Expect.equal day.Length 1 "one length for the way, not two"
              Expect.contains asked "roughcheck" "and its land"
              Expect.equal (measured "ROAD" |> fst) day "the same each time"

              match day with
              | [ WayMeasured way ] -> Expect.equal way.Terrain Terrain.Rough "rough"
              | _ -> ()
          }

          test "at a roadside, whoever stays is said to stay, first on the page, however it is told (#483)" {
              let stopped, _ =
                  drafts.Value
                  |> fst
                  |> List.find (fun (page, _) ->
                      (stopIn page).Value.Kind.IsNeed && page.Events |> List.exists _.IsCharacterCreated)

              let pages = pagesWith [ road 8 ] @ [ stopped ]
              let world = Evolve.ofPages pages

              let names =
                  [ for person in world.Characters.Values do
                        if person.Location = world.PartyLocation && not (List.contains person.Id world.Party) then
                            person.Name.ToLowerInvariant() ]

              Expect.isNonEmpty names "somebody is there"

              for seed in 1UL .. 40UL do
                  let page, note = draftWith seed pages
                  let first = Speech.sentences page.Narration |> List.head

                  for name in names do
                      Expect.stringContains (first.ToLowerInvariant()) $"the {name}" page.Narration
                      Expect.stringContains (page.Summary.ToLowerInvariant()) $"the {name}" "later pages know it"

                  if note.IsSome then
                      Expect.equal page.Narration first "the rest is the Narrator's"
          }

          test "a companion told to wait is said to stay, and is found again where the road ends (#582)" {
              let start = pagesWith [ road 8 ]
              let world = Evolve.ofPages start

              let companion =
                  { world.Characters[tam] with
                      Kind = PlayerCharacter
                      Class = Some "fighter"
                      Joined = Some world.Clock }

              let told events = pagesWith (road 8 :: CompanionJoined companion :: events)
              let waits = told [ WaitSet(tam, Some world.PartyLocation) ]

              for seed in 1UL .. 20UL do
                  let page, _ = draftWith seed waits
                  let first = Speech.sentences page.Narration |> List.head
                  Expect.stringContains first "Old Tam" "first of all the page says who stays"
                  Expect.equal (first.Split("Old Tam").Length) 2 "and names him once, not among those who go"
                  let after = Evolve.fold (Evolve.ofPages waits) page.Events
                  Expect.isFalse (List.contains tam after.Party) "and he does"

              // The storyteller's facts: at the event it belongs to, and once.
              let cave = LocationId "ledge-cave"

              let facts events =
                  let before = Evolve.ofPages waits
                  Slice.facts before (Evolve.fold before events) events

              let goes = PartyMoved(cave, world.Party)
              let back = PartyMoved(world.PartyLocation, world.Party)
              let lines = facts [ goes; back ]
              Expect.stringContains lines[0] "Old Tam stays behind" "as they go"
              Expect.isFalse (lines[0].Contains "with the party again") "and not yet back"
              Expect.stringContains lines[1] "Old Tam had waited" "as they come back"
              Expect.isFalse (lines[1].Contains "stays behind") "and no more"

              // Left somewhere else since the last journey, he is said to stay too, once.
              let apart =
                  told [ CharacterMoved(tam, LocationId "ledge-cave"); PartyMoved(world.PartyLocation, world.Party) ]

              let page, _ = draftWith 1UL apart
              let first = Speech.sentences page.Narration |> List.head
              Expect.stringContains first "Old Tam" "the page says that he stays in the cave"
              let again, _ = draftWith 1UL (apart @ [ page ])
              Expect.isFalse (again.Narration.Contains "Old Tam") "and the next does not say it again"

              let goal = (Evolve.ofPages start).Locations.Values |> Seq.find (fun place -> place.Name = "Far Ford")

              let ahead = told [ CharacterMoved(tam, goal.Id); PartyMoved(world.PartyLocation, world.Party) ]

              let arrived =
                  [ for seed in 1UL .. 40UL -> draftWith seed ahead ]
                  |> List.filter (fun (page, _) ->
                      (Evolve.fold (Evolve.ofPages ahead) page.Events).PartyLocation = goal.Id)

              Expect.isNonEmpty arrived "some arrive"

              for page, note in arrived do
                  Expect.stringContains page.Summary "Old Tam had waited" "they are together again"
                  let words = page.Narration + Option.defaultValue "" note
                  Expect.stringContains words "Old Tam had waited" "on the page, or for the Narrator to tell"
          }

          test "in a town only somebody just named is said to stay; never a foe or somebody hidden (#483)" {
              let told events input narration =
                  let pages =
                      pagesWith (road 33 :: events)
                      @ [ { blank 1 with
                              Input = input
                              Narration = narration } ]

                  [ for seed in 1UL .. 20UL -> (fst (draftWith seed pages)).Narration.Contains "Old Tam" ]
                  |> List.distinct

              Expect.equal (told [] "We look at the sea." "The sea is grey.") [ false ] "nobody named"
              Expect.equal (told [] "Tam, come with us!" "He nods.") [ true ] "the players' line"
              Expect.equal (told [] "Come with us!" "Old Tam nods.") [ true ] "the page"

              Expect.equal (told [ TagSet(Character tam, "hidden") ] "Come with us!" "Old Tam nods.") [ false ] "hidden"
          }

          test "whom the party has the job of bringing comes along, and is not said to stay (#483)" {
              let pages =
                  pagesWith
                      [ road 8
                        QuestStarted
                            { Id = QuestId "job"
                              Title = "A Slow Walk"
                              Goal = "Escort Old Tam to Far Ford."
                              Notes = []
                              Status = Active } ]

              for seed in 1UL .. 40UL do
                  let page, _ = draftWith seed pages
                  let after = Evolve.fold (Evolve.ofPages pages) page.Events
                  Expect.equal after.Characters[tam].Location after.PartyLocation "with them"
                  let first = Speech.sentences page.Narration |> List.head
                  Expect.stringContains first "Old Tam" "and the page says so"
                  Expect.isFalse (first.Contains "stay" || first.Contains "did not" || first.Contains "without") first
          }

          testTask
              "the Narrator's page has code's sentence above it, shown as it is kept; the prompt has none of it (#483)" {
              let named =
                  pagesWith [ road 8 ]
                  @ [ { blank 1 with
                          Input = "Old Tam, wait here."
                          Narration = "The sea is grey." } ]

              let seed = [ 1UL .. 400UL ] |> List.find (fun seed -> (draftWith seed named |> snd).IsSome)

              let sentence = (fst (draftWith seed named)).Narration
              let! (page: Page), (request: string), (shown: string) = playedOn named seed "The road ran on."
              Expect.stringContains sentence "Old Tam" "somebody stays"
              Expect.equal page.Narration $"{sentence}\n\nThe road ran on." "above"
              Expect.equal shown page.Narration "what was shown is what is kept"
              Expect.isFalse (request.Contains sentence) "code's alone"
          } ]
