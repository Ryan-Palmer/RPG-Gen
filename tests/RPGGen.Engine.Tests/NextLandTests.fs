/// A land for the next act (#365, NextLand): which one, what is made of it, who may see it, and how it is told of.
module RPGGen.Engine.Tests.NextLandTests

open System
open System.Collections.Concurrent
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private maps = Tables.Neighbours.maps

let private setup (id: string) =
    let spec = Lands.openings[id]
    let events = Setup.opening spec |> Result.defaultWith (fun errors -> failwith $"{errors}")
    events @ NextLand.first spec events

/// Page 0 of a story in this land, with the arc of the fake writer: three acts, the first one detailed.
let private opening (id: string) =
    let world = Evolve.fold Evolve.empty (setup id)
    let writer = (ArcStepTests.fakeWriter [ ArcStepTests.spine ]).Writer

    let arc, _ =
        (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None).Result
        |> Result.defaultWith failwith

    { NotebookPromptTests.blank 0 with
        Events = setup id @ arc }

let private bog = "berry-bogs-of-the-one-sluice"

let private actOf (world: World) number = world.Arc.Value.Acts |> List.find (fun act -> act.Number = number)

/// The story with the second act's land made on its last page.
let private opened (id: string) =
    let page = opening id
    let world = Evolve.ofPages [ page ]
    let events = NextLand.opened [] [ page ] world (actOf world 2)

    [ { page with
          Arced = Some((page.Arced |> Option.defaultValue []) @ events) } ],
    events

let private regionOf (events: Event list) =
    events
    |> List.pick (function
        | RegionOpened region -> Some region
        | _ -> None)

let private idOf (region: Region) = maps |> List.find (snd >> (=) region.Name) |> fst

/// The names of a land's first four places.
let private placesIn (land: string) =
    let spec = Lands.openings[maps |> List.find (snd >> (=) land) |> fst]
    spec.StartName :: (spec.Nearby |> List.map _.Name)

let private namesOf (land: string) = land :: placesIn land |> List.map StoryArc.bareName

let private beside (id: string) =
    Tables.Neighbours.neighbours
    |> List.choose (fun row ->
        if row.One = id then Some row.Other
        elif row.Other = id then Some row.One
        else None)

/// The act's events, all of them at the land's second place.
let private actThere (world: World) (region: Region) =
    let place =
        region.Places
        |> Seq.map (fun id -> world.Locations[id])
        |> Seq.find (fun place -> place.Exits.Length = 1)

    let entry =
        { Key = CastKey "far-place"
          Kind = CastPlace
          Name = place.Name
          Pronouns = None
          Role = "where it happens"
          Wants = None
          Safe = true
          Hub = None
          Bound = Some(Location place.Id, 0) }

    place, entry

let private looked (world: World) =
    let roll =
        { Faces = [ 12 ]
          Kept = 12
          Modifier = 0
          Total = 12
          Advantage = Normal }

    [ Checked(world.Party.Head, SkillCheck Perception, 10, roll, true) ]

/// The pages with one event that waits in the new land and none anywhere else.
let private waitingThere () =
    let pages, events = opened bog
    let world = Evolve.ofPages pages
    let place, entry = actThere world (regionOf events)
    let arc = world.Arc.Value
    let beat = arc.Beats |> List.find (fun beat -> not beat.Turn)

    let arc =
        { arc with
            Cast = arc.Cast @ [ entry ]
            Beats = [ { beat with Needs = [ entry.Key ] } ] }

    pages, { world with Arc = Some arc }, place, regionOf events

/// Act 1 is over and act 2 has begun in the new land; the party is still in the first one. `also`: more in the plot step.
let private crossing (also: World -> Event list) =
    let pages, events = opened bog
    let begun = pages.Head.Arced.Value @ [ ActEnded(1, 0); ActBegan(2, 0) ]

    let withThis arced = [ { pages.Head with Arced = Some arced } ]

    let world = Evolve.ofPages (withThis begun)
    let gate = (CastMade.longRoad world (Seq.head (regionOf events).Places)).Value.Gate
    withThis (begun @ also world), gate

/// Somebody of the story, at this place.
let private somebody (world: World) (id: string) (place: LocationId) =
    { world.Characters[world.Party.Head] with
        Id = CharacterId id
        Name = "Wenna Tallow"
        Kind = NonPlayer
        Attitude = Friendly
        Location = place }

let private wenna = CharacterId "wenna-tallow"

let private wennaAt (place: World -> LocationId) (world: World) =
    [ CharacterCreated(somebody world "wenna-tallow" (place world)) ]

let private moved number (place: LocationId) (world: World) =
    { NotebookPromptTests.blank number with
        Events = [ PartyMoved(place, world.Party) ] }

/// Quiet pages, up to and with page `last`.
let private quiet (pages: Page list) last =
    pages @ [ for number in pages.Length .. last -> NotebookPromptTests.blank number ]

/// Act 2 has a night event of this kind, ready, with Wenna of the land they leave.
let private nightWith (kind: CastKey -> NightKind) (world: World) =
    let arc = world.Arc.Value
    let needed = StoryArc.turnOf 2 arc |> Option.map _.Needs |> Option.defaultValue []

    let who =
        arc.Cast |> List.find (fun entry -> entry.Kind = CastPerson && not (List.contains entry.Key needed))

    let night =
        { Key = NightKey "n1"
          Kind = kind who.Key
          After = Met who.Key
          Moment = OnWaking
          What = "something comes"
          Ready = Some 0
          Told = None }

    wennaAt _.PartyLocation world
    @ [ CastBound(who.Key, Character wenna, 0); NightsWritten(2, [ night ]) ]

/// A scene about Wenna, and a secret whose clues are with her and where the party is.
let private leftOpen (world: World) =
    let clue text site =
        { Text = text
          Site = site
          FoundOn = None }

    let secret =
        { Truth = "The mill burns at night"
          Clues =
            [ clue "ash" (WithPerson wenna)
              clue "smoke" (AtPlace world.PartyLocation)
              clue "talk" (Anywhere "") ]
          EarnedOn = None
          ToldOn = None }

    wennaAt _.PartyLocation world
    @ [ NotebookUpdated
            { world.Notebook with
                Secrets = [ secret ]
                Scene =
                    Some
                        { Question = "Will Wenna open the mill?"
                          Endings = []
                          Began = 0 } } ]

/// Two lands are apart until the party has taken the road between them.
[<Tests>]
let apart =
    testList
        "nothing of one land is in the other"
        [ test "nobody and nowhere of the land they left is brought back in the new one" {
              let pages, gate = crossing (wennaAt _.PartyLocation)
              let world = Evolve.ofPages pages
              let nextDoor = world.Locations[world.PartyLocation].Exits.Head.To
              Expect.isSome (StoryArc.callback (quiet (pages @ [ moved 1 nextDoor world ]) 16)) "met in this land"
              let away = pages @ [ moved 1 gate world; moved 2 nextDoor world ]

              // The gate itself is the only thing known in the new land, and the party has just been in it.
              let there = quiet (pages @ [ moved 1 gate world ]) 16
              Expect.isNone (StoryArc.callback there) "days away"
              Expect.isSome (StoryArc.callback (quiet away 16)) "and again once they are back"
          }

          test "whoever knows of the next act's event is not made in the land they are about to leave" {
              let entry =
                  { Key = CastKey "far-voice"
                    Kind = CastPerson
                    Name = "Idle Tom"
                    Pronouns = None
                    Role = "somebody who saw it"
                    Wants = None
                    Safe = true
                    Hub = None
                    Bound = None }

              let pages, gate = crossing (fun _ -> [])
              let world = Evolve.ofPages pages
              let arc = world.Arc.Value
              let first = StoryArc.beatsOf 2 arc |> List.head

              let beat =
                  { first with
                      Turn = false
                      Needs = []
                      Opened = None
                      Routes =
                          [ { Text = "a word"
                              Via = Some entry.Key } ] }

              let away =
                  { world with
                      Arc =
                          Some
                              { arc with
                                  Cast = arc.Cast @ [ entry ]
                                  Beats = [ beat ] } }

              let toms (world: World) =
                  (Evolve.fold world (ArcStep.siteRoutes world 1)).Characters.Values
                  |> Seq.filter (fun who -> who.Name = "Idle Tom")
                  |> Seq.map _.Location
                  |> Seq.toList

              Expect.isEmpty (toms away) "nobody here"
              Expect.equal (toms { away with PartyLocation = gate }) [ gate ] "made there, once they are"

              // The page of a turning point earns the next event's lead, so it is opened before they set out.
              let opened =
                  { away with
                      PartyLocation = gate
                      Arc =
                          away.Arc
                          |> Option.map (fun arc ->
                              { arc with
                                  Beats = [ { beat with Opened = Some 0 } ] }) }

              Expect.equal (toms opened) [ gate ] "for an event opened on the way too"
          }

          test "a night event of the next act waits for its land" {
              let sign, gate = crossing (nightWith (fun _ -> Sign))
              let world = Evolve.ofPages sign
              Expect.isNone (Night.due world) "not before the road"
              Expect.isSome (Night.due (Evolve.ofPages (sign @ [ moved 1 gate world ]))) "there"
          }

          test "an act whose land was never made has its nights where they are" {
              let visit, _ = crossing (nightWith Comes)
              let world = Evolve.ofPages visit

              let gone =
                  { world with
                      Regions = [ world.Regions.Head ] }

              Expect.isSome (Night.due gone) "she comes"
          }

          test "nobody walks into the camp from another land" {
              let visit, gate = crossing (nightWith Comes)
              let there = moved 1 gate (Evolve.ofPages visit)
              Expect.isNone (Night.due (Evolve.ofPages (visit @ [ there ]))) "she lives days away"

              let along =
                  { there with
                      Events = there.Events @ [ CharacterMoved(wenna, gate) ] }

              Expect.isSome (Night.due (Evolve.ofPages (visit @ [ along ]))) "but not if she came too"
          }

          test "a scene of the land they left is over in the new one, and the first page after the road is told so" {
              let pages, gate = crossing leftOpen
              let world = Evolve.ofPages pages
              let step pages = Notebook.advance pages Notebook.noAnswers
              Expect.isSome (step (quiet pages 1)).Scene "it goes on here"

              let marched (page: Page) =
                  { page with
                      Events = page.Events @ [ RoadTaken([], 480) ] }

              let arrived = marched (moved 1 gate world)
              let after = step (pages @ [ arrived ])
              Expect.isNone after.Scene "over"
              Expect.equal after.Pending [ SceneOver "Will Wenna open the mill?" ] "told"

              // Another page that code writes: nobody has read the note yet.
              let next = marched (NotebookPromptTests.blank 2)

              Expect.equal
                  (step (pages @ [ { arrived with Plotted = Some after }; next ])).Pending
                  after.Pending
                  "it waits"
          }

          test "a secret of the land they left takes no room in the new one, and waits for them" {
              let pages, gate = crossing leftOpen
              let world = Evolve.ofPages pages

              let openAfter pages =
                  let world = Evolve.ofPages pages
                  Notebook.openSecrets (World.parked world) world.Notebook

              Expect.hasLength (openAfter pages) 1 "open here"
              let there = pages @ [ moved 1 gate world ]
              Expect.isEmpty (openAfter there) "it takes no room there"
              let long = Notebook.advance (quiet there 12) Notebook.noAnswers

              Expect.isTrue (long.Secrets |> List.forall (_.Clues >> List.exists _.Site.IsAtPlace)) "nor turns up there"

              Expect.hasLength (openAfter (there @ [ moved 2 world.PartyLocation world ])) 1 "it waits where it was"
          }

          test "the first page there is told what a page said of the turning point, not more" {
              let pages, gate = crossing (fun _ -> [])
              let turn = StoryArc.turnOf 1 (Evolve.ofPages pages).Arc.Value |> Option.get

              let ended also =
                  [ { pages.Head with
                        Summary = "The sluice gave way."
                        Arced = Some(pages.Head.Arced.Value @ also @ [ BeatReached(turn.Key, 0) ]) }
                    moved 1 gate (Evolve.ofPages pages) ]

              let note pages = ArrivalPrompts.newLandNote (Evolve.ofPages pages) pages
              let read = note (ended [])
              Expect.stringContains read "The sluice gave way." "what the page said"
              Expect.isFalse (read.Contains turn.What) "and not the plan's own words"
              Expect.stringContains (note (ended [ BeatGiven(turn.Key, 0) ])) turn.What "one that was given to a page"
          }

          test "the road to the land is not the way to the event in it" {
              let pages, world, place, _ = waitingThere ()

              let words, events =
                  Expect.wantSome (WayClue.tell world pages (looked world) None) "told"
                  |> fun (events, words) -> words, events

              Expect.stringContains words "the long road" "the road"
              let gate = (CastMade.longRoad world place.Id).Value.Gate

              let there =
                  { Evolve.fold world events with
                      PartyLocation = gate }

              let told =
                  pages
                  @ [ { NotebookPromptTests.blank 1 with
                          Narration = $"{words} {place.Name}."
                          Events = events } ]

              let _, near = Expect.wantSome (WayClue.tell there told (looked there) None) "told again, there"
              Expect.stringContains near place.Name "the place itself"
          }

          test "a land whose first place has another name in its file now still has a road on" {
              let pages, events = opened bog
              let first = (Evolve.ofPages pages).Regions.Head

              let renamed =
                  pages
                  |> List.map (fun page ->
                      { page with
                          Events =
                              page.Events
                              |> List.map (function
                                  | LocationCreated location when location.Name = (placesIn first.Name).Head ->
                                      LocationCreated { location with Name = "Another Name" }
                                  | event -> event) })

              let world = Evolve.ofPages renamed
              let act = actOf world 2

              let bare =
                  { world with
                      Regions = [ world.Regions.Head ] }

              let made = NextLand.opened [] renamed bare act
              Expect.isTrue (made |> List.exists _.IsWayMeasured) "a road"
              Expect.isNonEmpty events "as before"
          } ]

[<Tests>]
let tests =
    testList
        "a land for the next act"
        [ test "each of our lands has a name of its own on the map" {
              Expect.equal (maps |> List.map fst |> Set.ofList) (Lands.openings |> Map.keys |> Set.ofSeq) "all of them"
              Expect.equal (maps |> List.distinctBy snd |> List.length) 16 "no name twice"
          }

          test "a story in one of our lands has its map's name from page 0, whoever the heroes are; no other story has" {
              for id, name in maps do
                  let region = regionOf (setup id)
                  let world = Evolve.fold Evolve.empty (setup id)
                  Expect.equal region.Name name id
                  Expect.equal region.Places (world.Locations |> Map.keys |> Set.ofSeq) "all its places"

              let spec =
                  { Lands.openings[bog] with
                      Party = Samples.compass.Party }

              Expect.hasLength (NextLand.first spec (setup bog)) 1 "other heroes"

              for KeyValue(key, spec) in Samples.ready do
                  Expect.isEmpty (NextLand.first spec []) key
          }

          test "the lands of acts 2 and 3 are drawn with the plan, each beside the one before, and no land twice" {
              for id, name in maps do
                  let world = Evolve.fold Evolve.empty (setup id)

                  for trouble in [ "a theft"; "a feud"; "a lost heir"; "a plague" ] do
                      let world = { world with Trouble = Some trouble }
                      let lands = NextLand.drawn [] world world.PartyLocation
                      Expect.equal (NextLand.drawn [] world world.PartyLocation) lands "the same again"
                      Expect.equal (List.distinct (name :: lands)).Length 3 "three lands"

                      for one, other in List.pairwise (name :: lands) do
                          let idOf name = maps |> List.find (snd >> (=) name) |> fst
                          Expect.contains (beside (idOf one)) (idOf other) "beside"

                  let acts = (Evolve.ofPages [ opening id ]).Arc.Value.Acts |> List.map _.Land

                  Expect.equal
                      acts
                      (None :: (NextLand.drawn [] world world.PartyLocation |> List.map Some))
                      "in the plan"

              let draws =
                  let world = Evolve.fold Evolve.empty (setup bog)

                  [ for trouble in "abcdefgh" ->
                        NextLand.drawn
                            []
                            { world with
                                Trouble = Some(string trouble) }
                            world.PartyLocation ]

              Expect.isGreaterThan (List.distinct draws).Length 1 "another trouble may lead elsewhere"
          }

          test "act 2's land is made as the act begins, with its road's length and no road" {
              for id, _ in maps do
                  let pages, events = opened id
                  let region = regionOf events
                  let world = Evolve.ofPages pages
                  Expect.equal (Some region.Name) (actOf world 2).Land "the one in the plan"
                  Expect.hasLength region.Places 4 "its first place and three more"

                  let road = Expect.wantSome (CastMade.longRoad world (Seq.head region.Places)) "its road"
                  Expect.equal road.Near world.PartyLocation "from the first place here"

                  Expect.equal
                      world.Locations[road.Gate].Name
                      Lands.openings[idOf region].StartName
                      "to the first there"

                  Expect.isFalse (CastMade.isLaid world road) "not laid"
                  Expect.isEmpty (NextLand.opened [] pages world (actOf world 2)) "made once"

                  let before = Evolve.ofPages [ opening id ]
                  Expect.equal (Invariants.check before world) (Invariants.check before before) "nothing is broken"
          }

          test "no land for a story of another world, nor for a sequel or a campaign file, whose plans hold none" {
              let page = opening bog
              let world = Evolve.ofPages [ page ]
              Expect.isEmpty (NextLand.drawn [] { world with Regions = [] } world.PartyLocation) "no land of ours"
              Expect.isEmpty (NextLand.opened [] [ page ] world { actOf world 2 with Land = None }) "none in the plan"

              let writer = (ArcStepTests.fakeWriter [ ArcStepTests.spine ]).Writer

              let sequel, _ =
                  (ArcStep.draftWith (Some "about") writer world [] world.PartyLocation 0 CancellationToken.None).Result
                  |> Result.defaultWith failwith

              let arc = (Evolve.fold world sequel).Arc.Value
              Expect.isTrue (arc.Acts |> List.forall _.Land.IsNone) "a sequel"
          }

          test "act 3's road leaves from act 2's land, or from the first one, both marches long, if they never went" {
              for id, _ in maps do
                  let pages, events = opened id
                  let world = Evolve.ofPages pages
                  let road = (CastMade.longRoad world (Seq.head (regionOf events).Places)).Value

                  let third pages =
                      let world = Evolve.ofPages pages
                      let made = NextLand.opened [] pages world (actOf world 3)
                      Expect.equal (Some (regionOf made).Name) (actOf world 3).Land "the third"

                      made
                      |> List.pick (function
                          | WayMeasured way -> Some way
                          | _ -> None)

                  let there =
                      { NotebookPromptTests.blank 1 with
                          Events = [ PartyMoved(road.Gate, world.Party) ] }

                  let fromThere = third (pages @ [ there ])
                  Expect.equal fromThere.One road.Gate "from the second"
                  let fromHome = third pages
                  Expect.equal fromHome.One road.Near "from the first"
                  Expect.equal fromHome.Miles (road.Way.Miles + fromThere.Miles) "both marches"
          }

          test "the planner is told that acts 2 and 3 happen elsewhere, and nothing of where" {
              let world = Evolve.fold Evolve.empty (setup bog)
              let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]
              (ArcStep.draft fake.Writer world [] world.PartyLocation 0 CancellationToken.None).Wait()
              let _, prompt = fake.Asked |> Seq.find (fst >> (=) "spine")
              Expect.stringContains prompt "act 1 happens in Redwater" "act 1's"

              for land in NextLand.drawn [] world world.PartyLocation do
                  for name in namesOf land do
                      Expect.isFalse (StoryArc.repeats name prompt) name
          }

          test
              "a turning point that does not tell of the next land is asked for again, then code adds it; no route's writer is told" {
              let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]
              let page = opening bog
              let land = (actOf (Evolve.ofPages [ page ]) 3).Land.Value

              let ended =
                  { NotebookPromptTests.blank 1 with
                      Events = [ ActEnded(1, 1); ActBegan(2, 1) ] }

              let calls: ArcStep.Calls =
                  { Ask = fun _ _ _ -> Task.FromResult false
                    Sure = fun _ _ _ -> Task.FromResult false
                    Writer = fake.Writer }

              let events, _ = (ArcStep.before calls [ page; ended ] CancellationToken.None).Result
              let world = Evolve.fold (Evolve.ofPages [ page; ended ]) events
              let drafts = fake.Asked |> Seq.filter (fst >> (=) "detail") |> Seq.map snd |> Seq.toList
              Expect.hasLength drafts 2 "asked once more"
              Expect.stringContains drafts[1] $"it does not tell of {land}" "and told why"
              let turn = (StoryArc.turnOf 2 world.Arc.Value).Value
              Expect.stringContains turn.What $"leads on to {land}, " "code's line"

              for beat in StoryArc.beatsOf 2 world.Arc.Value |> List.filter (_.Turn >> not) do
                  Expect.isFalse (beat.What.Contains land) "in no other event"

              for _, prompt in fake.Asked |> Seq.filter (fst >> (=) "routes") do
                  Expect.isFalse (prompt.Contains land) "not named to the routes' writer"
          }

          // The guarantee, with no model: the writer of an act has no place of another act's land to give (Ryan, 29 Dec).
          test
              "no request of an act names another act's land or a place there, but as what came before and as the way on" {
              for id in [ bog; "city-on-the-bridge"; "charcoal-forest"; "ship-breakers-port" ] do
                  let asked = ConcurrentQueue<string * string list * string>()
                  let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]

                  let writer =
                      { fake.Writer with
                          Act =
                              fun count places prompt ct ->
                                  asked.Enqueue("detail", places, prompt)
                                  fake.Writer.Act count places prompt ct
                          Routes =
                              fun beats sites prompt ct ->
                                  asked.Enqueue("routes", sites, prompt)
                                  fake.Writer.Routes beats sites prompt ct
                          Where =
                              fun prompt words ct ->
                                  // The question about an event's words weighs the lands; it writes nothing.
                                  if not (prompt.StartsWith "These lands lie days apart") then
                                      asked.Enqueue("where", [], prompt)

                                  fake.Writer.Where prompt words ct
                          // Every part fails its checks once, so that each draft is asked for again.
                          Odds = fun _ _ _ _ -> Task.FromResult [ Some(Map [ "YES", 0.0; "NO", 1.0 ]) ] }

                  let calls: ArcStep.Calls =
                      { Ask = fun _ _ _ -> Task.FromResult false
                        Sure = fun _ _ _ -> Task.FromResult false
                        Writer = writer }

                  let world = Evolve.fold Evolve.empty (setup id)

                  let arc, _ =
                      (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None).Result
                      |> Result.defaultWith failwith

                  let page =
                      { NotebookPromptTests.blank 0 with
                          Events = setup id @ arc }

                  let names =
                      (Evolve.ofPages [ page ]).Regions.Head.Name :: NextLand.drawn [] world world.PartyLocation
                      |> List.map namesOf

                  // The bogs' first act has the sluice, and so on: a name that two lands share is no sign.
                  let foreign number = List.concat names |> List.except names[number - 1]

                  let check number =
                      let requests = asked.ToArray() |> List.ofArray
                      asked.Clear()

                      Expect.isGreaterThan
                          (requests |> List.filter (fun (kind, _, _) -> kind = "detail")).Length
                          1
                          "asked again too"

                      Expect.exists requests (fun (kind, _, _) -> kind = "routes") "the routes"

                      for kind, sites, prompt in requests do
                          let lines = prompt.Split '\n' |> List.ofArray

                          // Who the heroes are and what came before may speak of the lands before this one.
                          let upto = lines |> List.tryFindIndex _.StartsWith("THIS ACT,") |> Option.defaultValue 0
                          let later = List.concat names[number..] |> List.except names[number - 1]

                          for index, line in List.indexed lines do
                              let isExit =
                                  line.StartsWith "- The way on: "
                                  || line.StartsWith "- What the next act is about, "
                                  || line.Contains ": it does not tell of "

                              // How far it is, and from where; and where the heroes stand, which is no answer.
                              let isDistance = line.StartsWith "WHERE IT HAPPENS: " || line.StartsWith "THE START, "
                              let barred = if index < upto then later else foreign number

                              if not isExit && not isDistance then
                                  for name in barred do
                                      Expect.isFalse
                                          (StoryArc.repeats name line)
                                          $"{id}, act {number}, {kind}: {name} in: {line}"

                          for site in sites do
                              Expect.isFalse
                                  (List.exists (StoryArc.sameName site) (foreign number))
                                  $"{site} is no site"

                  check 1

                  let next number pages =
                      let at = List.length pages

                      let pages =
                          pages
                          @ [ { NotebookPromptTests.blank at with
                                  Summary = "They stood there."
                                  Events =
                                      [ for beat in StoryArc.beatsOf (number - 1) (Evolve.ofPages pages).Arc.Value do
                                            BeatReached(beat.Key, at)
                                        ActEnded(number - 1, at)
                                        ActBegan(number, at) ] } ]

                      let events, problems = (ArcStep.before calls pages CancellationToken.None).Result
                      Expect.exists events _.IsActDetailed $"act {number} is written: {problems}"
                      check number
                      let last = List.last pages
                      List.truncate at pages @ [ { last with Arced = Some events } ]

                  let pages = [ page ] |> next 2 |> next 3
                  let world = Evolve.ofPages pages
                  let arc = world.Arc.Value
                  Expect.isEmpty (NextLand.strays [] world arc) "nothing waits in another act's land"

                  for beat in StoryArc.beatsOf 3 arc do
                      let place = Expect.wantSome (StoryArc.placeOf arc beat) $"{beat.What} has a place"

                      Expect.equal
                          (World.regionOf place world |> Option.map _.Name)
                          (actOf world 3).Land
                          "in act 3's land"
          }

          test
              "an act's writer writes its turning point too; a need of another land is dropped, and an event there left out" {
              let page = opening bog
              let before = Evolve.ofPages [ page ]
              let held = (StoryArc.turnOf 2 before.Arc.Value).Value

              let ended =
                  { NotebookPromptTests.blank 1 with
                      Events = [ ActEnded(1, 1); ActBegan(2, 1) ] }

              let far = (actOf before 2).Land.Value |> placesIn
              let last = (actOf before 3).Land.Value

              // Every draft of the act has these events.
              let play (whats: string list) =
                  let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]

                  let writer =
                      { fake.Writer with
                          Act =
                              fun count places prompt _ ->
                                  fake.Asked.Enqueue("detail", prompt)

                                  // One alone is an event asked for again: the same words come back.
                                  let whats =
                                      if count = 1 then
                                          [ whats[far |> List.findIndex ((=) places.Head)] ]
                                      else
                                          Expect.equal (List.sort places) (List.sort far) "the places of its own land"
                                          Expect.equal count 4 "three and the turning point"
                                          whats


                                  let beat index what : ArcDraft.PlacedBeat =
                                      { Place = (if count = 1 then places.Head else far[index % far.Length])
                                        What = what
                                        Lead = "a lead"
                                        Needs = [ "Jam Sheds"; "Sluice Green"; "Oriel Vane" ] }

                                  Task.FromResult(
                                      Ok(
                                          { Cast = []
                                            Beats = whats |> List.mapi beat }
                                          : ArcDraft.PlacedDetail
                                      )
                                  ) }

                  let calls: ArcStep.Calls =
                      { Ask = fun _ _ _ -> Task.FromResult false
                        Sure = fun _ _ _ -> Task.FromResult false
                        Writer = writer }

                  let events, problems = (ArcStep.before calls [ page; ended ] CancellationToken.None).Result
                  let world = Evolve.fold (Evolve.ofPages [ page; ended ]) events
                  let drafts = fake.Asked |> Seq.filter (fst >> (=) "detail") |> Seq.length
                  world, StoryArc.beatsOf 2 world.Arc.Value, problems, drafts

              let good = [ for name in far[0..2] -> $"A bell falls at {name}." ]
              let turning = $"At {far[3]} a rider begs for help for {last}."
              let world, beats, problems, drafts = play (good @ [ turning ])
              Expect.isEmpty problems "nothing is wrong"
              Expect.equal drafts 1 "asked once: the last may tell of the next land"
              Expect.hasLength beats 4 "all of them"
              let turn = beats |> List.filter _.Turn

              Expect.equal
                  (turn |> List.map (fun beat -> beat.Key, beat.What))
                  [ held.Key, turning ]
                  "in the planner's place"

              for beat, name in List.zip (beats |> List.sortBy _.Turn) far do
                  let place = Expect.wantSome (StoryArc.placeOf world.Arc.Value beat) beat.What
                  Expect.equal world.Locations[place].Name name "where its writer put it"

              Expect.equal (StoryArc.problems world.Arc.Value) (StoryArc.problems before.Arc.Value) "the arc is whole"

              // Words that name no place : code names it.
              let _, beats, problems, drafts =
                  play (good @ [ $"The bridge groans, and a rider begs for help for {last}." ])

              Expect.isEmpty problems "kept"
              Expect.equal drafts 1 "asked once"
              Expect.stringStarts (beats |> List.find _.Turn).What $"At {far[3]}: The bridge" "at its place"

              // One in the first land, in the redraft too: left out. Told of the next land by another than the last: the same.
              for stray in [ "A fire starts in the Jam Sheds."; $"A fire starts at {last}." ] do
                  let _, beats, problems, drafts = play (stray :: good[1..] @ [ turning ])
                  Expect.equal drafts 2 "asked once more"
                  Expect.hasLength beats 3 "without it"
                  Expect.exists problems _.Contains("left out") "and said"

              // The last one: the one before it turns the act.
              let _, beats, _, _ = play (good @ [ "The Jam Sheds burn." ])
              Expect.stringStarts (beats |> List.find _.Turn).What (good[2].TrimEnd '.') "the act can end"

              // Three of four: too few, so the act is written after the next page.
              let _, beats, _, _ = play (good[..0] @ List.replicate 3 "The Jam Sheds burn.")
              Expect.isTrue (beats |> List.forall _.Turn) "only the planner's idea is there"
          }

          test "an event whose words happen in a land left behind is asked for again, alone and once, then left out" {
              let page = opening bog

              let ended =
                  { NotebookPromptTests.blank 1 with
                      Events = [ ActEnded(1, 1); ActBegan(2, 1) ] }

              let bad = "The old wheel cracks."

              // The act's four events, and what comes when one is asked for again.
              let play (whats: string list) (again: string) =
                  let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]

                  let writer =
                      { fake.Writer with
                          Act =
                              fun count places prompt _ ->
                                  fake.Asked.Enqueue((if count = 1 then "again" else "detail"), prompt)

                                  let beats: ArcDraft.PlacedBeat list =
                                      (if count = 1 then [ again ] else whats)
                                      |> List.mapi (fun index what ->
                                          { Place = places[index]
                                            What = what
                                            Lead = "a lead"
                                            Needs = [] })

                                  Task.FromResult(Ok({ Cast = []; Beats = beats }: ArcDraft.PlacedDetail))
                          // The answer is the first act's land for the old wheel, else this one.
                          Where =
                              fun prompt words _ ->
                                  let first = prompt.IndexOf "ONE: Redwater" >= 0
                                  let isBack = prompt.Contains bad
                                  Task.FromResult(Ok(Map [ (if first = isBack then words[0] else words[1]), 1.0 ])) }

                  let calls: ArcStep.Calls =
                      { Ask = fun _ _ _ -> Task.FromResult false
                        Sure = fun _ _ _ -> Task.FromResult false
                        Writer = writer }

                  let events, problems = (ArcStep.before calls [ page; ended ] CancellationToken.None).Result
                  let world = Evolve.fold (Evolve.ofPages [ page; ended ]) events
                  let again = fake.Asked |> Seq.filter (fst >> (=) "again") |> Seq.map snd |> Seq.toList
                  StoryArc.beatsOf 2 world.Arc.Value, problems, again

              let good = [ "A bell falls."; "A hive sings."; "A cart rolls back." ]
              let beats, problems, again = play (good @ [ "The court rises." ]) "A new bell falls."
              Expect.hasLength beats 4 "all stay"
              Expect.isEmpty problems "nothing is wrong"
              Expect.isEmpty again "and nothing is asked for again"

              let beats, problems, again = play (bad :: good) "A new bell falls."
              Expect.hasLength beats 4 "mended"
              Expect.isEmpty problems "nothing is left out"
              Expect.hasLength again 1 "that one event, once"
              Expect.stringContains again[0] $"Its last draft was: {bad}" "by its words"
              Expect.exists beats _.What.Contains("A new bell falls") "the new words"

              let beats, problems, again = play (bad :: good) bad
              Expect.hasLength again 1 "once"
              Expect.hasLength beats 3 "left out"
              Expect.exists problems _.Contains("left out") "and said"

              // The turning point: the event before it turns the act.
              let beats, _, _ = play (good @ [ bad ]) bad
              Expect.stringContains (beats |> List.find _.Turn).What "A cart rolls back" "the act can end"

              // Length: a turning point may be longer than the others, and no act is lost for one long sentence.
              let ofLength length = "The court rises" + String.replicate (length - 16) "e" + "."

              let beats, problems, _ = play (good @ [ ofLength 290 ]) ""
              Expect.isEmpty problems "a long turning point"
              Expect.stringContains (beats |> List.find _.Turn).What (ofLength 290) "and none of it is cut off"
              let beats, problems, _ = play (ofLength 290 :: good) ""
              Expect.hasLength beats 4 "a smaller event as long is asked for shorter, then kept"
              Expect.isEmpty problems "the act is written"
              let beats, _, _ = play (good @ [ ofLength 900 ]) ""
              Expect.hasLength beats 4 "however long it stays"
          }

          test "no page makes a place with the name of a land, before that land is made or after" {
              let pages, _ = opened bog

              for world in [ Evolve.ofPages [ opening bog ]; Evolve.ofPages pages ] do
                  let make name =
                      Decide.decide
                          (Decide.unchecked (Rng.seeded 1UL))
                          world
                          (CreateLocation
                              { Name = name
                                Description = "Orchards and mist."
                                Visual = "orchards"
                                ConnectTo = Some(Place "here")
                                WayThere = "a path"
                                WayBack = "back"
                                PartyEntersNow = true })

                  for land in "Redwater" :: (world.Arc.Value.Acts |> List.choose _.Land) do
                      Expect.isError (make land) land

                  Expect.isOk (make "The Old Kiln") "any other"
          }

          test "the road is laid when the page that ends the act names the land or its first place" {
              let pages, events = opened bog
              let world = Evolve.ofPages pages
              let act = actOf world 2
              let road = (CastMade.longRoad world (Seq.head (regionOf events).Places)).Value
              let gate = world.Locations[road.Gate].Name

              for words in [ $"\"They took it to {gate},\" the rider said."; $"It came from {act.Land.Value}." ] do
                  let laid = Evolve.fold world (NextLand.wayTold world act words)
                  Expect.isTrue (CastMade.isLaid laid road) words
                  Expect.isEmpty (NextLand.wayTold laid act words) "once"

              Expect.isEmpty (NextLand.wayTold world act "The rider fell without a word.") "not told"
          }

          test "an event is in another act's land by a place there or by the land's name, not by a mention" {
              let pages, _ = opened bog
              let world = Evolve.ofPages pages
              let arc = world.Arc.Value

              let turn =
                  { (StoryArc.turnOf 2 arc).Value with
                      Needs = [] }

              let stray what = NextLand.strayPlace [] world arc arc.Cast { turn with What = what }
              Expect.isSome (stray "The mud rises in Redwater.") "the land"
              Expect.isSome (stray "The mud rises in the Jam Sheds.") "a place of it"
              Expect.isNone (stray $"The mud rises in {(regionOf pages.Head.Arced.Value).Name}.") "its own land"
              Expect.isNone (stray "The woman from Redwater asks for her jam.") "somebody from there"
              let near = world.Locations[Seq.head (regionOf pages.Head.Arced.Value).Places].Name
              Expect.isNone (stray $"The ghost who drowned in the Jam Sheds rises at {near}.") "a mention in passing"
          }

          test "the reviser adds no event without a place once the act's land is made" {
              let pages, _ = opened bog
              let world = Evolve.ofPages pages
              let arc = world.Arc.Value
              let turn = (StoryArc.turnOf 2 arc).Value

              let adding =
                  AddBeat
                      { turn with
                          Key = BeatKey "b99"
                          Turn = false
                          Needs = []
                          What = "The light goes out." }

              Expect.hasLength (NextLand.withoutStrays [] world [ adding ]) 1 "before the act is written"

              let written =
                  { world with
                      Arc =
                          Some
                              { arc with
                                  Acts =
                                      arc.Acts
                                      |> List.map (fun act ->
                                          if act.Number = 2 then { act with Detailed = true } else act) } }

              Expect.isEmpty (NextLand.withoutStrays [] written [ adding ]) "after it"
          }

          test "the reviser puts no event of act 2 or 3 in another act's land" {
              let pages, _ = opened bog
              let world = Evolve.ofPages pages
              let arc = world.Arc.Value
              let turn = (StoryArc.turnOf 2 arc).Value
              let first = (StoryArc.beatsOf 1 arc |> List.find (_.Turn >> not)).Key
              let reword what = RewordBeat(turn.Key, what)
              let near = world.Locations[Seq.head (regionOf (pages.Head.Arced.Value)).Places].Name
              let good = reword $"A bell falls at {near}. The man from the Jam Sheds is there."

              Expect.equal
                  (NextLand.withoutStrays [] world [ reword "The Jam Sheds burn."; good ])
                  [ good ]
                  "one of the two"

              // Act 1's own events have a place in the first land.
              let sheds, more =
                  StoryArc.placedByWords
                      world
                      1
                      arc.Cast
                      { turn with
                          What = "At the Jam Sheds."
                          Needs = [] }

              let world =
                  { world with
                      Arc =
                          Some
                              { arc with
                                  Cast = arc.Cast @ more
                                  Beats =
                                      arc.Beats
                                      |> List.map (fun beat ->
                                          if beat.Key = first then { beat with Needs = sheds.Needs } else beat) } }

              Expect.isEmpty (NextLand.withoutStrays [] world [ MoveBeat(first, 2) ]) "nor by a move to act 2"
          }

          test "the reviser takes the way to the next land out of no turning point of a written act (#592)" {
              let pages, _ = opened bog
              let world = Evolve.ofPages pages
              let arc = world.Arc.Value
              let turn = (StoryArc.turnOf 1 arc).Value
              let land = (actOf world 2).Land.Value

              let written what =
                  { world with
                      Arc =
                          Some
                              { arc with
                                  Beats =
                                      arc.Beats
                                      |> List.map (fun beat ->
                                          if beat.Key = turn.Key then { beat with What = what } else beat) } }

              let silent = RewordBeat(turn.Key, "The bell falls and breaks.")
              let still = RewordBeat(turn.Key, $"The bell breaks. The trouble leads on to {land}.")
              let kept what = NextLand.withoutStrays [] (written what) [ silent; still ]
              Expect.equal (kept $"The bell falls. The trouble leads on to {land}.") [ still ] "the one that keeps it"
              Expect.equal (kept "The bell falls.") [ silent; still ] "none was there to lose"
          }

          test "each land has its own weather, for the day they come (#592)" {
              let _, events = opened bog
              let region = regionOf events
              Expect.equal region.Weather (Some Lands.openings[idOf region].Weather) "act 2's"
              Expect.equal (regionOf (setup bog)).Weather (Some Lands.openings[bog].Weather) "the first"
          }

          test "nobody sees the land before it is told of: not the map, nor the storyteller" {
              let pages, events = opened bog
              let world = Evolve.ofPages pages
              let region = regionOf events
              let chart = Chart.ofPages pages world
              Expect.equal (chart.Regions |> Map.values |> List.ofSeq) [ "Redwater" ] "one map"
              Expect.isEmpty chart.Leaving "no road out"

              let seen = PlayersView.seen pages "" world
              let slice = Slice.playersSlice seen pages

              for place in region.Places do
                  Expect.isFalse (chart.Places |> List.exists (fun shown -> shown.Id = place)) $"{place}"
                  Expect.isTrue (seen.Unknown.Contains place) $"{place}"
                  Expect.isFalse (slice.Contains world.Locations[place].Name) $"{place}"
          }

          test "a won look tells of the long road, once, and lays it both ways and no other way" {
              let pages, world, place, region = waitingThere ()
              let road = (CastMade.longRoad world place.Id).Value

              for asked in [ None; Some world.Characters[world.Party.Head] ] do
                  let events, words = Expect.wantSome (WayClue.tell world pages (looked world) asked) "told"
                  Expect.stringContains words "on foot" "how far"
                  Expect.isFalse (words.Contains place.Name) "not the event's own place"

                  let after = Evolve.fold world events
                  Expect.isTrue (CastMade.isLaid after road) "there"

                  let added =
                      events
                      |> List.choose (function
                          | ExitAdded(from, exit) -> Some(from, exit.To)
                          | _ -> None)

                  Expect.equal added [ road.Near, road.Gate; road.Gate, road.Near ] "and back, and nothing else"


                  let told =
                      pages
                      @ [ { NotebookPromptTests.blank 1 with
                              Narration = words
                              Events = events } ]

                  Expect.isNone (WayClue.tell after told (looked world) asked) "told once"

                  Expect.isSome
                      (WayClue.tell
                          (Evolve.fold world (events |> List.filter (_.IsWayFound >> not)))
                          pages
                          (looked world)
                          asked)
                      "a road that a page only named is still to be told of"

                  let chart = Chart.ofPages told after
                  Expect.equal (chart.Leaving |> List.map snd) [ region.Name ] "the map has the road out"

                  let known = Road.known told after
                  let journey = Expect.wantSome (Road.journey known after road.Gate) "they may set out"
                  Expect.equal journey.Path [ road.Gate ] "along the road"
          }

          test "no page but a journey's own takes them over the road of days, whatever would bring them there" {
              let pages, world, place, region = waitingThere ()
              let road = (CastMade.longRoad world place.Id).Value
              let laid, words = Expect.wantSome (WayClue.tell world pages (looked world) None) "told"

              let pages =
                  pages
                  @ [ { NotebookPromptTests.blank 1 with
                          Narration = words
                          Events = laid @ [ PartyMoved(road.Near, world.Party) ] } ]

              let world = Evolve.ofPages pages
              let hero = world.Party.Head
              let over events ops = PartyMove.overRoad pages world "" [] [] events None ops

              match over [] [ MoveParty road.Gate ] with
              | Some(PartyMove.SetsOut journey) -> Expect.equal journey.Path [ road.Gate ] "the journey"
              | other -> failtest $"{other}"

              // The same place written as a new one beside here (#626).
              let again =
                  CreateLocation
                      { Name = World.placeName world road.Gate
                        Description = "Told again."
                        Visual = "v"
                        ConnectTo = Some(Place "here")
                        WayThere = "on"
                        WayBack = "back"
                        PartyEntersNow = true }

              match over [] [ again ] with
              | Some(PartyMove.SetsOut journey) -> Expect.equal journey.Path [ road.Gate ] "the same journey"
              | other -> failtest $"written as new: {other}"

              // A ritual spends no slot, and the journey's page would lose it all the same.
              let speaks =
                  { Actor = hero
                    Intent = "speaks with the stag about the road"
                    Kind = Cast(SpellId "speak-with-animals", []) }

              match
                  PartyMove.overRoad pages world "" [ speaks ] [] [ TimeAdvanced 10 ] None [ MoveParty road.Gate ]
              with
              | Some(PartyMove.Stays _) -> ()
              | other -> failtest $"{other}"

              // "The weaver waits here. We set out" (#604).
              match over [ WaitSet(CharacterId "weaver", Some place.Id) ] [ MoveParty road.Gate ] with
              | Some(PartyMove.SetsOut _) -> ()
              | other -> failtest $"{other}"

              match over [] [ MoveParty road.Gate; ChangeGold(hero, -5) ] with
              | Some(PartyMove.Stays told) ->
                  Expect.stringContains told "have not set out" "the page keeps what it did"
                  Expect.stringContains told "on foot" "and how far"
              | other -> failtest $"{other}"

              let fallen =
                  pages
                  @ [ { NotebookPromptTests.blank 2 with
                          Events = [ LifeChanged(hero, Down) ] } ]

              let down = Evolve.ofPages fallen

              match PartyMove.overRoad fallen down "" [] [] [] None [ MoveParty road.Gate ] with
              | Some(PartyMove.Stays told) ->
                  Expect.stringContains told $"do not get to {world.Locations[road.Gate].Name}" "barred"
                  Expect.stringContains told down.Characters[hero].Name "and why"
              | other -> failtest $"{other}"

              Expect.isTrue
                  (PartyMove.press fallen down [] [] road.Gate |> Option.exists _.IsKept)
                  "the button is told so too"

              // A foe who told them to turn back (#492).
              let captain =
                  { world.Characters[hero] with
                      Id = CharacterId "captain"
                      Name = "the captain"
                      Kind = NonPlayer
                      StatBlock = Some "guard"
                      Attitude = Hostile }

              let warned =
                  { world with
                      Characters = world.Characters.Add(captain.Id, captain)
                      Notebook.Danger =
                          Some
                              { Foe = captain.Id
                                Stage = DangerStage.Warned (List.last pages).Number } }

              let leaves kind =
                  let act: PlannedAction =
                      { Actor = hero
                        Intent = "turns back"
                        Kind = NoRoll kind }

                  match PartyMove.overRoad pages warned "" [ act ] [] [] None [ MoveParty road.Gate ] with
                  | Some(PartyMove.Stays told) -> told
                  | other -> failtest $"{other}"

              Expect.stringContains (leaves "walks") "must be answered first" "unanswered, it bars the way"
              Expect.stringContains (leaves Dangers.ObeyedReason) "have not set out" "doing as told is no bar"

              let givingWay =
                  { warned with
                      Notebook.Danger =
                          Some
                              { Foe = captain.Id
                                Stage = DangerStage.GivingWay (List.last pages).Number } }

              Expect.isTrue
                  (match PartyMove.overRoad pages givingWay "" [] [] [] None [ MoveParty road.Gate ] with
                   | Some(PartyMove.SetsOut _) -> true
                   | _ -> false)
                  "one who gave way before holds nobody"

              for words, isThere in
                  [ $"We go to {region.Name}.", true
                    $"{world.Characters[hero].Name} heads back to {region.Name} at once.", true
                    $"We walk to {region.Name} and look for the owner.", false
                    $"We won't go to {region.Name} yet.", false
                    $"We don't go to {region.Name}.", false
                    $"Before we go to {region.Name}, we buy rope.", false
                    $"We promise that we will go to {region.Name} after the storm.", false
                    $"We go to {world.Locations[road.Gate].Name}.", true
                    $"we go to {region.Name.ToLowerInvariant()}", true
                    $"We go to {world.Locations[road.Near].Name}.", false
                    $"We go to the {region.Name} messenger.", false
                    $"We go to {region.Name} Hall.", false
                    $"We ask how to go to {region.Name}.", false
                    $"Should we go to {region.Name}?", false
                    $"\"Go to {region.Name},\" Mira tells the boy.", false
                    $"We talk of {region.Name}.", false ] do
                  Expect.equal (PartyMove.setOutFor world words) (if isThere then Some road.Gate else None) words

              for next in world.Locations[road.Near].Exits |> List.filter (fun exit -> exit.To <> road.Gate) do
                  Expect.isNone (over [] [ MoveParty next.To ]) "a place near by is as before"

              Expect.stringContains
                  (Slice.stateSlice world pages)
                  $"in {region.Name}"
                  "the land's name leads to its first place"
          }

          test "while the act is in another land, nothing of it is here but the road" {
              let pages, events = opened bog
              let made = Evolve.ofPages pages
              let arc = made.Arc.Value

              let acts =
                  arc.Acts
                  |> List.map (fun act ->
                      match act.Number with
                      | 1 -> { act with Ended = Some 0 }
                      | 2 -> { act with Began = Some 0 }
                      | _ -> act)

              let away =
                  { made with
                      Arc = Some { arc with Acts = acts } }

              let there =
                  { away with
                      PartyLocation = Seq.head (regionOf events).Places }

              Expect.isFalse (World.isAbroad made) "act 1 is at home"
              Expect.isTrue (World.isAbroad away) "act 2 is not"
              Expect.isFalse (World.isAbroad there) "until they are there"

              let leads = arc.Beats |> List.map _.Lead |> Set.ofList
              Expect.equal (World.parked away) leads "its secrets wait"
              let ofFirst = StoryArc.beatsOf 1 arc |> List.map _.Lead |> Set.ofList
              Expect.equal (World.parked there) ofFirst "and no longer, but for those of the act that is over"
              Expect.equal (StoryArc.feed away false away.Notebook) away.Notebook "no sign of it begins"
              Expect.isEmpty (ArcPrompts.noteLines away 1) "nor is any in the note"
          }

          test "a person says it, by the names of the road's two ends" {
              let road = "the long road from the Pressing Yard to Dry Field"

              for pick in 0..5 do
                  let words = WayClue.farSentence (Some "The Gutter-Rat") road "three days on foot" pick
                  Expect.stringContains words road "the road"
                  Expect.isFalse (words.Contains "said the" || words.Contains ". the") words
                  Expect.isTrue (Char.IsUpper words[0] || words[0] = '"') words
          }

          test "whoever the act adds for an event there is made there, and its new places by the road's end" {
              let _, world, place, region = waitingThere ()
              let gate = (CastMade.longRoad world place.Id).Value.Gate

              let entry key kind name =
                  { Key = CastKey key
                    Kind = kind
                    Name = name
                    Pronouns = None
                    Role = "somebody"
                    Wants = None
                    Safe = true
                    Hub = None
                    Bound = None }

              let person = entry "far-one" CastPerson "Wenna Tallow"
              let extra = entry "far-two" CastPerson "Idle Tom"
              let hall = entry "far-hall" CastPlace "Tallow Hall"
              let added = [ person; extra; hall ]
              let arc = world.Arc.Value
              let beat = { arc.Beats.Head with Act = 2 }

              let world =
                  { world with
                      Arc =
                          Some
                              { arc with
                                  Cast = arc.Cast @ added
                                  Beats =
                                      [ { beat with
                                            Needs = beat.Needs @ [ person.Key ] }
                                        { beat with
                                            Key = BeatKey "b9"
                                            Needs = [ hall.Key ] } ] } }

              let after = Evolve.fold world (NextLand.peopled world 3 (actOf world 2))
              let named name = after.Characters.Values |> Seq.tryFind (fun who -> who.Name = name)
              Expect.equal ((named "Wenna Tallow") |> Option.map _.Location) (Some place.Id) "at the event's place"
              Expect.isNone (named "Idle Tom") "no event needs them"

              let hall = after.Locations.Values |> Seq.find (fun place -> place.Name = "Tallow Hall")
              Expect.isTrue (after.Locations[gate].Exits |> List.exists (fun exit -> exit.To = hall.Id)) "by the gate"
              Expect.equal (World.regionOf hall.Id after |> Option.map _.Name) (Some region.Name) "on that map"
              Expect.equal after.PartyLocation world.PartyLocation "nobody is moved"
          }

          test "an event does not wait for somebody on another map" {
              let pages, world, place, _ = waitingThere ()
              let who = world.Characters.Values |> Seq.find (fun one -> one.Kind = PlayerCharacter)

              let friend =
                  { who with
                      Id = CharacterId "friend"
                      Name = "Wenna Tallow"
                      Kind = NonPlayer
                      Location = place.Id }

              let arc = world.Arc.Value

              let entry =
                  { arc.Cast.Head with
                      Key = CastKey "friend"
                      Kind = CastPerson
                      Name = friend.Name
                      Bound = Some(Character friend.Id, 0) }

              let beat =
                  { arc.Beats.Head with
                      Needs = [ entry.Key ] }

              let world =
                  { world with
                      Characters = world.Characters.Add(friend.Id, friend)
                      Arc =
                          Some
                              { arc with
                                  Cast = arc.Cast @ [ entry ]
                                  Beats = [ beat ] } }

              let named =
                  pages
                  @ [ { NotebookPromptTests.blank 1 with
                          Narration = "Wenna Tallow waves." } ]

              Expect.isEmpty (StoryArc.awaited world named beat) "days away"

              let near = world.Locations[world.PartyLocation].Exits |> List.head

              let here =
                  { world with
                      Characters = world.Characters.Add(friend.Id, { friend with Location = near.To }) }

              Expect.hasLength (StoryArc.awaited here named beat) 1 "next door"
          }

          test "act 2's step makes the land, then writes the act" {
              let page = opening bog

              let ended =
                  { NotebookPromptTests.blank 1 with
                      Events = [ ActEnded(1, 1); ActBegan(2, 1) ] }

              let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]

              let calls: ArcStep.Calls =
                  { Ask = fun _ _ _ -> Task.FromResult false
                    Sure = fun _ _ _ -> Task.FromResult false
                    Writer = fake.Writer }

              let events, _ = (ArcStep.before calls [ page; ended ] CancellationToken.None).Result
              let index is = events |> List.findIndex is
              Expect.isLessThan (index _.IsRegionOpened) (index _.IsActDetailed) "the land first"

              let _, prompt = fake.Asked |> Seq.find (fst >> (=) "detail")
              Expect.stringContains prompt $"WHERE IT HAPPENS: {(regionOf events).Name}, " "the writer is told"
          }

          test
              "the whole step with a land: the reviser is asked, nothing is made twice, and a failed act is tried again" {
              let page = opening bog

              let ended =
                  { NotebookPromptTests.blank 1 with
                      Events = [ ActEnded(1, 1); ActBegan(2, 1) ] }

              let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]

              let teller: ArcDraft.Cast =
                  { Name = "Wenna Tallow"
                    Pronouns = None
                    Kind = ArcDraft.Person
                    Role = "where it happens"
                    Wants = ""
                    Safety = ArcDraft.Dangerous
                    Hub = ArcDraft.NotHub }

              let there =
                  { fake.Writer with
                      Act =
                          fun nodes places prompt ct ->
                              task {
                                  let! drafted = fake.Writer.Act nodes places prompt ct

                                  return
                                      drafted
                                      |> Result.map (fun (act: ArcDraft.PlacedDetail) ->
                                          { act with
                                              Cast = [ teller ]
                                              Beats =
                                                  act.Beats
                                                  |> List.map (fun beat -> { beat with Needs = [ teller.Name ] }) })
                              } }

              let step writer pages =
                  (PlotStep.plotStep
                      (ArcStepTests.plotter (fun _ -> false) { fake with Writer = writer })
                      pages
                      CancellationToken.None)
                      .Result

              let pages = [ page; ended ]
              let events = (step there pages).Arc
              let after = Evolve.fold (Evolve.ofPages pages) events
              let tellers = after.Characters.Values |> Seq.filter (fun who -> who.Name = teller.Name) |> Seq.toList
              Expect.hasLength tellers 1 "made once"

              Expect.equal
                  (World.regionOf tellers.Head.Location after |> Option.map _.Name)
                  (Some (regionOf events).Name)
                  "there"

              Expect.isTrue (fake.Asked |> Seq.exists (fst >> (=) "revise")) "the reviser is asked"

              let failing =
                  { fake.Writer with
                      Act = fun _ _ _ _ -> Task.FromResult(Error "no answer") }

              let failed = (step failing pages).Arc
              Expect.equal (failed |> List.filter _.IsRegionOpened |> List.length) 1 "the land is made"
              Expect.isFalse (failed |> List.exists _.IsActDetailed) "the act is not"

              let later = [ page; { ended with Arced = Some failed }; NotebookPromptTests.blank 2 ]

              let events = (step there later).Arc
              Expect.isFalse (events |> List.exists _.IsRegionOpened) "the same land"
              Expect.isTrue (events |> List.exists _.IsActDetailed) "and now the act"
          } ]
