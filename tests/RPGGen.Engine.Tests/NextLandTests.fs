/// A land for the next act (#365, NextLand): which one, what is made of it, who may see it, and how it is told of.
module RPGGen.Engine.Tests.NextLandTests

open System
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
    let events = NextLand.opened [ page ] world (actOf world 2)

    [ { page with
          Arced = Some((page.Arced |> Option.defaultValue []) @ events) } ],
    events

let private regionOf (events: Event list) =
    events
    |> List.pick (function
        | RegionOpened region -> Some region
        | _ -> None)

let private idOf (region: Region) = maps |> List.find (snd >> (=) region.Name) |> fst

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
                      let lands = NextLand.drawn world world.PartyLocation
                      Expect.equal (NextLand.drawn world world.PartyLocation) lands "the same again"
                      Expect.equal (List.distinct (name :: lands)).Length 3 "three lands"

                      for one, other in List.pairwise (name :: lands) do
                          let idOf name = maps |> List.find (snd >> (=) name) |> fst
                          Expect.contains (beside (idOf one)) (idOf other) "beside"

                  let acts = (Evolve.ofPages [ opening id ]).Arc.Value.Acts |> List.map _.Land
                  Expect.equal acts (None :: (NextLand.drawn world world.PartyLocation |> List.map Some)) "in the plan"

              let draws =
                  let world = Evolve.fold Evolve.empty (setup bog)

                  [ for trouble in "abcdefgh" ->
                        NextLand.drawn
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
                  Expect.isEmpty (NextLand.opened pages world (actOf world 2)) "made once"

                  let before = Evolve.ofPages [ opening id ]
                  Expect.equal (Invariants.check before world) (Invariants.check before before) "nothing is broken"
          }

          test "no land for a story of another world, nor for a sequel or a campaign file, whose plans hold none" {
              let page = opening bog
              let world = Evolve.ofPages [ page ]
              Expect.isEmpty (NextLand.drawn { world with Regions = [] } world.PartyLocation) "no land of ours"
              Expect.isEmpty (NextLand.opened [ page ] world { actOf world 2 with Land = None }) "none in the plan"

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
                      let made = NextLand.opened pages world (actOf world 3)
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

          test "the plan's request says where each act happens, and only in a story with lands" {
              let world = Evolve.fold Evolve.empty (setup bog)
              let lands = NextLand.drawn world world.PartyLocation
              let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]
              (ArcStep.draft fake.Writer world [] world.PartyLocation 0 CancellationToken.None).Wait()
              let _, prompt = fake.Asked |> Seq.find (fst >> (=) "spine")

              for land in lands do
                  Expect.stringContains prompt $"in {land}, " "by name"

                  for place in (Lands.openings[maps |> List.find (snd >> (=) land) |> fst]).Nearby do
                      Expect.stringContains prompt $"- {place.Name}: {place.Description}" "its places"

              Expect.equal (ArcPrompts.landsNote "" []) "" "nothing without lands"
          }

          test "act 1's events are never put in a later act's land" {
              let world = Evolve.fold Evolve.empty (setup bog)
              let land = NextLand.drawn world world.PartyLocation |> List.head
              let far = (Lands.openings[maps |> List.find (snd >> (=) land) |> fst]).Nearby.Head.Name
              let turn = ArcStepTests.spine.Acts[1]

              let place: ArcDraft.Cast =
                  { Name = far
                    Pronouns = None
                    Kind = ArcDraft.Place
                    Role = "where act two turns"
                    Wants = ""
                    Safety = ArcDraft.Dangerous
                    Hub = ArcDraft.NotHub }

              let spine =
                  { ArcStepTests.spine with
                      Cast = ArcStepTests.spine.Cast @ [ place ]
                      Acts =
                          [ ArcStepTests.spine.Acts[0]
                            { turn with
                                TurningPoint =
                                    { turn.TurningPoint with
                                        Needs = [ far; "Salt Ledger" ] } }
                            ArcStepTests.spine.Acts[2] ] }

              let fake = ArcStepTests.fakeWriter [ spine ]

              let writer =
                  { fake.Writer with
                      Detail =
                          fun nodes prompt ct ->
                              task {
                                  let! drafted = fake.Writer.Detail nodes prompt ct

                                  return
                                      drafted
                                      |> Result.map (fun (act: ArcDraft.Detail) ->
                                          { act with
                                              Beats = act.Beats |> List.map (fun beat -> { beat with Needs = [ far ] }) })
                              } }

              let drafted, _ =
                  (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None).Result
                  |> Result.defaultWith failwith

              let page =
                  { NotebookPromptTests.blank 0 with
                      Events = setup bog @ drafted }

              let before = Evolve.ofPages [ page ]
              let arc = before.Arc.Value
              let key = (arc.Cast |> List.find (fun entry -> entry.Name = far)).Key

              for beat in StoryArc.beatsOf 1 arc do
                  Expect.isFalse (List.contains key beat.Needs) $"{beat.Key}"

              // Act 2's turning point is there: bound to the land's own place, and the thing it needs lies there.
              let after = Evolve.fold before (NextLand.opened [ page ] before (actOf before 2))
              let after = Evolve.fold after (NextLand.peopled after 1 (actOf after 2))
              let turn = (StoryArc.turnOf 2 after.Arc.Value).Value
              let place = Expect.wantSome (StoryArc.placeOf after.Arc.Value turn) "it has a place"
              Expect.equal after.Locations[place].Name far "that one"
              Expect.equal (World.regionOf place after |> Option.map _.Name) (Some land) "in act 2's land"
              let ledger = after.Items.Values |> Seq.find (fun item -> item.Name = "Salt Ledger")
              Expect.equal ledger.Holder (InLocation place) "with what it needs"
          }

          test
              "an event with no place is put where its words name one of the land's, else at its first; a land is no place" {
              let pages, events = opened bog
              let world = Evolve.ofPages pages
              let region = regionOf events
              let act = actOf world 2
              let arc = world.Arc.Value
              let names = region.Places |> Seq.map (fun id -> world.Locations[id].Name) |> List.ofSeq
              let first = Lands.openings[idOf region].StartName
              let near = names |> List.find ((<>) first)
              let beat = arc.Beats.Head

              let put what =
                  let beat, added = NextLand.placed world 3 act arc.Cast { beat with What = what; Needs = [] }
                  Expect.equal beat.What what "its words stay"
                  StoryArc.placeNeed (arc.Cast @ added) beat |> Option.map _.Name

              Expect.equal (put $"A bell rings from the direction of {near}.") (Some near) "named in passing"
              Expect.equal (put "The light goes out.") (Some first) "named nowhere"
              Expect.isNone (put "A flood runs toward the Jam Sheds.") "a place of the first land"

              let entry name =
                  { arc.Cast.Head with
                      Kind = CastPlace
                      Name = name }

              Expect.isTrue (NextLand.isNoPlace world arc 2 (entry region.Name)) "the land by its name"
              Expect.isTrue (NextLand.isNoPlace world arc 1 (entry "Redwater")) "the first one too"
              Expect.isFalse (NextLand.isNoPlace world arc 2 (entry near)) "a place of it"
              Expect.isTrue (NextLand.isNoPlace world arc 1 (entry near)) "but not for act 1"
          }

          test
              "an event that a draft puts in another act's land is asked for once more, then left out; the act turns all the same" {
              let page = opening bog
              let before = Evolve.ofPages [ page ]

              let far =
                  NextLand.planned before before.PartyLocation (before.Arc.Value.Acts |> List.choose _.Land)
                  |> List.head

              let near = far.Places |> List.map fst |> List.last

              let ended =
                  { NotebookPromptTests.blank 1 with
                      Events = [ ActEnded(1, 1); ActBegan(2, 1) ] }

              // The first draft of the act has the events of `first`, the first of them with Gorm; asked again, each is `second`.
              let play (first: string list) (second: string) =
                  let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]
                  let asked = ref 0

                  let writer =
                      { fake.Writer with
                          Detail =
                              fun nodes _ _ ->
                                  let beat what : ArcDraft.NodeBeat =
                                      { What = what
                                        Lead = "a lead"
                                        Needs = [] }

                                  if nodes = 1 then
                                      asked.Value <- asked.Value + 1
                                      Task.FromResult(Ok({ Cast = []; Beats = [ beat second ] }: ArcDraft.Detail))
                                  else
                                      Task.FromResult(
                                          Ok(
                                              { Cast = [ ArcStepTests.castDraft "Gorm" ArcDraft.Person "a miller" ]
                                                Beats =
                                                  first
                                                  |> List.map beat
                                                  |> List.mapi (fun index drafted ->
                                                      if index = 0 then
                                                          { drafted with Needs = [ "Gorm" ] }
                                                      else
                                                          drafted) }
                                              : ArcDraft.Detail
                                          )
                                      ) }

                  let calls: ArcStep.Calls =
                      { Ask = fun _ _ _ -> Task.FromResult false
                        Sure = fun _ _ _ -> Task.FromResult false
                        Writer = writer }

                  let events, problems = (ArcStep.before calls [ page; ended ] CancellationToken.None).Result
                  let world = Evolve.fold (Evolve.ofPages [ page; ended ]) events
                  let arc = world.Arc.Value
                  Expect.isEmpty (NextLand.strays world arc) "nothing waits in another act's land"

                  let waiting = StoryArc.beatsOf 2 arc |> List.filter StoryArc.waiting

                  for beat in (if (actOf world 2).Detailed then waiting else []) do
                      let place = Expect.wantSome (StoryArc.placeOf arc beat) $"{beat.What} has a place"
                      Expect.equal (World.regionOf place world |> Option.map _.Name) (Some far.Name) beat.What

                  if (actOf world 2).Detailed then
                      Expect.isTrue (waiting |> List.exists _.Turn) "the act can end"
                      Expect.isTrue (waiting |> List.exists (_.Turn >> not)) "and has a way to it"

                      let before = StoryArc.problems (Evolve.ofPages [ page; ended ]).Arc.Value
                      Expect.isEmpty (StoryArc.problems arc |> List.except before) "the arc is whole"

                  asked.Value, waiting, problems

              let fire = "A fire starts in the Jam Sheds."
              let bell = $"A bell falls at {near}."
              let one = [ fire; $"The man from the Jam Sheds waits at {near}."; bell ]

              // The turning point of the fake plan names no place, so it is asked for too.
              let asked, waiting, _ = play one $"A fire starts at {near}."
              Expect.equal asked 2 "two were amiss: one that only mentions the Jam Sheds is not"
              Expect.hasLength waiting 4 "all of them are there"

              // Out of its land again: `twice` is about the shape of an answer and not its place, so it is asked once.
              let asked, waiting, problems = play one "The Jam Sheds burn again."
              Expect.equal asked 2 "once each"
              Expect.isFalse (waiting |> List.exists _.What.Contains("fire starts")) "left out"
              Expect.isTrue (problems |> List.exists _.Contains("left out")) "and said"

              // Two are left out, and Gorm with the first of them.
              let _, waiting, _ = play [ fire; fire; bell ] "The Jam Sheds burn again."
              Expect.isTrue (waiting |> List.exists _.What.Contains("bell")) "the one that is there"

              // Three: too few are left, so the act is written again later.
              let _, waiting, problems = play [ fire; fire; fire ] "The Jam Sheds burn again."
              Expect.isTrue (problems |> List.exists _.Contains("too few")) "said"
              Expect.isTrue (waiting |> List.forall _.Turn) "nothing of it is kept"
          }

          test "an event is in another act's land by a place there or by the land's name, not by a mention" {
              let pages, _ = opened bog
              let world = Evolve.ofPages pages
              let arc = world.Arc.Value

              let turn =
                  { (StoryArc.turnOf 2 arc).Value with
                      Needs = [] }

              let stray what = NextLand.strayPlace world arc arc.Cast { turn with What = what }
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

              Expect.hasLength (NextLand.withoutStrays world [ adding ]) 1 "before the act is written"

              let written =
                  { world with
                      Arc =
                          Some
                              { arc with
                                  Acts =
                                      arc.Acts
                                      |> List.map (fun act ->
                                          if act.Number = 2 then { act with Detailed = true } else act) } }

              Expect.isEmpty (NextLand.withoutStrays written [ adding ]) "after it"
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
                  (NextLand.withoutStrays world [ reword "The Jam Sheds burn."; good ])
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

              Expect.isEmpty (NextLand.withoutStrays world [ MoveBeat(first, 2) ]) "nor by a move to act 2"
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
                  Expect.isNone (WayClue.tell after pages (looked world) asked) "told once"

                  let told =
                      pages
                      @ [ { NotebookPromptTests.blank 1 with
                              Narration = words
                              Events = events } ]

                  let chart = Chart.ofPages told after
                  Expect.equal (chart.Leaving |> List.map snd) [ region.Name ] "the map has the road out"

                  let known = Road.known told after
                  let journey = Expect.wantSome (Road.journey known after road.Gate) "they may set out"
                  Expect.equal journey.Path [ road.Gate ] "along the road"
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
              Expect.stringContains prompt $"act 2 happens in {(regionOf events).Name}" "the writer is told"
          }

          test
              "the whole step with a land: the reviser is asked, nothing is made twice, and a failed act is tried again" {
              let page = opening bog

              let ended =
                  { NotebookPromptTests.blank 1 with
                      Events = [ ActEnded(1, 1); ActBegan(2, 1) ] }

              let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]

              let hall: ArcDraft.Cast =
                  { Name = "Tallow Hall"
                    Pronouns = None
                    Kind = ArcDraft.Place
                    Role = "where it happens"
                    Wants = ""
                    Safety = ArcDraft.Dangerous
                    Hub = ArcDraft.NotHub }

              let there =
                  { fake.Writer with
                      Detail =
                          fun nodes prompt ct ->
                              task {
                                  let! drafted = fake.Writer.Detail nodes prompt ct

                                  return
                                      drafted
                                      |> Result.map (fun (act: ArcDraft.Detail) ->
                                          { act with
                                              Cast = [ hall ]
                                              Beats =
                                                  act.Beats
                                                  |> List.map (fun beat -> { beat with Needs = [ hall.Name ] }) })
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
              let halls = after.Locations.Values |> Seq.filter (fun place -> place.Name = hall.Name) |> Seq.toList
              Expect.hasLength halls 1 "made once"

              Expect.equal
                  (World.regionOf halls.Head.Id after |> Option.map _.Name)
                  (Some (regionOf events).Name)
                  "there"

              Expect.isTrue (fake.Asked |> Seq.exists (fst >> (=) "revise")) "the reviser is asked"

              let failing =
                  { fake.Writer with
                      Detail = fun _ _ _ -> Task.FromResult(Error "no answer") }

              let failed = (step failing pages).Arc
              Expect.equal (failed |> List.filter _.IsRegionOpened |> List.length) 1 "the land is made"
              Expect.isFalse (failed |> List.exists _.IsActDetailed) "the act is not"

              let later = [ page; { ended with Arced = Some failed }; NotebookPromptTests.blank 2 ]

              let events = (step there later).Arc
              Expect.isFalse (events |> List.exists _.IsRegionOpened) "the same land"
              Expect.isTrue (events |> List.exists _.IsActDetailed) "and now the act"
          } ]
