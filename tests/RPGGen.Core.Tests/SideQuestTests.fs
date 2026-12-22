/// Side quests (#227, docs/design/story-arc.md §15), on the fixture story (Mira and Bram at Cliff Foot, Old Tam and a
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
      Lost = None
      SetPiece = None }

let private castEntry key kind name bound : CastEntry =
    { Key = CastKey key
      Kind = kind
      Name = name
      Role = "a part"
      Wants = None
      Bound = bound
      Safe = false
      MayJoin = false }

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

let private opened = Evolve.fold world [ ArcDrafted arc; PlaceJudged(here, true) ]

let private hooks = SideQuests.ofHooks opened { Hooks = [ hookDraft "The Salt Mill" "old-tam" ] }

let private hook = hooks.Head
let private taking = SideQuests.take opened (page 2 []) hook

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
      page 2 (taking @ [ SideQuestDrafted side ]) ]

let private worldOf (pages: Page list) = Evolve.ofPages pages
let private sideIn (world: World) = world.Sides.Head

/// `side` with one cast entry already bound.
let private binding name entity (side: SideQuest) =
    { side with
        Cast =
            side.Cast
            |> List.map (fun entry -> if entry.Name = name then { entry with Bound = Some(entity, 2) } else entry) }

/// The page of a side beat that happened, as the plot step records it.
let private happened (side: SideQuest) number parts =
    { page number [] with
        Arced = Some(parts |> List.collect (fun part -> SideQuests.reached side part number)) }

let private hookTests =
    testList
        "hooks"
        [ test "seeded in a safe place with nothing on offer, once an act" {
              Expect.isTrue (SideQuests.toSeed opened 1) "an empty hub"
              Expect.isFalse (SideQuests.toSeed world 1) "no arc"

              Expect.isFalse (SideQuests.toSeed (Evolve.fold opened [ PlaceJudged(here, false) ]) 1) "not a safe place"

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

              let made = SideQuests.ofHooks opened { Hooks = drafts }
              Expect.equal (made |> List.map _.Title) [ "One"; "Two"; "Four" ] "kept"
              Expect.equal (made |> List.map _.Key) [ HookKey "h1"; HookKey "h2"; HookKey "h3" ] "code's keys"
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

              let after = Evolve.fold opened (HooksSeeded(here, 1, hooks) :: taking)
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

              let taken = Evolve.fold opened (HooksSeeded(here, 1, hooks @ [ more ]) :: taking)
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
              Expect.equal withHandIn.HandIn (Some(ContactPerson tam)) "back to Tam"
              Expect.equal withHandIn.Reward.Needs [ CastKey "s1k1" ] "the reward waits for him"

              Expect.equal
                  withHandIn.Stakes
                  { Who = CastKey "s1k1"
                    Loses = "his only kin" }
                  "stakes"
          }

          test "refused: a hand-in never seen, stakes on no one, an empty beat, a dead person" {
              let refused before draft (words: string) =
                  let problems = Expect.wantError (sideOf before draft) words
                  Expect.isTrue (problems |> List.exists _.Contains(words)) $"%A{problems}"

              refused [] { draft with HandIn = "Pell" } "the party has seen"
              refused [] { draft with HandIn = "Whoever" } "the party has seen"
              refused [] { draft with Who = "Salt Mill" } "not a person"
              refused [] { draft with Climax = beat "" [] } "the climax is empty"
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
                                Kind = ArcDraft.Place
                                Role = "where Pell's kin wait"
                                Wants = ""
                                Safety = ArcDraft.Safe } ]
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
                                Kind = ArcDraft.Person
                                Role = "the quarry"
                                Wants = ""
                                Safety = ArcDraft.Dangerous } ]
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
        [ test "the beats open in order, each line due once its cast is here; unbound cast is offered" {
              let start = worldOf (story false withHandIn)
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

              Expect.equal
                  (StoryArc.nextTurn known |> Option.map _.Key)
                  (Some(BeatKey "a2"))
                  "the main beat is still open here"

              let there = Evolve.fold known [ PartyMoved(mill, known.Party) ]
              let part world = SideQuests.nextTurn world |> Option.map (fun (_, part, _) -> part)
              Expect.equal (part there) (Some SideObstacle) "at the mill"
              Expect.isNone (StoryArc.nextTurn there) "where the main beat is not"

              let happens world =
                  let side, part, _ = (SideQuests.nextTurn world).Value
                  Evolve.fold world (SideQuests.reached side part 5)

              let second = happens there
              Expect.equal (part second) (Some SideSetback) "then the setback"
              let third = happens second
              Expect.equal (part third) (Some SideClimax) "then the climax"
              Expect.equal (SideQuests.due third |> List.map _.Name) [ "Pell" ] "Pell is offered with it"
              let settled = happens third
              Expect.equal (sideIn settled).Stage (SideReturning 5) "the way back"
              Expect.isNone (World.sideRunning settled) "no longer in play"
              Expect.isNone (SideQuests.nextTurn settled) "Tam is at the cliff foot"
              let home = Evolve.fold settled [ PartyMoved(here, settled.Party) ]
              Expect.equal (part home) (Some SideReward) "before Tam"
              Expect.equal (sideIn (happens home)).Stage (SideEnded(5, Rewarded)) "over"
          }

          test "with no hand-in the reward is simply next" {
              let start = worldOf (story false noHandIn)

              let climax =
                  Evolve.fold
                      start
                      ([ SideObstacle; SideSetback; SideClimax ]
                       |> List.collect (fun part -> SideQuests.reached noHandIn part 6))

              Expect.isSome (World.sideRunning climax) "still in play"

              Expect.equal
                  (SideQuests.nextTurn climax |> Option.map (fun (_, part, _) -> part))
                  (Some SideReward)
                  "the reward is due"
          }

          test "an idle side quest is left behind after 12 pages, safe pages and rounds not counted" {
              let after safe last = SideQuests.after (story safe withHandIn @ quiet 3 last)
              Expect.isEmpty (after false 13) "eleven pages"
              Expect.equal (after false 14) [ SideQuestEnded(withHandIn.Key, LeftBehind, 14) ] "twelve"
              Expect.isEmpty (after true 20) "never from a safe place"

              let moved =
                  story false withHandIn @ quiet 3 13 @ [ happened withHandIn 14 [ SideObstacle ]; page 15 [] ]

              Expect.equal (SideQuests.idle moved) 1 "a beat is progress"
              let round = story false withHandIn @ quiet 3 13 @ [ { page 14 [] with Round = Some 1 } ]
              Expect.isEmpty (SideQuests.after round) "nothing after a fight round"
          }

          test "it ends with its quest; completed with a hand-in, the reward still waits" {
              let ends side status = SideQuests.after (story false side @ [ page 3 [ QuestEnded(side.Quest, status) ] ])

              Expect.equal (ends withHandIn (Failed "x")) [ SideQuestEnded(withHandIn.Key, QuestOver, 3) ] "failed"
              Expect.equal (ends withHandIn (Completed "x")) [ SideQuestReturning(withHandIn.Key, 3) ] "the way back"
              Expect.equal (ends noHandIn (Completed "x")) [ SideQuestEnded(noHandIn.Key, QuestOver, 3) ] "done"

              let climaxToo =
                  story false withHandIn
                  @ [ { happened withHandIn 3 [ SideObstacle; SideSetback; SideClimax ] with
                          Events = [ QuestEnded(withHandIn.Quest, Completed "x") ] } ]

              Expect.isEmpty (SideQuests.after climaxToo) "the same page's climax counts once"
          }

          test "a job completed or failed on a page whose step was lost is settled after the next page" {
              let later side status =
                  SideQuests.after (story false side @ [ page 3 [ QuestEnded(side.Quest, status) ]; page 4 [] ])

              Expect.equal (later withHandIn (Failed "x")) [ SideQuestEnded(withHandIn.Key, QuestOver, 4) ] "failed"
              Expect.equal (later withHandIn (Completed "x")) [ SideQuestReturning(withHandIn.Key, 4) ] "completed"
          }

          test "the quest completed after the climax, away from the giver, leaves the reward waiting" {
              let back =
                  story false withHandIn
                  @ [ happened withHandIn 3 [ SideObstacle; SideSetback; SideClimax ]
                      page 4 [ PartyMoved(cave, opened.Party); QuestEnded(withHandIn.Quest, Completed "x") ] ]

              Expect.isEmpty (SideQuests.after back) "nothing ends"
              let home = back @ [ page 5 [ PartyMoved(here, opened.Party) ] ]

              Expect.equal
                  (SideQuests.nextTurn (worldOf home) |> Option.map (fun (_, part, _) -> part))
                  (Some SideReward)
                  "due before Tam"

              let failed = back @ [ page 5 [ QuestEnded(withHandIn.Quest, Failed "x") ] ]
              Expect.equal (SideQuests.after failed) [ SideQuestEnded(withHandIn.Key, QuestOver, 5) ] "failed after all"
          }

          test "a reward that can no longer happen ends it at once, once only the reward is left" {
              let pays =
                  { binding "Pell" (Character wolf) noHandIn with
                      Reward =
                          { noHandIn.Reward with
                              Needs = [ CastKey "s1k3" ] }
                      Climax = { noHandIn.Climax with Needs = [] } }

              let dies = page 4 [ LifeChanged(wolf, Dead) ]
              let settled = happened pays 3 [ SideObstacle; SideSetback; SideClimax ]

              Expect.equal
                  (SideQuests.after (story false pays @ [ settled; dies ]))
                  [ SideQuestEnded(pays.Key, Broken, 4) ]
                  "never reached, and over"

              Expect.isEmpty
                  (SideQuests.after (story false pays @ [ page 3 []; dies ]))
                  "the job itself can still be done"
          }

          test
              "a guardian killed in a fight is an obstacle behind the party; a dead quarry is never brought, nor breaks it" {
              // The wolf is the obstacle (`climaxToo`: and what the climax needs).
              let hunt climaxToo =
                  { binding "Pell" (Character wolf) withHandIn with
                      Obstacle =
                          { withHandIn.Obstacle with
                              Needs = [ CastKey "s1k3" ] }
                      Climax =
                          { withHandIn.Climax with
                              Needs = if climaxToo then [ CastKey "s1k3" ] else [] } }

              let killed extra =
                  { page 3 (LifeChanged(wolf, Dead) :: extra) with
                      Round = Some 1 }

              Expect.equal
                  (SideQuests.after (story false (hunt false) @ [ killed [] ]))
                  [ SideBeatReached(withHandIn.Key, SideObstacle, 3) ]
                  "past it, on a round page"

              Expect.equal
                  (SideQuests.after (
                      story false (hunt true) @ [ killed [ QuestEnded(withHandIn.Quest, Completed "x") ] ]
                  ))
                  [ SideQuestReturning(withHandIn.Key, 3) ]
                  "the beast is dead and the quest done: the reward waits"

              let past =
                  { happened withHandIn 3 [ SideObstacle; SideSetback ] with
                      Events = [ LifeChanged(wolf, Dead) ] }

              Expect.isEmpty (SideQuests.after (story false (hunt true) @ past :: quiet 4 8)) "the climax waits"
              Expect.isNone (SideQuests.nextTurn (worldOf (story false (hunt true) @ [ past ]))) "and is not due"
          }

          test "it breaks when whom the party returns to is dead" {
              let dies events =
                  SideQuests.after (story false withHandIn @ [ page 3 (events @ [ LifeChanged(tam, Dead) ]) ])

              Expect.equal (dies []) [ SideQuestEnded(withHandIn.Key, Broken, 3) ] "no one to return to"

              let without = story false noHandIn @ [ page 3 [ LifeChanged(tam, Dead) ] ]
              Expect.isEmpty (SideQuests.after without) "Tam is not needed again"
          }

          test "an act that ends in mid-quest changes nothing for the job; the book's last turn stops it" {
              let mid = binding "Salt Mill" (Location here) withHandIn

              let actOver =
                  story false mid
                  @ [ { page 3 [] with
                          Arced = Some(StoryArc.reached arc 3 arc.Beats.Head) } ]

              let world = worldOf actOver
              Expect.equal (StoryArc.current world.Arc.Value |> Option.map _.Number) (Some 2) "act 2"
              Expect.equal (World.waitingFront world) (Some "The sale") "the new act's front waits"
              Expect.isEmpty (SideQuests.after actOver) "it goes on"

              Expect.equal
                  (SideQuests.nextTurn world |> Option.map (fun (_, part, _) -> part))
                  (Some SideObstacle)
                  "its line is still due"

              let last =
                  actOver
                  @ [ { page 4 [] with
                          Arced = Some [ ActEnded(2, 4) ] } ]

              let ending = worldOf last
              Expect.isTrue (StoryArc.closing ending) "the next page closes the book"
              Expect.isNone (SideQuests.nextTurn ending) "no line"
              Expect.isEmpty (SideQuests.due ending) "no cast"
              Expect.isEmpty (SideQuests.after (last @ quiet 5 20)) "not left behind either"

              let failed = last @ [ page 5 [ QuestEnded(mid.Quest, Failed "x") ] ]
              Expect.equal (SideQuests.after failed) [ SideQuestEnded(mid.Key, QuestOver, 5) ] "its quest still ends it"
          } ]

let private waitingTests =
    testList
        "the main arc waits"
        [ test "drift neither grows nor breaks while a side quest is in play, and moves again on the way back" {
              let start = story false withHandIn
              Expect.equal (StoryArc.drift start) 2 "pages 1 and 2: the draft came after page 2"
              let during = start @ quiet 3 9
              Expect.equal (StoryArc.drift during) 2 "still two"

              let back =
                  during
                  @ [ { page 10 [] with
                          Arced = Some [ SideQuestReturning(withHandIn.Key, 10) ] } ]

              Expect.equal (StoryArc.drift back) 2 "page 10 was played with it in play, whenever it ended"
              Expect.equal (StoryArc.drift (back @ [ page 11 [] ])) 3 "page 11"
          }

          test "a set piece is not faced while a side quest is in play (#275)" {
              let there = RPGGen.Eval.SetPieceFixtures.atChoir world
              Expect.isSome (StoryArc.facing there) "faced"

              let during =
                  { there with
                      Sides = (worldOf (story false withHandIn)).Sides }

              Expect.isNone (StoryArc.facing during) "not while a job is in play"
          }

          test "no revision for drift while a side quest is in play" {
              let idle last = page 0 (setupEvents @ [ ArcDrafted arc; PlaceJudged(here, false) ]) :: quiet 1 last

              let eighth events = idle 7 @ [ page 8 (HooksSeeded(here, 1, hooks) :: taking @ events) ]

              Expect.equal (StoryArc.trigger (eighth [])) (Some(Drift 8)) "eight pages"
              Expect.isNone (StoryArc.trigger (eighth [ SideQuestDrafted withHandIn ])) "but one is in play"
          }

          test "a main beat that happens during a side quest breaks the run" {
              let during =
                  story false withHandIn
                  @ [ { page 3 [] with
                          Arced = Some [ BeatReached(BeatKey "a2", 3) ] }
                      page 4 [] ]

              Expect.equal (StoryArc.drift during) 0 "pages 1 and 2 are forgotten"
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
              Expect.equal (ticked [ SideQuestReturning(withHandIn.Key, 3) ]) [ 1; 1 ] "on the way back"
          }

          test "a fold of the whole life keeps the invariants" {
              let pages = story false withHandIn
              Expect.isEmpty (Invariants.check (worldOf pages[..1]) (worldOf pages)) "none broken"

              let second = Evolve.fold (worldOf pages) [ SideQuestDrafted { withHandIn with Key = SideKey "s2" } ]

              Expect.contains (Invariants.check (worldOf pages) second) "two side quests in play" "caught"
          } ]

[<Tests>]
let tests = testList "SideQuests" [ hookTests; draftTests; playTests; waitingTests ]
