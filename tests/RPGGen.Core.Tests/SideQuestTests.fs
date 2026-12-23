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
      Steps = [ "one"; "two"; "three" ]
      Pace = ClockPace.Fast
      TimeBound = false }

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
      Lost = None }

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
            Detailed = true }
          { Number = 2
            Question = "Who buys it?"
            Front = front "The sale"
            Began = None
            Ended = None
            Detailed = true } ]
      Beats =
        [ mainBeat "a1" true [ CastKey "k2" ]
          { mainBeat "a2" false [ CastKey "k1" ] with
              Opened = Some 0 } ]
      Cast =
        [ castEntry "k1" CastPlace "Cliff Foot" (Some(Location here, 0))
          castEntry "k2" CastPerson "Netta Crane" None ]
      Closed = None }

let private clock name : ProgressClock =
    { Name = name
      Owner = None
      Steps = [ "one"; "two"; "three" ]
      Filled = 0
      Every = 2
      Waited = 0
      Stopped = false }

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
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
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

let private hookDraft title holder : SideDraft.Hook =
    { Title = title
      Goal = "Bring Pell home from the salt mill."
      Holder = holder
      Pay = Fair }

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

let private opened = Evolve.fold world [ ArcDrafted arc; HubJudged(here, true) ]

let private hooks = SideQuests.ofHooks opened { Hooks = [ hookDraft "The Salt Mill" "old-tam" ] }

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

/// The story up to the draft after page 2, whose step ran, in an unsafe place unless `safe`.
let private story safe (side: SideQuest) =
    [ page 0 (setupEvents @ [ ArcDrafted arc; PlaceJudged(here, safe) ])
      page 1 [ HooksSeeded(here, 1, hooks) ]
      { page 2 (taking @ SideQuests.drafted side 2) with
          Arced = Some [] } ]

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
        [ test "seeded in a hub with nothing on offer, once an act" {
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

          test "code keeps usable drafts: a title, a line, an able holder, one a person, three in all" {
              let drafts =
                  [ hookDraft "One" "cliff-foot"
                    hookDraft "ONE!" "cliff-foot"
                    hookDraft "Two" "cliff-foot"
                    hookDraft "Three" "cliff-foot"
                    hookDraft "Four" "old-tam"
                    hookDraft "Five" "old-tam"
                    hookDraft "Six" "mira"
                    hookDraft "Seven" "nobody-here"
                    hookDraft "!" "old-tam"
                    { hookDraft "Eight" "old-tam" with
                        Goal = " " } ]

              let made = SideQuests.ofHooks opened { Hooks = drafts }
              Expect.equal (made |> List.map _.Title) [ "One"; "Two"; "Three" ] "kept"
              Expect.equal (made |> List.map _.Key) [ HookKey "h1"; HookKey "h2"; HookKey "h3" ] "code's keys"
              let people = SideQuests.ofHooks opened { Hooks = List.skip 3 drafts }
              Expect.equal (people |> List.map _.Title) [ "Three"; "Four" ] "one of Tam's"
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

          test "a job the story has had is not kept again, whether taken, on offer or over (review of slice 2)" {
              let again =
                  { Hooks = [ hookDraft "the salt mill!" "cliff-foot"; hookDraft "New Work" "cliff-foot" ] }
                  : SideDraft.Hooks

              let kept events = SideQuests.ofHooks (Evolve.fold opened events) again |> List.map _.Title
              let offered = [ HooksSeeded(here, 1, hooks) ]
              Expect.equal (kept offered) [ "New Work" ] "on offer"
              Expect.equal (kept (offered @ taking)) [ "New Work" ] "taken"

              let over = QuestEnded(QuestId "the-salt-mill", Completed "done")
              Expect.equal (kept (offered @ taking @ [ over ])) [ "New Work" ] "done"
              Expect.equal (kept [ started "The Salt Mill"; over ]) [ "New Work" ] "a quest of a page's own"
          }

          test "taking a job makes its quest, or takes the running one of its name" {
              let onOffer = Evolve.fold opened [ HooksSeeded(here, 1, hooks) ]
              Expect.equal (SideQuests.take onOffer 2 hook) taking "made from the job"
              let running = Evolve.fold onOffer [ started "The Salt Mill" ]

              Expect.equal
                  (SideQuests.take running 3 hook)
                  [ HookTaken(hook.Key, QuestId "the-salt-mill", 3) ]
                  "never two quests for one job"

              let over = Evolve.fold running [ QuestEnded(QuestId "the-salt-mill", Completed "done") ]

              Expect.equal (SideQuests.offered running 3) hooks "still on offer while its quest runs"
              Expect.isEmpty (SideQuests.offered over 3) "not once it is done"
          }

          test "a page cannot start a job in its note; away from the job it is an ordinary quest" {
              let onOffer = Evolve.fold opened [ HooksSeeded(here, 1, hooks) ]
              let job = StartQuest("the salt mill!", "Any goal")
              let other = StartQuest("Find Pell", "Find him")
              let kept world = SideQuests.dropStarts (SideQuests.offered world 2) [ job; other ] |> fst
              Expect.equal (kept onOffer) [ other ] "only the job's (272-agree, agree-17)"
              Expect.equal (kept opened) [ job; other ] "no such job"

              Expect.equal
                  (kept (Evolve.fold onOffer [ CharacterMoved(tam, cave) ]))
                  [ job; other ]
                  "nobody asks about it there, so the party must not agree and get nothing"
          }

          test "a known person or place that a draft names is cast by code; a stranger is refused" {
              let at (via: string) (part: SideDraft.Beat) =
                  { part with
                      Routes = { part.Routes.Head with Via = via } :: part.Routes.Tail }

              let made via =
                  sideOf
                      []
                      { draft with
                          Obstacle = at via draft.Obstacle }

              let sited (name: string) (entity: EntityRef) =
                  let side = Expect.wantOk (made name) name

                  let entry =
                      Expect.wantSome (side.Cast |> List.tryFind (fun entry -> StoryArc.sameName entry.Name name)) name

                  Expect.equal (entry.Bound |> Option.map fst) (Some entity) "the one in the story"
                  Expect.equal side.Beats.Head.Routes.Head.Via (Some entry.Key) "the clue is there"

              sited "cliff foot" (Location here)
              sited "Wolf" (Character wolf)
              Expect.isError (made "Nobody Known") "a stranger"
              Expect.isError (made "Mira") "never one of the party"

              Expect.isFalse
                  ((Expect.wantOk (made "anywhere") "as drafted").Cast
                   |> List.exists (fun entry -> entry.Name = "Wolf"))
                  "nobody the draft does not name"
          }

          test "a part strays when two of its clues are with what only a later part needs" {
              let side = withHandIn
              let key name = (side.Cast |> List.find (fun entry -> entry.Name = name)).Key
              let pell, mill = key "Pell", key "Salt Mill"

              let sited (vias: CastKey option list) =
                  { side with
                      Beats =
                          side.Beats
                          |> List.mapi (fun index beat ->
                              if index = 0 then
                                  { beat with
                                      Needs = [ mill ]
                                      Routes = vias |> List.map (fun via -> { Text = "a clue"; Via = via }) }
                              elif index = 1 then
                                  { beat with Needs = [ mill ] }
                              else
                                  beat) }

              let strays vias = (SideQuests.strayed (sited vias)).Length
              Expect.equal (strays [ Some pell; Some pell; None ]) 1 "two with the climax's captive"
              Expect.equal (strays [ Some pell; Some mill; None ]) 0 "one is a good hint"
              Expect.equal (strays [ Some mill; Some mill; None ]) 0 "its own place, though a later part needs it too"
              Expect.equal (strays [ Some side.Cast.Head.Key; Some side.Cast.Head.Key; None ]) 0 "who offered the job"
          }

          test "a job stands while its holder lives and is not hostile, with the party or not" {
              let stands events = SideQuests.stands (Evolve.fold opened events) hook
              Expect.isTrue (stands []) "here"
              Expect.isTrue (stands [ CharacterMoved(tam, cave) ]) "the party set off"
              Expect.isFalse (stands [ LifeChanged(tam, Dead) ]) "dead"
              Expect.isFalse (stands [ AttitudeChanged(tam, Hostile) ]) "hostile"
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
                          Arced = Some(StoryArc.reached arc 3 arc.Beats.Head) } ]

              let world = worldOf actOver
              Expect.equal (StoryArc.current world.Arc.Value |> Option.map _.Number) (Some 2) "act 2"
              Expect.equal (World.waitingFront world) (Some "The sale") "the new act's front waits"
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

let private mill = LocationId "salt-mill"

let private toMill: Event list =
    [ LocationCreated
          { Id = mill
            Name = "Salt Mill"
            Description = ""
            Visual = ""
            Exits = []
            Tags = Set.empty }
      PartyMoved(mill, opened.Party) ]

let private arrivalTests =
    /// What arriving opens after the last page, once the cast is bound.
    let opens (pages: Page list) =
        let world = worldOf pages
        let last = List.last pages
        SideQuests.arrived pages (Evolve.fold world (StoryArc.bind world last.Number last.Events))

    let keys (events: Event list) =
        events
        |> List.choose (function
            | BeatOpened(key, _) -> Some $"open {StoryArc.beatKey key}"
            | BeatReached(key, _) -> Some $"past {StoryArc.beatKey key}"
            | _ -> None)

    let atMill = withHandIn |> binding "Salt Mill" (Location mill)

    testList
        "arriving opens a job's part (#334)"
        [ test "its next part opens at its place, with no clue found; nothing opens elsewhere or twice" {
              let start = story false withHandIn
              Expect.isEmpty (opens start) "where the job was taken"
              Expect.isEmpty (opens (start @ [ page 3 away ])) "a place of no part"
              let there = start @ [ page 3 toMill ]
              Expect.equal (keys (opens there)) [ "open s1b1" ] "the obstacle, at the mill"

              let known =
                  { List.last there with
                      Arced = Some [ CastBound(CastKey "s1k2", Location mill, 3); BeatOpened(BeatKey "s1b1", 3) ] }

              Expect.isEmpty (opens (start @ [ known; page 4 [] ])) "once"
          }

          test "the party is already there when the part before it is over: the next opens" {
              let there = story false atMill @ [ page 3 toMill; happened atMill 4 [ obstacle atMill ] ]
              Expect.equal (keys (opens there)) [ "open s1b2" ] "the setback"
          }

          test "a later part's place, found first, puts the parts before it behind the party; a known place does not" {
              let side =
                  { atMill with
                      Beats =
                          atMill.Beats
                          |> List.map (fun beat ->
                              if beat.Turn || beat.Key = (reward atMill).Key then
                                  beat
                              else
                                  { beat with Needs = [ CastKey "s1k9" ] }) }

              let found = story false side @ [ page 3 toMill ]
              Expect.equal (keys (opens found)) [ "past s1b1"; "past s1b2"; "open s1b3" ] "the climax, found first"

              // `ran`: whether the step after the page that found the mill ran.
              let back ran =
                  let found =
                      { page 3 toMill with
                          Arced = if ran then Some [] else None }

                  story false side
                  @ [ found
                      { page 4 [ PartyMoved(here, opened.Party) ] with
                          Arced = found.Arced }
                      page 5 [ PartyMoved(mill, opened.Party) ] ]

              Expect.isEmpty (opens (back true)) "a place they have been to is no find"

              Expect.equal
                  (keys (opens (back false)))
                  [ "past s1b1"; "past s1b2"; "open s1b3" ]
                  "but it is when the steps since were lost"
          }

          test "an open part's absent people are brought to its place once the party is there, not before" {
              let away = LocationId "far-barn"

              let side =
                  { binding "Pell" (Character tam) atMill with
                      Beats =
                          atMill.Beats
                          |> List.map (fun beat ->
                              if beat.Turn then { beat with Opened = Some 3 }
                              elif beat.Key = (reward atMill).Key then beat
                              else { beat with Reached = Some 3 }) }

              let at place =
                  Evolve.fold
                      (worldOf (story false side @ [ page 3 toMill ]))
                      [ LocationCreated
                            { opened.Locations[here] with
                                Id = away
                                Name = "Far Barn" }
                        CharacterMoved(tam, away)
                        PartyMoved(place, opened.Party) ]

              Expect.isEmpty (SideQuests.gathered (at here)) "elsewhere"
              let there = at mill
              Expect.isNone (line there) "someone is missing"
              Expect.equal (SideQuests.gathered there) [ CharacterMoved(tam, mill) ] "brought"
              let together = Evolve.fold there (SideQuests.gathered there)
              Expect.equal (line together) (Some "s1b3") "so its line is due"
              Expect.isEmpty (SideQuests.gathered together) "once"
          }

          test "a part with no place waits with whom it needs, not with the one who offered the job" {
              let needing keys (side: SideQuest) =
                  { side with
                      Beats =
                          side.Beats
                          |> List.map (fun beat ->
                              if beat.Key = (obstacle side).Key then { beat with Needs = keys } else beat) }

              let tamKey = withHandIn.Cast.Head.Key
              let pell = (withHandIn.Cast |> List.find (fun entry -> entry.Name = "Pell")).Key
              let withPell = withHandIn |> needing [ tamKey; pell ]
              Expect.isEmpty (opens (story false withPell)) "Tam is here, Pell is not"

              // Tam stands in for Pell.
              let met = withPell |> binding "Pell" (Character tam)
              let start = story false met
              let onward = page 3 []
              Expect.isEmpty (opens (start @ [ onward ])) "they stood by when the job was taken"

              let left = { page 3 away with Arced = Some [] }

              let home = page 4 [ PartyMoved(here, opened.Party) ]
              Expect.equal (keys (opens (start @ [ left; home ]))) [ "open s1b1" ] "the party came upon them"

              let alone = story false (withHandIn |> needing [ tamKey ])
              Expect.isEmpty (opens (alone @ [ onward ])) "nor the giver alone"
              Expect.equal (keys (opens (alone @ [ left; home ]))) [ "open s1b1" ] "back with them"
          } ]

let private servedTests =
    let job = Some withHandIn.Key
    let start = story false withHandIn
    let at (events: Event list) (pages: Page list) = Evolve.fold (worldOf pages) events

    testList
        "the story a page serves"
        [ test "the one that is here; the player's words where both are, or none" {
              let both = StoryArc.Unsure [ job; None ]
              Expect.equal (StoryArc.serves (worldOf start)) both "Tam and the cliff foot"
              Expect.equal (StoryArc.serves (at away start)) both "nothing of either"

              let withTam = away @ [ CharacterMoved(tam, LocationId "moor") ]
              Expect.equal (StoryArc.serves (at withTam start)) (StoryArc.Serves job) "Tam only"

              let noTam = [ CharacterMoved(tam, cave) ]
              Expect.equal (StoryArc.serves (at noTam start)) (StoryArc.Serves None) "the cliff foot only"
          }

          test "no job, or none open: the main story, and nothing is asked" {
              Expect.equal (StoryArc.serves opened) (StoryArc.Serves None) "none yet"
              let over = at [ SideQuestEnded(withHandIn.Key, Broken, 3) ] start
              Expect.equal (StoryArc.serves over) (StoryArc.Serves None) "over"
          }

          test "who travels with the party, and what they carry, says nothing" {
              let world = at away start

              let joined =
                  { world with
                      Party = world.Party @ [ tam ] }

              let along = Evolve.fold joined [ CharacterMoved(tam, LocationId "moor") ]
              Expect.equal (StoryArc.serves along) (StoryArc.Unsure [ job; None ]) "Tam has joined"
          }

          test "no count of pages takes the story away" {
              let gone = start @ [ page 3 away ] @ quiet 4 60
              Expect.equal (worldOf gone).Serving job "still the job"
              Expect.equal (StoryArc.serves (worldOf gone)) (StoryArc.Unsure [ job; None ]) "the words can change it"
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
                    EarnedOn = None }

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

          test "no revision for drift while a job is served" {
              let idle last = page 0 (setupEvents @ [ ArcDrafted arc; PlaceJudged(here, false) ]) :: quiet 1 last
              let eighth events = idle 7 @ [ page 8 (HooksSeeded(here, 1, hooks) :: taking @ events) ]
              Expect.equal (StoryArc.trigger (eighth [])) (Some(Drift 8)) "eight pages"
              Expect.isNone (StoryArc.trigger (eighth (SideQuests.drafted withHandIn 8))) "but a job is served"
          }

          test "a job never chases the party: sixteen idle pages in its own dangerous place push nothing (#334)" {
              let idle = story false withHandIn @ quiet 3 (2 * StoryArc.driftAfter + 3)
              Expect.isTrue (StoryArc.waits (worldOf idle)) "it waits"
              let opened = idle @ [ page 20 [ BeatOpened((obstacle withHandIn).Key, 20) ] ]
              Expect.isNone (StoryArc.comesHome (opened @ quiet 21 30)) "an open part is not brought to them"
          }

          test "the front's clock stands still, a long rest included; others tick" {
              let ticked (events: Event list) =
                  let notebook =
                      { DmNotebook.Empty with
                          Clocks = [ clock "Oriel's shipment"; clock "The tide" ] }

                  let rest: PlannedAction =
                      { Actor = CharacterId "mira"
                        Intent = "rest"
                        Kind = TakeRest LongRest }

                  let pages =
                      story false withHandIn
                      @ [ { page 3 (NotebookUpdated notebook :: events) with
                              Actions = [ rest ] } ]

                  (Notebook.advance pages Notebook.noAnswers).Clocks |> List.map _.Filled

              Expect.equal (ticked []) [ 0; 1 ] "waits"
              Expect.equal (ticked [ QuestServed(None, 3) ]) [ 1; 1 ] "the main story is served"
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

/// A story whose job was taken on page 2 and whose climax happened on page 5, with these events in words, the pay, and
/// what code then makes of it.
let private paying (pay: JobPay) (events: (int * Event list) list) (side: SideQuest) =
    let on number = events |> List.filter (fst >> (=) number) |> List.collect snd

    let pages =
        [ page 0 (setupEvents @ [ ArcDrafted arc; PlaceJudged(here, false) ])
          page 1 (HooksSeeded(here, 1, [ { hook with Pay = pay } ]) :: on 1)
          page 2 (taking @ SideQuests.drafted side 2 @ on 2)
          page 3 (on 3)
          { happened side 4 [ obstacle side; setback side ] with
              Events = on 4 }
          page 5 (on 5) ]

    let world = Evolve.fold (worldOf pages) (SideQuests.reached side 5 (climax side))
    let made = JobPayment.after pages world 5
    pages, Evolve.fold world made, made

let private owes id (cp: int) =
    PromiseMade
        { Id = PromiseId id
          From = tam
          Cp = cp
          Item = None
          For = "said in words"
          Made = world.Clock
          Open = true }

let private payTests =
    testList
        "pay"
        [ test "the table is whole gold for each party level, for the whole party" {
              let levels level =
                  { world with
                      Characters = world.Characters |> Map.map (fun _ who -> { who with Level = level }) }

              let row level = [ Unpaid; Small; Fair; Rich ] |> List.map (JobPayment.gold (levels level))
              Expect.equal (row 1) [ 0; 5; 15; 40 ] "level 1"
              Expect.equal (row 4) [ 0; 20; 60; 160 ] "level 4"

              for level in 1..20 do
                  Expect.isLessThanOrEqual
                      (JobPayment.gold (levels level) Rich * 100)
                      (PageLimit.limit (levels level))
                      $"one job's pay is within a page's limit at level {level}"
          }

          test "code promises the pay when the climax has happened, once" {
              let pages, owed, made = paying Fair [] withHandIn

              match made with
              | [ PromiseMade promise ] ->
                  Expect.equal (promise.From, promise.Cp, promise.Item) (tam, 1500, None) "Tam owes 15 gold"
              | other -> failtestf "one promise: %A" other

              Expect.isEmpty (JobPayment.after pages owed 5) "not twice on the page"
              Expect.isEmpty (JobPayment.after (pages @ [ page 6 [] ]) owed 6) "nor on the next"

              let running = worldOf pages
              Expect.isEmpty (JobPayment.after pages running 5) "nothing before the climax"
          }

          test "no promise from a place, from nobody, for no pay, or from a member of the party" {
              let none name (_, _, made) = Expect.isEmpty made name
              none "unpaid" (paying Unpaid [] withHandIn)
              none "no hand-in" (paying Fair [] noHandIn)

              none
                  "a notice board"
                  (paying
                      Fair
                      []
                      { withHandIn with
                          HandIn = Some(ContactPlace here) })

              let pages, _, _ = paying Fair [] withHandIn
              let world = Evolve.fold (worldOf pages) (SideQuests.reached withHandIn 5 (climax withHandIn))

              Expect.isEmpty
                  (JobPayment.after
                      pages
                      { world with
                          Party = tam :: world.Party }
                      5)
                  "a companion owes the party nothing new"

              match JobPayment.after (pages @ [ page 6 [] ]) world 6 with
              | [ PromiseMade promise ] -> Expect.equal promise.Cp 1500 "owed once they have left it"
              | other -> failtestf "one promise: %A" other
          }

          test "a sum agreed or paid in words stands, and code adds none" {
              let none name events =
                  let _, _, made = paying Fair events withHandIn
                  Expect.isEmpty made name

              let coin = GoldChanged(CharacterId "mira", 1500)
              none "agreed at the offer and still owed" [ 1, [ owes "old-tam-1" 2500 ] ]
              none "paid in advance" [ 1, [ owes "old-tam-1" 2500 ]; 3, [ coin; PromiseKept(PromiseId "old-tam-1") ] ]
              none "coin on the climax's page, with Tam there" [ 5, [ coin ] ]

              none
                  "coin on the page that finished the quest"
                  [ 4, [ coin; QuestEnded(QuestId "the-salt-mill", Completed "Pell is home.") ] ]

              let some name events =
                  let _, _, made = paying Fair events withHandIn
                  Expect.hasLength made 1 name

              some
                  "a debt paid before the job is no pay for it"
                  [ 1, [ owes "old-tam-1" 1500; PromiseKept(PromiseId "old-tam-1") ] ]

              some "coin found earlier" [ 3, [ coin ] ]

              some "coin on the climax's page, far from Tam" [ 5, [ PartyMoved(cave, world.Party); coin ] ]
          }

          test "a second job by the same person is owed its own pay" {
              let _, owed, _ = paying Fair [] withHandIn
              let first = JobPayment.promiseId tam withHandIn.Key
              let second = JobPayment.promiseId tam (SideKey "s2")
              Expect.notEqual first second "its own id"

              // The first job's pay handed over on the page that settles a second job.
              let paid = Evolve.fold owed [ PromiseKept first ]
              let pages, _, _ = paying Fair [ 5, [ PromiseKept first ] ] withHandIn

              let two =
                  { paid with
                      Sides =
                          paid.Sides
                          @ [ { withHandIn with
                                  Key = SideKey "s2"
                                  Stage = SideReturning 5 } ] }

              Expect.exists
                  (JobPayment.after pages two 5)
                  (function
                  | PromiseMade promise -> promise.Id = second
                  | _ -> false)
                  "the first job's pay is not this one's"
          }

          test "pay handed over ends the job; a quest that fails is owed nothing" {
              let pages, owed, _ = paying Fair [] withHandIn
              let id = JobPayment.promiseId tam withHandIn.Key
              let part = Evolve.fold owed [ PromisePaid(id, 500) ]
              Expect.isEmpty (JobPayment.after pages part 6) "a part is not all of it"
              let paid = Evolve.fold owed [ PromiseKept id ]
              let ended = JobPayment.after pages paid 6
              Expect.contains ended (SideQuestEnded(withHandIn.Key, Rewarded, 6)) "over"
              Expect.isEmpty (JobPayment.after pages (Evolve.fold paid ended) 7) "once"

              let failed = Evolve.fold owed [ QuestEnded(QuestId "the-salt-mill", Failed "Pell died.") ]
              let failed = Evolve.fold failed (SideQuests.after failed 6)
              Expect.equal (JobPayment.after pages failed 6) [ PromiseLapsed id ] "owed no more"

              let rewarded = Evolve.fold owed (SideQuests.reached withHandIn 6 (reward withHandIn))
              Expect.isEmpty (JobPayment.after pages rewarded 6) "thanked but not paid: still owed"
          } ]

[<Tests>]
let tests =
    testList "SideQuests" [ hookTests; draftTests; playTests; arrivalTests; servedTests; waitingTests; payTests ]
