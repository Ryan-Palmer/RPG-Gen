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

let private worldOf (pages: Page list) = Evolve.ofPages pages

let private hookTests =
    testList
        "hooks"
        [ test "who has a job may join the party before it says yes (story-read.md)" {
              let joined =
                  { opened.Characters[tam] with
                      Kind = PlayerCharacter }

              let seeded = Evolve.fold opened [ HooksSeeded(here, 1, hooks) ]
              let withTam = Evolve.fold seeded [ CompanionJoined joined ]
              let known world = SideQuests.known world |> List.map _.Key
              Expect.equal (known seeded) [ hook.Key ] "on offer"
              Expect.equal (known withTam) [ hook.Key ] "still"

              let away =
                  { withTam with
                      Characters = withTam.Characters |> Map.map (fun _ who -> { who with Location = cave })
                      PartyLocation = cave }

              Expect.equal (known away) [ hook.Key ] "wherever they go"

              let taken = Evolve.fold away (SideQuests.take away 5 (SideQuests.known away).Head)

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
              Expect.isFalse (SideQuests.toSeed seeded) "one waits in this town"
              Expect.isTrue (SideQuests.toSeed (Evolve.fold away [ HubJudged(cave, true) ])) "none in the next"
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

              Expect.isEmpty (SideQuests.known (left told)) "its asker is not here"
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
              Expect.isTrue (SideQuests.toSeed opened) "an empty hub"
              Expect.isFalse (SideQuests.toSeed world) "no arc"

              Expect.isFalse (SideQuests.toSeed (Evolve.fold opened [ HubJudged(here, false) ])) "not a hub"
              Expect.isFalse (SideQuests.toSeed (Evolve.fold world [ ArcDrafted arc ])) "never judged"

              let seeded = Evolve.fold opened [ HooksSeeded(here, 1, hooks) ]
              Expect.isFalse (SideQuests.toSeed seeded) "one is on offer"
              let away = Evolve.fold seeded [ CharacterMoved(tam, cave) ]
              Expect.isEmpty (SideQuests.offered away) "its holder left"
              Expect.isFalse (SideQuests.toSeed away) "written here in this act already"

              let none = Evolve.fold opened [ HooksSeeded(here, 1, []) ]
              Expect.isFalse (SideQuests.toSeed none) "asked for, and nothing kept"
              let nextAct = Evolve.fold none [ ActEnded(1, 9); ActBegan(2, 9) ]
              Expect.isTrue (SideQuests.toSeed nextAct) "a new act"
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
          } ]

let tests = testList "SideQuests" [ hookTests ]
