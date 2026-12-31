/// Side quests in Core (#227, #272, docs/design/side-quests-in-play.md), on the fixture story (Mira and Bram at Cliff Foot, Old Tam and a
/// wolf with them, Ledge Cave above) and a hand-written job: Old Tam's nephew is held in the salt mill.
module RPGGen.Core.Tests.SideQuestTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private here = LocationId "cliff-foot"
let private cave = LocationId "ledge-cave"
let private tam = CharacterId "old-tam"
let private wolf = world.Characters.Values |> Seq.find (fun who -> who.Name = "Wolf") |> _.Id

// ---------- A small main arc ----------

let private front name : Front =
    { Name = name
      Owner = None
      Wants = "to sell the bell"
      Steps = [ "one"; "two"; "three" ] }

let private mainBeat key turn needs : Beat =
    { Key = BeatKey key
      Act = 1
      What = $"what {key} is"
      Lead = $"lead {key}"
      Turn = turn
      Needs = needs
      Routes = []
      Opened = None
      Pushed = None
      Reached = None
      Lost = None
      Waits = None }

let private castEntry key kind name bound : CastEntry =
    { Key = CastKey key
      Pronouns = None
      Kind = kind
      Name = name
      Role = "a part"
      Wants = None
      Bound = bound
      Safe = false
      Hub = None }

/// Two acts. Act 1's opened beat needs the party's place, so its line is due from the start; its turning point needs
/// Netta Crane, who is not in the world.
let private arc: Arc =
    { Throughline = "The bell is gone."
      Ending = "Will it ring again?"
      Opening =
        { Place = CastKey "k1"
          Situation = "The shrine is empty."
          Present = [] }
      Acts =
        [ { Number = 1
            Question = "Who took it?"
            Front = front "Oriel's shipment"
            Began = Some 0
            Ended = None
            Detailed = true
            Before = None
            Land = None }
          { Number = 2
            Question = "Who buys it?"
            Front = front "The sale"
            Began = None
            Ended = None
            Detailed = true
            Before = None
            Land = None } ]
      Beats =
        [ mainBeat "a1" true [ CastKey "k2" ]
          { mainBeat "a2" false [ CastKey "k1" ] with
              Opened = Some 0 } ]
      Cast =
        [ castEntry "k1" CastPlace "Cliff Foot" (Some(Location here, 0))
          castEntry "k2" CastPerson "Netta Crane" None ]
      Closed = None
      Truth = None }

let private page number events : Page =
    { Number = number
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = ""
      Summary = ""
      Narration = $"page {number}"
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private quiet first last = [ for number in first..last -> page number [] ]

// ---------- The job ----------

let private beat what needs : SideDraft.Beat =
    { What = what
      Lead = $"the way to: {what}"
      Needs = needs
      Routes =
        [ { Text = $"a rumour of: {what}"
            Via = "anywhere" }
          { Text = $"Tam's word on: {what}"
            Via = "Old Tam" }
          { Text = $"marks at the mill of: {what}"
            Via = "Salt Mill" } ] }

let private draft: SideDraft.Quest =
    { Shape = Rescue
      Cast =
        [ { Name = "Salt Mill"
            Pronouns = None
            Kind = ArcDraft.Place
            Role = "a mill on the marsh"
            Wants = ""
            Safety = ArcDraft.Dangerous
            Hub = ArcDraft.NotHub }
          { Name = "Pell"
            Pronouns = None
            Kind = ArcDraft.Person
            Role = "Tam's nephew"
            Wants = "to go home"
            Safety = ArcDraft.Safe
            Hub = ArcDraft.NotHub }
          { Name = "Extra"
            Pronouns = None
            Kind = ArcDraft.Person
            Role = "nobody needs them"
            Wants = ""
            Safety = ArcDraft.Safe
            Hub = ArcDraft.NotHub } ]
      Who = "Old Tam"
      Loses = "his only kin"
      Obstacle = beat "The mill's dogs are loose in the yard." [ "Salt Mill" ]
      Setback = beat "The mill floor gives way." [ "Salt Mill" ]
      Climax = beat "Pell is tied beside the grinding stone." [ "Salt Mill"; "Pell" ]
      HandIn = "Old Tam"
      Reward =
        { What = "Tam gives up his boat's silver."
          Needs = [] } }

let internal opened = Evolve.fold world [ ArcDrafted arc; HubJudged(here, true) ]

let private hooks: Hook list =
    [ { Key = HookKey "h1"
        Title = "The Salt Mill"
        Goal = "Bring Pell home from the salt mill."
        Holder = ContactPerson(CharacterId "old-tam")
        Pay = Fair
        Taken = None
        Place = None } ]

let private hook = hooks.Head

let private started title : Event =
    QuestStarted
        { Id = QuestId "the-salt-mill"
          Title = title
          Goal = hook.Goal
          Notes = []
          Status = Active }

let private taking = [ started hook.Title; HookTaken(hook.Key, QuestId "the-salt-mill", 2) ]

/// The story up to the page the job was taken on, with more events before it, in a safe place.
let private takenPages (before: Event list) =
    [ page 0 (setupEvents @ [ ArcDrafted arc; PlaceJudged(here, true) ])
      page 1 (HooksSeeded(here, 1, hooks) :: before)
      page 2 taking ]

let private sideOf (before: Event list) (draft: SideDraft.Quest) =
    SideQuests.ofQuest
        (takenPages before)
        { hook with
            Taken = Some(QuestId "the-salt-mill", 2) }
        draft

let private withHandIn = Expect.wantOk (sideOf [] draft) "the draft passes"

let private noHandIn =
    Expect.wantOk (sideOf [] { draft with HandIn = StoryArc.nobody }) "passes with no hand-in"

/// The story up to the draft after page 2, in an unsafe place unless `safe`.
let private story safe (side: SideQuest) =
    [ page 0 (setupEvents @ [ ArcDrafted arc; PlaceJudged(here, safe) ])
      page 1 [ HooksSeeded(here, 1, hooks) ]
      page 2 (taking @ SideQuests.drafted side 2) ]

let private worldOf (pages: Page list) = Evolve.ofPages pages
let private sideIn (world: World) = world.Sides.Head

/// `side` with one cast entry already bound.
let private binding name entity (side: SideQuest) =
    { side with
        Cast =
            side.Cast
            |> List.map (fun entry -> if entry.Name = name then { entry with Bound = Some(entity, 2) } else entry) }

let private obstacle (side: SideQuest) = side.Beats[0]
let private setback (side: SideQuest) = side.Beats[1]
let private climax (side: SideQuest) = side.Beats[2]
let private reward (side: SideQuest) = side.Beats[3]

/// `side` with other needs for these beats, by place.
let private needing (changes: (int * CastKey list) list) (side: SideQuest) =
    { side with
        Beats =
            side.Beats
            |> List.mapi (fun index beat ->
                match changes |> List.tryFind (fst >> (=) index) with
                | Some(_, needs) -> { beat with Needs = needs }
                | None -> beat) }

/// The page of side beats that happened, as the plot step records it.
let private happened (side: SideQuest) number beats =
    { page number [] with
        Arced = Some(beats |> List.collect (SideQuests.reached side number)) }

let private job side = [ obstacle side; setback side; climax side ]

/// What code does after the last page.
let private settle (pages: Page list) = SideQuests.after (worldOf pages) (List.last pages).Number

/// The served story's line on the next page.
let private line (world: World) = StoryArc.nextTurn world |> Option.map (_.Key >> StoryArc.beatKey)

let private hookTests =
    testList
        "hooks"
        [ test "who has a job may join the party before it says yes (story-read.md)" {
              let joined =
                  { opened.Characters[tam] with
                      Kind = PlayerCharacter }

              let seeded = Evolve.fold opened [ HooksSeeded(here, 1, hooks) ]
              let withTam = Evolve.fold seeded [ CompanionJoined joined ]
              let known world = SideQuests.known world 5 |> List.map _.Key
              Expect.equal (known seeded) [ hook.Key ] "on offer"
              Expect.equal (known withTam) [ hook.Key ] "still"

              let away =
                  { withTam with
                      Characters = withTam.Characters |> Map.map (fun _ who -> { who with Location = cave })
                      PartyLocation = cave }

              Expect.equal (known away) [ hook.Key ] "wherever they go"

              let taken = Evolve.fold away (SideQuests.take away 5 (SideQuests.known away 5).Head)

              Expect.isTrue (taken.Hooks |> List.exists (World.isOpenJob taken)) "and the party may take it"
              Expect.isEmpty (known (Evolve.fold withTam [ LifeChanged(tam, Dead) ])) "not from the dead"

              // Nor does it take the place of one that is only there.
              let elder = CharacterId "elder"

              let crowded =
                  { away with
                      Characters =
                          away.Characters.Add(
                              elder,
                              { away.Characters[tam] with
                                  Id = elder
                                  Kind = NonPlayer }
                          )
                      Hooks =
                          away.Hooks
                          @ [ for number in 1 .. SideQuests.maxOffered ->
                                  { hook with
                                      Key = HookKey $"town-{number}"
                                      Holder = ContactPerson elder } ] }

              Expect.equal
                  (known crowded |> List.map (fun (HookKey key) -> key))
                  [ for number in 1 .. SideQuests.maxOffered -> $"town-{number}" ]
                  "the town's own come first"

              // It keeps no other town from having jobs of its own.
              Expect.isFalse (SideQuests.toSeed seeded 5) "one waits in this town"
              Expect.isTrue (SideQuests.toSeed (Evolve.fold away [ HubJudged(cave, true) ]) 5) "none in the next"
          }

          test "a job told by somebody left behind may still be agreed to, by its words" {
              let place =
                  { At = cave
                    Why = "It leaks."
                    Done = "the roof is whole"
                    Wants = []
                    Really = "It never leaked."
                    Against = tam
                    Stood = false
                    Doubted = false
                    Told = true
                    Thing = None
                    Carried = None
                    Fetch = None
                    Shown = "A dry floor."
                    InView = false }

              let told = { hook with Place = Some place }
              let seeded hook = Evolve.fold opened [ HooksSeeded(here, 1, [ hook ]) ]

              let left hook =
                  { seeded hook with
                      PartyLocation = cave }

              let answered world input = JobOffer.answeredAway world 5 input |> List.map _.Key
              let name = opened.Characters[tam].Name

              Expect.isEmpty (SideQuests.known (left told) 5) "its asker is not here"
              Expect.equal (answered (left told) $"Agreed, {name}, we will do it.") [ hook.Key ] "said to them by name"
              Expect.equal (answered (left told) hook.Goal) [ hook.Key ] "or done without a word"
              Expect.isEmpty (answered (left told) "We look round the cave.") "other words are not asked about"
              Expect.isEmpty (answered (seeded told) $"Agreed, {name}.") "here, it is among the known"

              let untold =
                  { told with
                      Place = Some { place with Told = false } }

              Expect.isEmpty (answered (left untold) hook.Goal) "nobody has told it"

              let carried =
                  { told with
                      Place =
                          Some
                              { place with
                                  Carried = Some(ItemId "crate") } }

              Expect.isEmpty (answered (left carried) hook.Goal) "nor is a thing handed over from afar"
              let dead = Evolve.fold (left told) [ LifeChanged(tam, Dead) ]
              Expect.isEmpty (answered dead hook.Goal) "nor from the dead"

              // What the players know of it: from the page that told it, with its pay, until they take it.
              let before =
                  [ page 0 (setupEvents @ [ ArcDrafted arc; HooksSeeded(here, 1, [ { untold with Pay = Small } ]) ]) ]

              let after = before @ [ page 1 [ JobTold hook.Key ]; page 2 [ PartyMoved(cave, world.Party) ] ]
              Expect.isEmpty (JobOffer.heard before) "nobody has told it: a secret"

              Expect.equal
                  (JobOffer.heard after)
                  [ { Who = tam
                      Asker = name
                      Goal = hook.Goal
                      Pay = SideQuests.payWords (worldOf after) Small } ]
                  "heard, wherever they go"

              Expect.isEmpty (JobOffer.heard (after @ [ page 3 taking ])) "taken: it is a quest now"
          }

          test "seeded in a hub with nothing on offer, once an act" {
              Expect.isTrue (SideQuests.toSeed opened 1) "an empty hub"
              Expect.isFalse (SideQuests.toSeed world 1) "no arc"

              Expect.isFalse (SideQuests.toSeed (Evolve.fold opened [ HubJudged(here, false) ]) 1) "not a hub"
              Expect.isFalse (SideQuests.toSeed (Evolve.fold world [ ArcDrafted arc ]) 1) "never judged"

              let seeded = Evolve.fold opened [ HooksSeeded(here, 1, hooks) ]
              Expect.isFalse (SideQuests.toSeed seeded 2) "one is on offer"
              let away = Evolve.fold seeded [ CharacterMoved(tam, cave) ]
              Expect.isEmpty (SideQuests.offered away 3) "its holder left"
              Expect.isFalse (SideQuests.toSeed away 2) "written here in this act already"

              let none = Evolve.fold opened [ HooksSeeded(here, 1, []) ]
              Expect.isFalse (SideQuests.toSeed none 2) "asked for, and nothing kept"
              let nextAct = Evolve.fold none [ ActEnded(1, 9); ActBegan(2, 9) ]
              Expect.isTrue (SideQuests.toSeed nextAct 9) "a new act"
          }

          test "a hostile, dead or hidden person offers nothing" {
              let refused events =
                  Expect.isFalse
                      (SideQuests.holders (Evolve.fold opened events) |> List.contains (ContactPerson tam))
                      $"%A{events}"

              Expect.contains (SideQuests.holders opened) (ContactPerson tam) "Tam can"
              refused [ AttitudeChanged(tam, Hostile) ]
              refused [ LifeChanged(tam, Dead) ]
              refused [ TagSet(Character tam, "hidden") ]
          }

          test "taking a job makes its quest, under an id of its own" {
              let onOffer = Evolve.fold opened [ HooksSeeded(here, 1, hooks) ]
              Expect.equal (SideQuests.take onOffer 2 hook) taking "made from the job"
              let known = Evolve.fold onOffer [ started "The Salt Mill" ]

              Expect.contains
                  (SideQuests.take known 2 hook)
                  (HookTaken(hook.Key, QuestId "the-salt-mill-2", 2))
                  "never another quest's id"
          }

          test "a possessive hides no name from a job's goal (334-stories-first)" {
              let goal =
                  "Go to the pawned cheese cellar, tell Marrow that Zelirel can pay off his loan, and bring back the cheese."

              for text in
                  [ "Retrieve Zelirel's cheese from the pawned cheese cellar."
                    "Retrieve Zelirel’s cheese from the pawned cheese cellar." ] do
                  Expect.isTrue (SideQuests.tellsGoal goal text) text

              Expect.isFalse (SideQuests.tellsGoal goal "Find Zelirel's missing brother.") "another matter"
          }

          test "a quest that names a job's place, thing or asker is that job (334-stories-fifth)" {
              let asker = opened.Characters[tam]
              let place = opened.Locations[here]
              let thing = opened.Items.Values |> Seq.head

              let job =
                  { hook with
                      Goal = "See the walls scrubbed down to bare brick, so that no green dust is left to blow about."
                      Holder = ContactPerson tam
                      Taken = None
                      Place =
                          Some
                              { At = here
                                Why = ""
                                Done = ""
                                Wants = []
                                Really = ""
                                Against = tam
                                Stood = false
                                Doubted = false
                                Told = false
                                Thing = Some thing.Id
                                Carried = None
                                Fetch = None
                                Shown = ""
                                InView = true } }

              let world = { opened with Hooks = [ job ] }
              let start goal = StartQuest("The Problem", goal)
              let dropped world goal = SideQuests.dropStarts world [ start goal ] = ([], [ start goal ])
              Expect.isTrue (dropped world $"Get rid of the dust at {place.Name.ToLowerInvariant()}.") "its place"
              Expect.isTrue (dropped world $"Find {thing.Name}.") "its thing"
              Expect.isTrue (dropped world $"Do {asker.Name}'s cleaning.") "its asker"
              Expect.isFalse (dropped world "Find the stolen chapel bell.") "another matter"

              let quest = started "The Problem"

              let taken =
                  { job with
                      Taken = Some(QuestId "the-salt-mill", 1) }

              let playing = Evolve.fold { world with Hooks = [ taken ] } [ quest ]
              Expect.isTrue (dropped playing $"Find {thing.Name}.") "while it is open"
              Expect.isFalse (dropped playing $"Find {asker.Name}'s lost brother.") "its asker may have another matter"
              let over = Evolve.fold playing [ QuestEnded(QuestId "the-salt-mill", Completed "done") ]
              Expect.isFalse (dropped over $"Find {thing.Name}.") "not once it is over"
          }

          test "a page cannot start a job on offer itself (272-agree, agree-17)" {
              let onOffer = Evolve.fold opened [ HooksSeeded(here, 1, hooks) ]
              let job = StartQuest("the salt mill!", "Any goal")
              let other = StartQuest("Find Pell", "Find him")
              Expect.equal (SideQuests.dropStarts onOffer [ job; other ]) ([ other ], [ job ]) "only the job's"
              Expect.equal (SideQuests.dropStarts opened [ job ]) ([ job ], []) "no such job"
              let taken = Evolve.fold onOffer taking
              Expect.equal (SideQuests.dropStarts taken [ job ]) ([ job ], []) "taken: the rules decide"
          }

          test "the arc writer's own place is judged by its choices when it is made, and never twice" {
              let inn =
                  { castEntry "k3" CastPlace "The Gull Inn" None with
                      Safe = true
                      Hub = Some true }

              let place = LocationId "the-gull-inn"

              Expect.equal
                  (StoryArc.choices opened inn place)
                  [ PlaceJudged(place, true); HubJudged(place, true) ]
                  "both"

              Expect.equal
                  (StoryArc.choices opened { inn with Hub = None } place)
                  [ PlaceJudged(place, true) ]
                  "an older arc"

              let judged = Evolve.fold opened [ PlaceJudged(place, false); HubJudged(place, false) ]
              Expect.isEmpty (StoryArc.choices judged inn place) "answered already"
              Expect.equal (StoryArc.unjudged opened.Hubs opened []) [] "the hub question is not asked again"
          }

          test
              "a job taken is drafted within three pages, else it stays an ordinary quest; no hook is on offer meanwhile" {
              let more =
                  { hook with
                      Key = HookKey "h2"
                      Title = "Another" }

              let taken = Evolve.fold opened (HooksSeeded(here, 1, hooks @ [ more ]) :: taking)
              let key page = SideQuests.undrafted taken page |> Option.map _.Key
              Expect.equal [ key 2; key 4; key 5 ] [ Some hook.Key; Some hook.Key; None ] "pages 2 to 4"
              Expect.isEmpty (SideQuests.offered taken 5) "page 5 is shown while the draft is due"
              Expect.equal (SideQuests.offered taken 6 |> List.map _.Key) [ HookKey "h2" ] "then the other"
              let failed = Evolve.fold taken [ QuestEnded(QuestId "the-salt-mill", Failed "no") ]
              Expect.isNone (SideQuests.undrafted failed 3) "its quest is over"
              let drafted = Evolve.fold taken [ SideQuestDrafted withHandIn ]
              Expect.isEmpty (SideQuests.offered drafted 6) "none while one is open"
          } ]

let private draftTests =
    testList
        "drafts"
        [ test "code's keys, the holder first, unused cast dropped, the reward at the hand-in" {
              Expect.equal
                  (withHandIn.Cast |> List.map (fun entry -> entry.Key, entry.Name))
                  [ CastKey "s1k1", "Old Tam"; CastKey "s1k2", "Salt Mill"; CastKey "s1k3", "Pell" ]
                  "cast"

              Expect.equal withHandIn.Cast.Head.Bound (Some(Character tam, 2)) "Tam is bound"
              Expect.equal withHandIn.HandIn (Some(ContactPerson tam)) "back to Tam"
              Expect.equal (reward withHandIn).Needs [ CastKey "s1k1" ] "the reward waits for him"

              Expect.equal
                  withHandIn.Stakes
                  { Who = CastKey "s1k1"
                    Loses = "his only kin" }
                  "stakes"

              Expect.equal
                  (withHandIn.Beats |> List.map (fun beat -> StoryArc.beatKey beat.Key, beat.Turn, beat.Routes.Length))
                  [ "s1b1", false, 3; "s1b2", false, 3; "s1b3", true, 3; "s1b4", false, 0 ]
                  "the same beats as the arc's: three ways into each, but none into the reward"
          }

          test "refused: a hand-in never seen, stakes on no one, an empty beat, a dead person" {
              let refused before draft (words: string) =
                  let problems = Expect.wantError (sideOf before draft) words
                  Expect.isTrue (problems |> List.exists _.Contains(words)) $"%A{problems}"

              refused [] { draft with HandIn = "Pell" } "the party has seen"
              refused [] { draft with HandIn = "Whoever" } "the party has seen"
              refused [] { draft with Who = "Salt Mill" } "not a person"
              refused [] { draft with Climax = beat "" [] } "the climax is empty"

              refused
                  []
                  { draft with
                      Setback =
                          { draft.Setback with
                              Routes = List.truncate 2 draft.Setback.Routes } }
                  "s1b2"

              refused [ LifeChanged(tam, Dead) ] draft "Old Tam is dead"

              let shapes = SideQuests.shapes (Evolve.fold opened [ SideQuestDrafted withHandIn ])

              Expect.equal
                  (shapes.Length, List.contains Rescue shapes)
                  (8, false)
                  "the next draft's schema has no Rescue"
          }

          test "a hand-in in the world but never seen is refused; seen, it is kept" {
              let caveHandIn =
                  { draft with
                      Cast =
                          draft.Cast
                          @ [ { Name = "Ledge Cave"
                                Pronouns = None
                                Kind = ArcDraft.Place
                                Role = "where Pell's kin wait"
                                Wants = ""
                                Safety = ArcDraft.Safe
                                Hub = ArcDraft.NotHub } ]
                      HandIn = "Ledge Cave" }

              let problems = Expect.wantError (sideOf [] caveHandIn) "never seen"
              Expect.exists problems _.Contains("the party has seen") $"%A{problems}"

              let there =
                  takenPages []
                  |> List.insertAt 1 (page 1 [ PartyMoved(cave, opened.Party) ])
                  |> fun pages -> pages @ [ page 3 [ PartyMoved(here, opened.Party) ] ]

              let taken =
                  { hook with
                      Taken = Some(QuestId "the-salt-mill", 2) }

              let side = Expect.wantOk (SideQuests.ofQuest there taken caveHandIn) "seen"
              Expect.equal side.HandIn (Some(ContactPlace cave)) "the cave"

              let lurking = Expect.wantError (sideOf [ TagSet(Character tam, "hidden") ] draft) "a lurker"
              Expect.exists lurking _.Contains("the party has seen") $"%A{lurking}"
          }

          test "a hunt never has a quarry the main story still needs" {
              let hunt quarry =
                  { draft with
                      Shape = Hunt
                      Cast =
                          draft.Cast
                          @ [ { Name = quarry
                                Pronouns = None
                                Kind = ArcDraft.Person
                                Role = "the quarry"
                                Wants = ""
                                Safety = ArcDraft.Dangerous
                                Hub = ArcDraft.NotHub } ]
                      Climax = beat "It turns at bay." [ quarry; "Old Tam" ] }

              let problems = Expect.wantError (sideOf [] (hunt "Netta Crane")) "Netta is needed"
              Expect.exists problems _.Contains("the main story needs Netta Crane") $"%A{problems}"
              Expect.isOk (sideOf [] (hunt "Grey Boar")) "someone else"

              Expect.isOk
                  (sideOf
                      []
                      { hunt "Netta Crane" with
                          Shape = Rescue })
                  "a rescue may be about her"

              let bound = [ CastBound(CastKey "k2", Character wolf, 1) ]
              let byEntity = Expect.wantError (sideOf bound (hunt "Wolf")) "the same one under another name"
              Expect.exists byEntity _.Contains("the main story needs Wolf") $"%A{byEntity}"
              Expect.isOk (sideOf [ BeatReached(BeatKey "a1", 1) ] (hunt "Netta Crane")) "no longer needed"
          } ]

let private playTests =
    testList
        "in play"
        [ test "one beat at a time: its clues' places are offered, then what it needs; its line waits for the clues" {
              let start = worldOf (story false withHandIn)
              Expect.equal start.Serving (Some withHandIn.Key) "served from the page it was drafted after"

              Expect.equal
                  (StoryArc.aim start |> Option.map _.Key)
                  (Some (obstacle withHandIn).Key)
                  "the obstacle first"

              Expect.equal (StoryArc.due start |> List.map _.Name) [ "Salt Mill" ] "a clue's place is offered"

              let made, events =
                  apply
                      start
                      [ CreateLocation
                            { Name = "Salt Mill"
                              Description = "a mill"
                              Visual = "a mill"
                              ConnectTo = Some(Place "here")
                              WayThere = "a causeway"
                              WayBack = "back"
                              PartyEntersNow = false } ]

              let mill = LocationId "salt-mill"
              let bound = StoryArc.bind made 3 events

              Expect.equal
                  bound
                  [ CastBound(CastKey "s1k2", Location mill, 3); PlaceJudged(mill, false); HubJudged(mill, false) ]
                  "bound by name, with the writer's judgement"

              let there = Evolve.fold made (bound @ [ PartyMoved(mill, made.Party) ])
              Expect.isNone (line there) "no line before its clues are found"

              let opens (beat: Beat) world = Evolve.fold world [ BeatOpened(beat.Key, 4) ]

              let happens (beat: Beat) world = Evolve.fold world (SideQuests.reached (sideIn world) 5 beat)

              let first = opens (obstacle withHandIn) there
              Expect.equal (line first) (Some "s1b1") "at the mill, once opened"
              Expect.isNone (line (Evolve.fold first [ PartyMoved(here, first.Party) ])) "not away from it"

              let third =
                  first |> happens (obstacle withHandIn) |> happens (setback withHandIn) |> opens (climax withHandIn)

              Expect.equal (line third) (Some "s1b3") "then the setback and the climax"
              Expect.equal (StoryArc.due third |> List.map _.Name) [ "Pell" ] "Pell is offered with it"

              Expect.isEmpty
                  (Xp.turningPointXp third (SideQuests.reached (sideIn third) 5 (climax withHandIn)))
                  "a job's climax pays nothing beside the job"

              let settled = happens (climax withHandIn) third
              Expect.equal (sideIn settled).Stage (SideReturning 5) "the way back"
              Expect.isNone (line settled) "Tam is at the cliff foot"
              let home = Evolve.fold settled [ PartyMoved(here, settled.Party) ]
              Expect.equal (line home) (Some "s1b4") "before Tam, with no clue to find"
              let over = happens (reward withHandIn) home
              Expect.equal (sideIn over).Stage (SideEnded(5, Rewarded)) "over"
              Expect.isNone over.Serving "the main story goes on"
          }

          test "a main beat with the same people is not due while the job is served" {
              // "a2" is open at the cliff foot, where the party stands.
              let start = story false withHandIn
              Expect.isNone (line (worldOf start)) "the job's story, whose beat is not open"

              let main = start @ [ page 3 [ QuestServed(None, 3) ] ]
              Expect.equal (line (worldOf main)) (Some "a2") "the main story's line again"
              Expect.equal (sideIn (worldOf main)).Stage SideRunning "and the job is not over"
          }

          test "it ends with its quest; completed with a hand-in, the reward still waits" {
              let settles (side: SideQuest) = [ BeatOpened((reward side).Key, 3); SideQuestReturning(side.Key, 3) ]
              let ends side status = settle (story false side @ [ page 3 [ QuestEnded(side.Quest, status) ] ])

              Expect.equal (ends withHandIn (Failed "x")) [ SideQuestEnded(withHandIn.Key, QuestOver, 3) ] "failed"
              Expect.equal (ends withHandIn (Completed "x")) (settles withHandIn) "the way back"
              Expect.equal (ends noHandIn (Completed "x")) [ SideQuestEnded(noHandIn.Key, QuestOver, 3) ] "done"

              let climaxToo =
                  story false withHandIn
                  @ [ { happened withHandIn 3 (job withHandIn) with
                          Events = [ QuestEnded(withHandIn.Quest, Completed "x") ] } ]

              Expect.isEmpty (settle climaxToo) "the same page's climax counts once"
          }

          test "a job completed or failed on a page whose step was lost is settled after the next page" {
              let later side status =
                  settle (story false side @ [ page 3 [ QuestEnded(side.Quest, status) ]; page 4 [] ])

              Expect.equal (later withHandIn (Failed "x")) [ SideQuestEnded(withHandIn.Key, QuestOver, 4) ] "failed"

              Expect.contains (later withHandIn (Completed "x")) (SideQuestReturning(withHandIn.Key, 4)) "completed"
          }

          test "the quest completed after the climax, away from the giver, leaves the reward waiting" {
              let back =
                  story false withHandIn
                  @ [ happened withHandIn 3 (job withHandIn)
                      page 4 [ PartyMoved(cave, opened.Party); QuestEnded(withHandIn.Quest, Completed "x") ] ]

              Expect.isEmpty (settle back) "nothing ends"
              let home = back @ [ page 5 [ PartyMoved(here, opened.Party) ] ]
              Expect.equal (line (worldOf home)) (Some "s1b4") "due before Tam"
              let failed = back @ [ page 5 [ QuestEnded(withHandIn.Quest, Failed "x") ] ]
              Expect.equal (settle failed) [ SideQuestEnded(withHandIn.Key, QuestOver, 5) ] "failed after all"
          }

          test "a reward that can no longer happen ends it at once, once only the reward is left" {
              let pays = binding "Pell" (Character wolf) noHandIn |> needing [ 2, []; 3, [ CastKey "s1k3" ] ]

              let dies = page 4 [ LifeChanged(wolf, Dead) ]
              let settled = happened pays 3 (job pays)

              Expect.equal
                  (settle (story false pays @ [ settled; dies ]))
                  [ SideQuestEnded(pays.Key, Broken, 4) ]
                  "never reached, and over"

              Expect.isEmpty (settle (story false pays @ [ page 3 []; dies ])) "the job itself can still be done"
          }

          test
              "a guardian killed in a fight is an obstacle behind the party; a dead quarry is never brought, nor breaks it" {
              // The wolf is the obstacle (`climaxToo`: and what the climax needs).
              let hunt climaxToo =
                  binding "Pell" (Character wolf) withHandIn
                  |> needing [ 0, [ CastKey "s1k3" ]; 2, (if climaxToo then [ CastKey "s1k3" ] else []) ]

              let killed extra =
                  { page 3 (LifeChanged(wolf, Dead) :: extra) with
                      Round = Some 1 }

              Expect.equal
                  (settle (story false (hunt false) @ [ killed [] ]))
                  [ BeatReached((obstacle withHandIn).Key, 3) ]
                  "past it, on a round page"

              Expect.contains
                  (settle (story false (hunt true) @ [ killed [ QuestEnded(withHandIn.Quest, Completed "x") ] ]))
                  (SideQuestReturning(withHandIn.Key, 3))
                  "the beast is dead and the quest done: the reward waits"

              let past =
                  { happened withHandIn 3 [ obstacle withHandIn; setback withHandIn ] with
                      Events = [ LifeChanged(wolf, Dead); BeatOpened((climax withHandIn).Key, 3) ] }

              Expect.isEmpty (settle (story false (hunt true) @ past :: quiet 4 8)) "the climax waits"
              Expect.isNone (line (worldOf (story false (hunt true) @ [ past ]))) "and is not due"
          }

          test "it breaks when whom the party returns to is dead" {
              let dies side = settle (story false side @ [ page 3 [ LifeChanged(tam, Dead) ] ])

              Expect.equal (dies withHandIn) [ SideQuestEnded(withHandIn.Key, Broken, 3) ] "no one to return to"
              Expect.isEmpty (dies noHandIn) "Tam is not needed again"
          }

          test "an act that ends in mid-quest changes nothing for the job; the book's last turn stops it" {
              let mid = binding "Salt Mill" (Location here) withHandIn

              let actOver =
                  story false mid
                  @ [ { page 3 [ BeatOpened((obstacle mid).Key, 3) ] with
                          Arced = Some(StoryArc.reached arc 3 arc.Beats.Head @ StoryArc.ended arc 3 1) } ]

              let world = worldOf actOver
              Expect.equal (StoryArc.current world.Arc.Value |> Option.map _.Number) (Some 2) "act 2"
              Expect.isEmpty (settle actOver) "it goes on"
              Expect.equal (line world) (Some "s1b1") "its line is still due"

              let last =
                  actOver
                  @ [ { page 4 [] with
                          Arced = Some [ ActEnded(2, 4) ] } ]

              let ending = worldOf last
              Expect.isTrue (StoryArc.closing ending) "the next page closes the book"
              Expect.isNone (line ending) "no line"
              Expect.isEmpty (StoryArc.due ending) "no cast"
              let failed = last @ [ page 5 [ QuestEnded(mid.Quest, Failed "x") ] ]
              Expect.equal (settle failed) [ SideQuestEnded(mid.Key, QuestOver, 5) ] "its quest still ends it"
          } ]

/// A place with nothing of any story in it.
let private away: Event list =
    [ LocationCreated
          { Id = LocationId "moor"
            Name = "Moor"
            Description = ""
            Visual = ""
            Exits = []
            Tags = Set.empty }
      PartyMoved(LocationId "moor", opened.Party) ]

let private servedTests =
    testList
        "the story a page serves"
        [ test "the job while its people or places are here; the last one served when nothing is" {
              let start = story false withHandIn

              Expect.equal
                  (StoryArc.serves start)
                  (StoryArc.Unsure [ Some withHandIn.Key; None ])
                  "Tam and the cliff foot"

              let gone = start @ [ page 3 away ]
              Expect.equal (StoryArc.serves gone) (StoryArc.Serves(Some withHandIn.Key)) "still the job"
          }

          test "the job is set aside after eight turn pages away; a fight's rounds and safe places do not count" {
              let gone = story false withHandIn @ [ page 3 away ]
              let set aside = StoryArc.serves aside = StoryArc.Serves None
              Expect.isFalse (set (gone @ quiet 4 9)) "seven"
              Expect.isTrue (set (gone @ quiet 4 10)) "eight"

              let round = { page 10 [] with Round = Some 1 }
              Expect.isFalse (set (gone @ quiet 4 9 @ [ round ])) "a round"

              let safe = story false withHandIn @ [ page 3 (away @ [ PlaceJudged(LocationId "moor", true) ]) ]
              Expect.isFalse (set (safe @ quiet 4 30)) "an inn"
          }

          test "a beat that happened starts the count again" {
              let moved =
                  story false withHandIn
                  @ [ page 3 away ]
                  @ quiet 4 7
                  @ [ happened withHandIn 8 [ obstacle withHandIn ] ]

              Expect.equal (StoryArc.serves (moved @ quiet 9 15)) (StoryArc.Serves(Some withHandIn.Key)) "seven more"
              Expect.equal (StoryArc.serves (moved @ quiet 9 16)) (StoryArc.Serves None) "eight more"
          } ]

let private waitingTests =
    testList
        "the main arc waits"
        [ test "the main arc's drift neither grows nor breaks while a job is served, and goes on afterwards" {
              let start = story false withHandIn
              Expect.equal (StoryArc.drift (List.truncate 2 start)) 1 "page 1"
              let main number = page number [ QuestServed(None, number) ]
              Expect.equal (StoryArc.drift (start @ quiet 3 9 @ [ main 10 ])) 2 "pages 1 and 10"
              Expect.equal (StoryArc.drift (start @ quiet 3 9 @ [ main 10; page 11 [] ])) 3 "page 11"
          }

          test "a secret is not stranded by the pages on which its story waited" {
              let secret: Secret =
                  { Truth = "lead a2"
                    Clues =
                      [ { Text = "marks in the cave"
                          Site = AtPlace cave
                          FoundOn = None } ]
                    EarnedOn = None
                    ToldOn = None }

              let notebook =
                  { DmNotebook.Empty with
                      Secrets = [ secret ] }

              let pages last =
                  match story false withHandIn with
                  | [ zero; one; two ] ->
                      [ zero
                        { one with
                            Events = one.Events @ [ NotebookUpdated notebook ] }
                        two ]
                      @ quiet 3 9
                      @ [ page 10 [ QuestServed(None, 10) ] ]
                      @ quiet 11 last
                  | _ -> failwith "three pages"

              Expect.isEmpty (Notebook.stranded (pages 10)) "the job's eight pages do not count"
              Expect.isEmpty (Notebook.stranded (pages 14)) "one page before the job and five after"
              Expect.equal (Notebook.stranded (pages 15)) [ 0 ] "six"
          }

          test "a job served in place without progress grows its own drift, a safe place or the way back aside" {
              let grown safe = StoryArc.drift (story safe withHandIn @ quiet 3 9)
              Expect.equal (grown false) 7 "pages 3 to 9: the draft was progress"
              Expect.equal (grown true) 0 "a safe place"

              let settled = story false withHandIn @ [ happened withHandIn 3 (job withHandIn) ] @ quiet 4 9
              Expect.isTrue (StoryArc.waits (worldOf settled)) "only the reward is left"
              Expect.isNone (StoryArc.comesHome settled) "so nothing is pushed"
          }

          test "a fold of the whole life keeps the invariants; serving a job that is over breaks them" {
              let pages = story false withHandIn
              Expect.isEmpty (Invariants.check (worldOf pages[..1]) (worldOf pages)) "none broken"

              let two = Evolve.fold (worldOf pages) [ SideQuestDrafted { withHandIn with Key = SideKey "s2" } ]
              Expect.isEmpty (Invariants.check (worldOf pages) two) "two jobs may be open"

              let over = Evolve.fold (worldOf pages) [ SideQuestEnded(withHandIn.Key, Broken, 3) ]
              let wrong = Evolve.fold over [ QuestServed(Some withHandIn.Key, 3) ]
              Expect.contains (Invariants.check over wrong) "the story serves a side quest that is over" "caught"
          } ]

[<Tests>]
let tests = testList "SideQuests" [ hookTests; draftTests; playTests; servedTests; waitingTests ]
