/// Side quests (#227, docs/design/story-arc.md §15), on the fixture story (Mira and Bram at Cliff Foot, Old Tam and a
/// wolf with them, Ledge Cave above) and a hand-written job: Old Tam's nephew is held in the salt mill.
module RPGGen.Core.Tests.SideQuestTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private here = LocationId "cliff-foot"
let private cave = LocationId "ledge-cave"
let private tam = CharacterId "old-tam"

// ---------- A small main arc ----------

let private front timeBound : Front =
    { Name = "Oriel's shipment"
      Owner = None
      Wants = "to sell the bell"
      Steps = [ "one"; "two"; "three" ]
      Pace = ClockPace.Fast
      TimeBound = timeBound }

let private arc timeBound : Arc =
    { Throughline = "The bell is gone."
      Ending = "Will it ring again?"
      Opening =
        { Place = CastKey "k1"
          Situation = "The shrine is empty."
          Present = [] }
      Acts =
        [ { Number = 1
            Question = "Who took it?"
            Front = front timeBound
            Began = Some 0
            Ended = None
            Detailed = true } ]
      Beats = []
      Cast =
        [ { Key = CastKey "k1"
            Kind = CastPlace
            Name = "Cliff Foot"
            Role = "where the story begins"
            Wants = None
            Bound = Some(Location here, 0)
            Safe = true
            MayJoin = false } ]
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
      Holder = holder }

let private beat what needs : SideDraft.Beat =
    { What = what
      Lead = $"the way to: {what}"
      Needs = needs }

let private draft: SideDraft.Quest =
    { Shape = Rescue
      Cast =
        [ { Name = "Salt Mill"
            Kind = ArcDraft.Place
            Role = "a mill on the marsh"
            Wants = ""
            Safety = ArcDraft.Dangerous }
          { Name = "Pell"
            Kind = ArcDraft.Person
            Role = "Tam's nephew"
            Wants = "to go home"
            Safety = ArcDraft.Safe }
          { Name = "Extra"
            Kind = ArcDraft.Person
            Role = "nobody needs them"
            Wants = ""
            Safety = ArcDraft.Safe } ]
      Who = "Old Tam"
      Loses = "his only kin"
      Obstacle = beat "The mill's dogs are loose in the yard." [ "Salt Mill" ]
      Setback = beat "The mill floor gives way." [ "Salt Mill" ]
      Climax = beat "Pell is tied beside the grinding stone." [ "Salt Mill"; "Pell" ]
      HandIn = "Old Tam"
      Reward = beat "Tam gives up his boat's silver." [] }

let private opened = Evolve.fold world [ ArcDrafted(arc false); PlaceJudged(here, true) ]

let private hooks = SideQuests.ofHooks opened 1 { Hooks = [ hookDraft "The Salt Mill" "old-tam" ] }

let private hook = hooks.Head
let private taking = SideQuests.take opened (page 2 []) hook

let private sideOf (world: World) (draft: SideDraft.Quest) =
    let taken =
        { hook with
            Taken = Some(QuestId "the-salt-mill", 2) }

    SideQuests.ofQuest world 2 taken draft

let private withHandIn = Expect.wantOk (sideOf opened draft) "the draft passes"

let private noHandIn =
    Expect.wantOk (sideOf opened { draft with HandIn = StoryArc.nobody }) "passes with no hand-in"

/// The story up to the draft after page 2, in an unsafe place unless `safe`.
let private story safe timeBound (side: SideQuest) =
    [ page 0 (setupEvents @ [ ArcDrafted(arc timeBound); PlaceJudged(here, safe) ])
      page 1 [ HooksSeeded hooks ]
      page 2 (taking @ [ SideQuestDrafted side ]) ]

let private worldOf (pages: Page list) = Evolve.ofPages pages
let private sideIn (world: World) = world.Sides.Head

let private hookTests =
    testList
        "hooks"
        [ test "seeded in a safe place with nothing on offer, once an act" {
              Expect.isTrue (SideQuests.toSeed opened 1) "an empty hub"
              Expect.isFalse (SideQuests.toSeed world 1) "no arc"

              Expect.isFalse (SideQuests.toSeed (Evolve.fold opened [ PlaceJudged(here, false) ]) 1) "not a safe place"

              let seeded = Evolve.fold opened [ HooksSeeded hooks ]
              Expect.isFalse (SideQuests.toSeed seeded 2) "one is on offer"
              let away = Evolve.fold seeded [ CharacterMoved(tam, cave) ]
              Expect.isEmpty (SideQuests.offered away 3) "its holder left"
              Expect.isFalse (SideQuests.toSeed away 2) "written here in this act already"

              let nextAct =
                  Evolve.fold
                      away
                      [ ArcDrafted
                            { arc false with
                                Acts =
                                    [ { (arc false).Acts.Head with
                                          Began = Some 9 } ] } ]

              Expect.isTrue (SideQuests.toSeed nextAct 9) "a new act"
          }

          test "code keeps usable drafts: a title, a line, an able holder, two for the place and one for people" {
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

              let made = SideQuests.ofHooks opened 1 { Hooks = drafts }
              Expect.equal (made |> List.map _.Title) [ "One"; "Two"; "Four" ] "kept"
              Expect.equal (made |> List.map _.Key) [ HookKey "h1"; HookKey "h2"; HookKey "h3" ] "code's keys"
          }

          test "a hostile, dead or hidden person offers nothing" {
              let refused events =
                  Expect.isFalse
                      (SideQuests.holders (Evolve.fold opened events) |> List.contains (Character tam))
                      $"%A{events}"

              Expect.contains (SideQuests.holders opened) (Character tam) "Tam can"
              refused [ AttitudeChanged(tam, Hostile) ]
              refused [ LifeChanged(tam, Dead) ]
              refused [ TagSet(Character tam, "hidden") ]
          }

          test "taking a job: the quest the page started, or one made from the hook" {
              let own =
                  QuestStarted
                      { Id = QuestId "find-pell"
                        Title = "Find Pell"
                        Goal = "g"
                        Notes = []
                        Status = Active }

              Expect.equal
                  (SideQuests.take opened (page 2 [ own ]) hook)
                  [ HookTaken(hook.Key, QuestId "find-pell", 2) ]
                  "tied"

              let after = Evolve.fold opened (HooksSeeded hooks :: taking)
              Expect.equal after.Quests[QuestId "the-salt-mill"].Goal hook.Goal "made"
              Expect.equal after.Hooks.Head.Taken (Some(QuestId "the-salt-mill", 2)) "taken"

              let again = SideQuests.take after (page 3 []) hook
              Expect.contains again (HookTaken(hook.Key, QuestId "the-salt-mill-2", 3)) "an id of its own"
          }

          test
              "a job taken is drafted within three pages, else it stays an ordinary quest; no hook is on offer meanwhile" {
              let more =
                  { hook with
                      Key = HookKey "h2"
                      Title = "Another" }

              let taken = Evolve.fold opened (HooksSeeded(hooks @ [ more ]) :: taking)
              let key page = SideQuests.undrafted taken page |> Option.map _.Key
              Expect.equal [ key 2; key 4; key 5 ] [ Some hook.Key; Some hook.Key; None ] "pages 2 to 4"
              Expect.isEmpty (SideQuests.offered taken 5) "page 5 is shown while the draft is due"
              Expect.equal (SideQuests.offered taken 6 |> List.map _.Key) [ HookKey "h2" ] "then the other"
              let failed = Evolve.fold taken [ QuestEnded(QuestId "the-salt-mill", Failed "no") ]
              Expect.isNone (SideQuests.undrafted failed 3) "its quest is over"
              let drafted = Evolve.fold taken [ SideQuestDrafted withHandIn ]
              Expect.isEmpty (SideQuests.offered drafted 6) "none while one is in play"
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
              Expect.equal withHandIn.HandIn (Some(CastKey "s1k1")) "back to Tam"
              Expect.equal (List.last withHandIn.Beats).Needs [ CastKey "s1k1" ] "the reward waits for him"

              Expect.equal
                  withHandIn.Stakes
                  { Who = CastKey "s1k1"
                    Loses = "his only kin" }
                  "stakes"
          }

          test "refused: a hand-in never met, stakes on no one, an empty beat, a dead person, a shape used lately" {
              let refused (world: World) draft (words: string) =
                  let problems = Expect.wantError (sideOf world draft) words
                  Expect.isTrue (problems |> List.exists _.Contains(words)) $"%A{problems}"

              refused opened { draft with HandIn = "Pell" } "the party has met"
              refused opened { draft with HandIn = "Whoever" } "the party has met"
              refused opened { draft with Who = "Salt Mill" } "not a person"
              refused opened { draft with Climax = beat "" [] } "the climax is empty"
              refused (Evolve.fold opened [ LifeChanged(tam, Dead) ]) draft "Old Tam is dead"
              let after = Evolve.fold opened [ SideQuestDrafted withHandIn ]
              refused after draft "Rescue"
              Expect.equal (SideQuests.shapes after).Length 8 "one shape fewer"
          } ]

let private playTests =
    testList
        "in play"
        [ test "the beats open in order, each line due once its cast is here; unbound cast is offered" {
              let start = worldOf (story false false withHandIn)
              Expect.equal (SideQuests.due start |> List.map _.Name) [ "Salt Mill" ] "the mill is offered"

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

              let bound = SideQuests.bind made 3 events
              let mill = LocationId "salt-mill"

              Expect.equal
                  bound
                  [ SideCastBound(withHandIn.Key, CastKey "s1k2", Location mill, 3); PlaceJudged(mill, false) ]
                  "bound by name, with the writer's judgement"

              let known = Evolve.fold made bound
              Expect.isNone (SideQuests.nextTurn known) "the party is elsewhere"
              Expect.isNone (StoryArc.nextTurn known) "and the main arc has nothing of it"
              let there = Evolve.fold known [ PartyMoved(mill, known.Party) ]
              let part world = SideQuests.nextTurn world |> Option.map (snd >> _.Part)
              Expect.equal (part there) (Some SideObstacle) "at the mill"

              let happens world =
                  let side, beat = (SideQuests.nextTurn world).Value
                  Evolve.fold world (SideQuests.reached side beat 5)

              let second = happens there
              Expect.equal (part second) (Some SideSetback) "then the setback"
              let third = happens second
              Expect.equal (part third) (Some SideClimax) "then the climax"
              Expect.equal (SideQuests.due third |> List.map _.Name) [ "Pell" ] "Pell is offered with it"
              let settled = happens third
              Expect.equal (sideIn settled).Returning (Some 5) "the way back"
              Expect.isNone (World.sideRunning settled) "no longer in play"
              Expect.isNone (SideQuests.nextTurn settled) "Tam is at the cliff foot"
              let home = Evolve.fold settled [ PartyMoved(here, settled.Party) ]
              Expect.equal (part home) (Some SideReward) "before Tam"
              Expect.equal (sideIn (happens home)).Ended (Some(5, Rewarded)) "over"
          }

          test "with no hand-in the reward is simply next" {
              let start = worldOf (story false false noHandIn)
              let climax = Evolve.fold start (SideQuests.reached noHandIn noHandIn.Beats[2] 6)
              Expect.isSome (World.sideRunning climax) "still in play"
          }

          test "an idle side quest: brought to the party after 4 pages, left behind after 12, safe pages not counted" {
              // The mill is known and elsewhere, so the obstacle's line is not due.
              let bound =
                  { withHandIn with
                      Cast =
                          withHandIn.Cast
                          |> List.map (fun entry ->
                              if entry.Name = "Salt Mill" then
                                  { entry with
                                      Bound = Some(Location cave, 2) }
                              else
                                  entry) }

              let after safe last = SideQuests.after (story safe false bound @ quiet 3 last)
              Expect.isEmpty (after false 5) "three pages"
              Expect.equal (after false 6) [ SideBeatPushed(bound.Key, SideObstacle, 6) ] "four"
              Expect.isEmpty (after true 20) "never from a safe place"
              Expect.equal (after false 14) [ SideQuestEnded(bound.Key, LeftBehind, 14) ] "twelve"

              let pushed =
                  story false false bound
                  @ quiet 3 5
                  @ [ page 6 [ SideBeatPushed(bound.Key, SideObstacle, 6) ] ]
                  @ quiet 7 13

              Expect.isEmpty (SideQuests.after pushed) "pushed once"
              Expect.equal (SideQuests.idle pushed) 11 "a push is not progress"
              Expect.isSome (SideQuests.nextTurn (worldOf pushed)) "its line comes anywhere"

              let moved = pushed @ [ page 14 [ SideBeatReached(bound.Key, SideObstacle, 14) ]; page 15 [] ]
              Expect.equal (SideQuests.idle moved) 1 "a beat is"
              let round = story false false bound @ quiet 3 13 @ [ { page 14 [] with Round = Some 1 } ]
              Expect.isEmpty (SideQuests.after round) "nothing after a fight round"
          }

          test "it ends with its quest; completed with a hand-in, the reward still waits" {
              let ends side status =
                  SideQuests.after (story false false side @ [ page 3 [ QuestEnded(side.Quest, status) ] ])

              Expect.equal (ends withHandIn (Failed "x")) [ SideQuestEnded(withHandIn.Key, QuestOver, 3) ] "failed"
              Expect.equal (ends withHandIn (Completed "x")) [ SideQuestReturning(withHandIn.Key, 3) ] "the way back"
              Expect.equal (ends noHandIn (Completed "x")) [ SideQuestEnded(noHandIn.Key, QuestOver, 3) ] "done"

              let climaxToo =
                  story false false withHandIn
                  @ [ page
                          3
                          (QuestEnded(withHandIn.Quest, Completed "x")
                           :: SideQuests.reached withHandIn withHandIn.Beats[2] 3) ]

              Expect.isEmpty (SideQuests.after climaxToo) "the same page's climax counts once"
          }

          test
              "a guardian killed in a fight is an obstacle behind the party; a dead quarry is never brought, nor breaks it" {
              let wolf = world.Characters.Values |> Seq.find (fun who -> who.Name = "Wolf") |> _.Id

              // The wolf is the obstacle (`climaxToo`: and what the climax needs).
              let hunt climaxToo =
                  { withHandIn with
                      Cast =
                          withHandIn.Cast
                          |> List.map (fun entry ->
                              if entry.Name = "Pell" then
                                  { entry with
                                      Bound = Some(Character wolf, 2) }
                              else
                                  entry)
                      Beats =
                          withHandIn.Beats
                          |> List.map (fun beat ->
                              if beat.Part.IsSideObstacle || (climaxToo && beat.Part.IsSideClimax) then
                                  { beat with Needs = [ CastKey "s1k3" ] }
                              else
                                  { beat with
                                      Needs = beat.Needs |> List.filter ((<>) (CastKey "s1k3")) }) }

              let killed extra =
                  { page 3 (LifeChanged(wolf, Dead) :: extra) with
                      Round = Some 1 }

              Expect.equal
                  (SideQuests.after (story false false (hunt false) @ [ killed [] ]))
                  [ SideBeatReached(withHandIn.Key, SideObstacle, 3) ]
                  "past it, on a round page"

              Expect.equal
                  (SideQuests.after (
                      story false false (hunt true) @ [ killed [ QuestEnded(withHandIn.Quest, Completed "x") ] ]
                  ))
                  [ SideQuestReturning(withHandIn.Key, 3) ]
                  "the beast is dead and the quest done: the reward waits"

              let past =
                  { page 3 [ LifeChanged(wolf, Dead) ] with
                      Arced =
                          Some
                              [ SideBeatReached(withHandIn.Key, SideObstacle, 3)
                                SideBeatReached(withHandIn.Key, SideSetback, 3) ] }

              Expect.isEmpty
                  (SideQuests.after (story false false (hunt true) @ past :: quiet 4 8))
                  "no dead beast is brought"
          }

          test "it breaks when whom the party returns to is dead" {
              let dies events =
                  SideQuests.after (story false false withHandIn @ [ page 3 (events @ [ LifeChanged(tam, Dead) ]) ])

              Expect.equal (dies []) [ SideQuestEnded(withHandIn.Key, Broken, 3) ] "no one to return to"

              let without = story false false noHandIn @ [ page 3 [ LifeChanged(tam, Dead) ] ]
              Expect.isEmpty (SideQuests.after without) "Tam is not needed again"
          } ]

let private waitingTests =
    testList
        "the main arc waits"
        [ test "drift neither grows nor breaks while a side quest is in play, and moves again on the way back" {
              let start = story false false withHandIn
              Expect.equal (StoryArc.drift start[..1]) 1 "page 1"
              let during = start @ quiet 3 9
              Expect.equal (StoryArc.drift during) 1 "still one"
              Expect.isNone (StoryArc.trigger during) "no revision"
              let back = during @ [ page 10 [ SideQuestReturning(withHandIn.Key, 10) ]; page 11 [] ]
              Expect.equal (StoryArc.drift back) 3 "pages 1, 10 and 11"
          }

          test "the front's clock stands still, a long rest included, unless it is time-bound; others tick" {
              let ticked timeBound (events: Event list) =
                  let notebook =
                      { DmNotebook.Empty with
                          Clocks = [ clock "Oriel's shipment"; clock "The tide" ] }

                  let rest: PlannedAction =
                      { Actor = CharacterId "mira"
                        Intent = "rest"
                        Kind = TakeRest LongRest }

                  let pages =
                      story false timeBound withHandIn
                      @ [ { page 3 (NotebookUpdated notebook :: events) with
                              Actions = [ rest ] } ]

                  (Notebook.advance pages Notebook.noAnswers).Clocks |> List.map _.Filled

              Expect.equal (ticked false []) [ 0; 1 ] "waits"
              Expect.equal (ticked true []) [ 1; 1 ] "time-bound"
              Expect.equal (ticked false [ SideQuestReturning(withHandIn.Key, 3) ]) [ 1; 1 ] "on the way back"
          }

          test "a fold of the whole life keeps the invariants" {
              let pages = story false false withHandIn
              Expect.isEmpty (Invariants.check (worldOf pages[..1]) (worldOf pages)) "none broken"

              let second = Evolve.fold (worldOf pages) [ SideQuestDrafted { withHandIn with Key = SideKey "s2" } ]

              Expect.contains (Invariants.check (worldOf pages) second) "two side quests in play" "caught"
          } ]

[<Tests>]
let tests = testList "SideQuests" [ hookTests; draftTests; playTests; waitingTests ]
