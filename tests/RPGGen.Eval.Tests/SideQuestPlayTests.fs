/// Side quests through the real plot step (#272, docs/design/side-quests-in-play.md section 8, marks C2 and C3): a
/// hand-written draft for each frozen situation (side-drafts.json), a party that goes where the open beat asks, and a
/// fake model that says yes to every clue and beat it is asked about. No model, no dice.
module RPGGen.Eval.Tests.SideQuestPlayTests

open System.IO
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private situations =
    lazy (SideQuestSet.load (Path.Combine(Context.repoRoot, "evals", "side-quests", "situations.json")))

let private drafts =
    lazy
        (File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "side-drafts.json"))
         |> Json.deserialize<Map<string, SideDraft.Quest>>
         |> Result.defaultWith failwith)

let private page number events arced : Page =
    { Number = number
      Input = "on we go"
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
      Arced = Some arced
      Interpreted = None
      Cast = None
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = "It happens."
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

/// The plotter with these answers. It writes one secret and one clock when asked, as in play, so the notebook's places
/// are contested; the arc is never revised. `asked` is given each question.
let private listening (asked: string -> unit) (yes: string -> bool) : PlotStep.Plotter =
    let refused _ = Task.FromResult(Error "not asked for here")

    { Odds =
        fun agent _ question _ ->
            asked (question [ "YES"; "NO" ])
            let odds = if yes agent then Map [ "YES", 1.0; "NO", 0.0 ] else Map [ "YES", 0.0; "NO", 1.0 ]
            Task.FromResult [ Some odds; Some odds ]
      Plan =
        fun _ _ _ ->
            Task.FromResult(
                Ok(
                    { Secrets =
                        [ { Truth = "The plotter's own truth."
                            Clues = [ { Clue = "one"; Where = Anywhere "" }; { Clue = "two"; Where = Anywhere "" } ] } ]
                      Clocks = []
                      Scene = { Question = "What now?"; Endings = [] } }
                    : Plot.Plan
                )
            )
      Scene = fun _ _ -> Task.FromResult(Ok({ Scene = { Question = "What now?"; Endings = [] } }: Plot.NextScene))
      Arc =
        Some
            { Places = fun _ _ -> refused ()
              Spine = fun _ _ -> refused ()
              Detail = fun _ _ _ -> refused ()
              Routes = fun _ _ _ _ -> refused ()
              Happenings = fun _ _ -> Task.FromResult(Error "none drafted")
              Belief = fun _ _ _ _ -> Task.FromResult(Error "none drafted")
              Revise = fun _ _ _ -> refused ()
              Odds = fun _ _ _ _ -> Task.FromResult []
              Hooks = None
              Noted = ignore }
      Looks = None }

let private plotter = listening ignore

/// The pages with one more, played: its events, then the plot step's.
let private play (calls: PlotStep.Plotter) (pages: Page list) (events: Event list) =
    let next = page pages.Length events []

    let result =
        (PlotStep.plotStep calls (pages @ [ next ]) CancellationToken.None).GetAwaiter().GetResult()

    pages
    @ [ { next with
            Arced = Some result.Arc
            Plotted = result.Notebook } ]

/// The page's events that take the party to `entity`, if it is somewhere else.
let private toward (world: World) (entity: EntityRef) : Event list =
    let place =
        match entity with
        | Location id -> Some id
        | Character id -> World.tryCharacter id world |> Option.map _.Location
        | Item id ->
            World.tryItem id world
            |> Option.bind (fun item ->
                match item.Holder with
                | InLocation place -> Some place
                | HeldBy id -> World.tryCharacter id world |> Option.map _.Location
                | InContainer _ -> None)
        | _ -> None

    match place with
    | Some place when place <> world.PartyLocation -> [ PartyMoved(place, world.Party) ]
    | _ -> []

/// What the page brings in because the note offers it: every due cast entry, by its exact name.
let private made (world: World) : Event list =
    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let ops =
        StoryArc.due world
        |> List.map (fun entry ->
            match entry.Kind with
            | CastPerson
            | CastCreature ->
                CreateCharacter
                    { Name = entry.Name
                      Pronouns = None
                      Concept = entry.Role
                      Visual = entry.Role
                      Description = entry.Role
                      StatBlock = None
                      Attitude = Indifferent
                      Place = Place "here"
                      Carrying = [] }
            | CastPlace ->
                CreateLocation
                    { Name = entry.Name
                      Description = entry.Role
                      Visual = entry.Role
                      ConnectTo = Some(Place "here")
                      WayThere = "a path"
                      WayBack = "the path back"
                      PartyEntersNow = false }
            | CastThing ->
                CreateItem
                    { Name = entry.Name
                      Description = entry.Role
                      Category = ItemCategory.Gear
                      SrdKey = None
                      ValueCp = None
                      Destination = Destination "here"
                      Quantity = 1 })

    let _, events, rejected = Decide.applyOps context world ops
    Expect.isEmpty rejected "every due entry can be made"
    events

/// A willing party's next page: it makes what is due, brings the open beat's things and people together at its place, or
/// goes to where a clue it has not found is. When the main story is served in mid-job, it goes to where the job's next
/// beat is.
let private willing (world: World) : Event list =
    let left = world.Sides |> List.tryFind (fun side -> world.Serving.IsNone && not side.Stage.IsSideEnded)

    match StoryArc.serving world, StoryArc.aim world with
    | _ when left.IsSome ->
        let side = left.Value
        let needs = World.sideAim side |> Option.map _.Needs |> Option.defaultValue []

        side.Cast
        |> List.filter (fun entry -> List.contains entry.Key needs)
        |> List.tryPick StoryArc.entityOf
        |> Option.map (toward world)
        |> Option.defaultValue []
    | Some thread, Some beat ->
        let bound keys =
            thread.Cast
            |> List.filter (fun entry -> List.contains entry.Key keys)
            |> List.choose StoryArc.entityOf

        if beat.Opened.IsSome then
            // People and things come along to the beat's place; without one, the party goes to the first of them.
            let places, others = bound beat.Needs |> List.partition _.IsLocation

            let moved = places @ others |> List.tryHead |> Option.map (toward world) |> Option.defaultValue []

            let there = (Evolve.fold world moved).PartyLocation

            moved
            @ (others
               |> List.choose (fun entity ->
                   match entity with
                   | Character id -> Some(CharacterMoved(id, there))
                   | Item id -> Some(ItemTransferred(id, InLocation there))
                   | _ -> None))
            |> fun moved -> moved @ made (Evolve.fold world moved)
        else
            let unfound =
                StoryArc.secretOf world.Notebook beat
                |> Option.map _.Clues
                |> Option.defaultValue []
                |> List.filter _.FoundOn.IsNone

            unfound
            |> List.tryPick (fun clue ->
                match clue.Site with
                | WithPerson id -> Some(Character id)
                | AtPlace id -> Some(Location id)
                | OnThing id -> Some(Item id)
                | Anywhere _ -> None)
            |> Option.map (toward world)
            |> Option.defaultValue []
    | _ -> []

/// The party has been to the far field already: a turning point with no place is told at the first place new to them
/// (#335), and these tests take the party away without meaning that.
let private opening (situation: SideQuestSet.Situation) =
    let events = SideQuestSet.opening situation
    let world = Evolve.fold Evolve.empty events

    let been =
        [ LocationCreated
              { Id = LocationId "far-field"
                Name = "Far Field"
                Description = "an empty field"
                Visual = "an empty field"
                Exits = []
                Tags = Set.empty }
          PartyMoved(LocationId "far-field", world.Party)
          PartyMoved(world.PartyLocation, world.Party) ]

    [ page 0 (events @ been) [] ]

/// `start` and the pages on which these jobs were taken and drafted, the last of them served.
let private takenAfter (start: Page list) (situation: SideQuestSet.Situation) (jobs: SideDraft.Quest list) =
    jobs
    |> List.fold
        (fun (pages: Page list, number) draft ->
            let world = Evolve.ofPages pages

            let hook =
                { SideQuestSet.hook world situation with
                    Title = $"{situation.Job.Title} {number}" }

            let seeded =
                pages @ [ page pages.Length [] [ HooksSeeded(world.PartyLocation, pages.Length, [ hook ]) ] ]

            let number' = seeded.Length
            let quest = QuestId $"job-{number}"

            let taking =
                [ QuestStarted
                      { Id = quest
                        Title = hook.Title
                        Goal = hook.Goal
                        Notes = []
                        Status = Active }
                  HookTaken(hook.Key, quest, number') ]

            let known = seeded @ [ page number' taking [] ]
            let taken = (Evolve.ofPages known).Hooks |> List.last

            let side = Expect.wantOk (SideQuests.ofQuest known taken draft) $"{situation.Key}: the draft passes"

            seeded @ [ page number' taking (SideQuests.drafted side number') ], number + 1)
        (start, 1)
    |> fst

let private taken situation = takenAfter (opening situation) situation

let private events (pages: Page list) = pages |> List.collect (fun page -> page.Arced |> Option.defaultValue [])

let private yesTo (agents: string list) (agent: string) = List.contains agent agents

/// Every line the note may hold because of a story: its beats' words, its clues and the names it may bring in.
let private wordsOf (cast: CastEntry list) (beats: Beat list) =
    [ for beat in beats do
          beat.What

          // The reward has no clue, so no lead.
          if beat.Lead <> "" then
              beat.Lead

          for route in beat.Routes do
              route.Text
      for entry in cast do
          $"(use this exact name): {entry.Name}, {entry.Role}" ]

let private sideIn (index: int) (pages: Page list) = (Evolve.ofPages pages).Sides[index]

let private noteOf (pages: Page list) = NotebookPrompts.notebookNote (Evolve.ofPages pages) pages false

/// The side quests (by place in the world) whose words are in the next page's note.
let private toldIn (pages: Page list) =
    let note = noteOf pages

    (Evolve.ofPages pages).Sides
    |> List.indexed
    |> List.filter (fun (_, side) -> wordsOf side.Cast side.Beats |> List.exists note.Contains)
    |> List.map fst

/// A willing party plays the first job until `stop`, or for 60 pages.
[<TailCall>]
let rec private playUntil (stop: Page list -> bool) (pages: Page list) =
    if stop pages || pages.Length > 60 then
        pages
    else
        let next = play (plotter (yesTo [ "cluecheck"; "beatcheck" ])) pages (willing (Evolve.ofPages pages))
        playUntil stop next

let private oneJob (situation: SideQuestSet.Situation) = [ drafts.Value[situation.Key] ]

let private whole (situation: SideQuestSet.Situation) =
    taken situation (oneJob situation) |> playUntil (fun pages -> (sideIn 0 pages).Stage.IsSideEnded)

let private elsewhere = LocationId "far-field"

/// A place with nothing of any story in it.
let private faraway (world: World) = [ PartyMoved(elsewhere, world.Party) ]

let private never = plotter (fun _ -> false)

let private quiet count pages = Seq.fold (fun pages _ -> play never pages []) pages (seq { 1..count })

let private serving (pages: Page list) = (Evolve.ofPages pages).Serving
let private first, third = SideKey "s1", SideKey "s3"

let private mainWords (pages: Page list) =
    let arc = (Evolve.ofPages pages).Arc.Value
    wordsOf arc.Cast arc.Beats

let private tellsMain (pages: Page list) = mainWords pages |> List.exists (noteOf pages).Contains

let private foundIn (pages: Page list) (beat: Beat) =
    StoryArc.secretOf (Evolve.ofPages pages).Notebook beat
    |> Option.map (fun secret -> secret.Clues |> List.filter _.FoundOn.IsSome |> List.length)

/// Pages on which clues are found, until the beat's truth is earned.
[<TailCall>]
let rec private earn (beat: Beat) (pages: Page list) =
    if foundIn pages beat >= Some Notebook.cluesToEarn || pages.Length > 60 then
        pages
    else
        earn beat (play (plotter (yesTo [ "cluecheck" ])) pages (made (Evolve.ofPages pages)))

let private isParked (pages: Page list) (beat: Beat) = (World.parked (Evolve.ofPages pages)).Contains beat.Lead

let private onOffer (pages: Page list) =
    Notebook.cluesOnOffer (Evolve.ofPages pages) pages.Length |> List.map (fun (_, clue) -> clue.Text)

let private three () =
    let situation = situations.Value.Head
    let draft = drafts.Value[situation.Key]

    // Three jobs whose people and places do not meet.
    let renamed (suffix: string) =
        let name (text: string) =
            if text = StoryArc.anywhere || text = situation.Job.Holder then text else text + suffix

        let beat (beat: SideDraft.Beat) =
            { beat with
                What = $"{beat.What.TrimEnd '.'}, {suffix.Trim()}."
                Lead = $"{beat.Lead} {suffix.Trim()}"
                Needs = beat.Needs |> List.map name
                Routes =
                    beat.Routes
                    |> List.map (fun route ->
                        { route with
                            Text = $"{route.Text} {suffix.Trim()}"
                            Via = name route.Via }) }

        { draft with
            Cast = draft.Cast |> List.map (fun entry -> { entry with Name = name entry.Name })
            Obstacle = beat draft.Obstacle
            Setback = beat draft.Setback
            Climax = beat draft.Climax
            Reward =
                { draft.Reward with
                    What = $"{draft.Reward.What.TrimEnd '.'}, {suffix.Trim()}." } }

    taken situation [ renamed " One"; renamed " Two"; renamed " Three" ]

[<Tests>]
let tests =
    testList
        "side quests in play"
        [ testList
              "C2: every situation's job goes by its clues to its reward"
              [ for situation in situations.Value ->
                    test situation.Key {
                        let pages = whole situation
                        let side = sideIn 0 pages

                        match side.Stage with
                        | SideEnded(_, Rewarded) -> ()
                        | stage -> failtest $"{situation.Key}: {stage} after {pages.Length} pages"

                        Expect.isTrue (side.Beats |> List.forall _.Reached.IsSome) "every beat happened"
                        Expect.isTrue (side.Beats |> List.forall _.Pushed.IsNone) "none was brought to the party"

                        let notebook = (Evolve.ofPages pages).Notebook

                        for beat in side.Beats |> List.truncate 3 do
                            let found =
                                StoryArc.secretOf notebook beat
                                |> Option.map (fun secret ->
                                    secret.Clues |> List.filter _.FoundOn.IsSome |> List.length)

                            Expect.isTrue (found >= Some Notebook.cluesToEarn) $"{StoryArc.beatKey beat.Key}'s clues"

                        Expect.isNone (serving pages) "the main story goes on"

                        for count in 1 .. pages.Length - 1 do
                            let before = Evolve.ofPages (List.truncate count pages)
                            let after = Evolve.ofPages (List.truncate (count + 1) pages)
                            Expect.isEmpty (Invariants.check before after) $"page {count}"
                    } ]

          test "C3: with three jobs open, the note and the questions are about the served one only" {
              let pages = play never (three ()) []
              Expect.equal (serving pages) (Some third) "the last one taken"
              Expect.equal (toldIn pages) [ 2 ] "its lines only"
              Expect.isFalse (tellsMain pages) "nothing of the main story"

              let asked = System.Collections.Concurrent.ConcurrentQueue<string>()
              play (listening asked.Enqueue (fun _ -> false)) pages [] |> ignore
              let questions = String.concat "\n" asked
              let sides = (Evolve.ofPages pages).Sides

              let askedAbout (beats: Beat list) =
                  beats
                  |> List.collect (fun beat -> beat.What :: (beat.Routes |> List.map _.Text))
                  |> List.exists questions.Contains

              Expect.isTrue (askedAbout sides[2].Beats) "the served one"
              Expect.isFalse (askedAbout (sides[0].Beats @ sides[1].Beats)) "not the other jobs"
              Expect.isFalse (askedAbout (Evolve.ofPages pages).Arc.Value.Beats) "not the main story"
          }

          test "the main story's lines are in the note while it is served, and its found clues wait during a job" {
              let situation = situations.Value.Head
              let asked = plotter (yesTo [ "cluecheck" ])
              let started = play never (opening situation) []
              Expect.isTrue (tellsMain started) "served"
              let begun = play asked started []
              let aim = (StoryArc.aim (Evolve.ofPages begun)).Value
              Expect.equal (foundIn begun aim) (Some 1) "one clue found"

              let during = play never (takenAfter begun situation (oneJob situation)) []
              Expect.equal (serving during) (Some first) "both are here: the job of the page before goes on"
              Expect.isFalse (tellsMain during) "no line of the main story"
              Expect.isTrue (isParked during aim) "its secret waits"
              Expect.equal (foundIn during aim) (Some 1) "with its clue"

              let after = play never during (faraway (Evolve.ofPages during)) |> quiet 7
              Expect.isNone (serving after) "the job set aside"
              Expect.isFalse (isParked after aim) "the secret is back"
              Expect.equal (foundIn after aim) (Some 1) "with its clue still"
              // Its next clue is where the story began, and the wait has not moved it.
              Expect.isFalse (tellsMain after) "nothing of it is on offer out here"
              let home = (Evolve.ofPages begun).PartyLocation
              let back = play never after [ PartyMoved(home, (Evolve.ofPages after).Party) ]
              Expect.isTrue (tellsMain back) "its next clue is on offer at home"
          }

          test "C3: a job set aside keeps its found clue, takes no place and offers nothing; then it comes back" {
              let situation = situations.Value.Head
              let start = taken situation (oneJob situation)
              // Tilly, at whom one of its clues is, comes into the world.
              let met = play never (play never start []) (made (Evolve.ofPages (play never start [])))
              let found = play (plotter (yesTo [ "cluecheck" ])) met []
              let aim = (World.sideAim (sideIn 0 found)).Value
              Expect.equal (foundIn found aim) (Some 1) "one clue found"
              Expect.isFalse (isParked found aim) "served"

              let away = play never found (faraway (Evolve.ofPages found)) |> quiet 7
              let world = Evolve.ofPages away
              Expect.isNone (serving away) "set aside"
              Expect.isTrue (isParked away aim) "parked"
              Expect.equal (foundIn away aim) (Some 1) "still found"

              Expect.isFalse
                  (Notebook.openSecrets (World.parked world) world.Notebook
                   |> List.exists (fun secret -> secret.Truth = aim.Lead))
                  "it takes no place"

              let clues = aim.Routes |> List.map _.Text
              Expect.isFalse (onOffer away |> List.exists (fun clue -> List.contains clue clues)) "it offers nothing"
              Expect.isEmpty (toldIn away) "and no line"

              let tilly = world.Characters.Values |> Seq.find (fun who -> who.Name = "Tilly Marrow")
              let back = play never away [ CharacterMoved(tilly.Id, elsewhere) ]
              Expect.equal (serving back) (Some first) "served again when its people are here"
              Expect.isFalse (isParked back aim) "its secret is back"
              Expect.equal (foundIn back aim) (Some 1) "with its clue"
              Expect.exists (onOffer back) (fun clue -> List.contains clue clues) "and the next clue is on offer"

              // Where the main story is here too, the page before decides until the question of slice 4 (#272).
              let hub = play never away [ PartyMoved((Evolve.ofPages start).PartyLocation, world.Party) ]
              Expect.isNone (serving hub) "a tie keeps the main story"
          }

          test "a job with only its reward left is not here because the party carries what the reward needs" {
              let situation = situations.Value.Head

              let settled =
                  taken situation (oneJob situation)
                  |> playUntil (fun pages -> (sideIn 0 pages).Stage.IsSideReturning)

              let world = Evolve.ofPages settled
              let bridle = world.Items.Values |> Seq.find (fun item -> item.Name = "The Star Bridle")
              let carried = ItemTransferred(bridle.Id, HeldBy world.Party.Head)
              let away = play never settled (carried :: faraway world)
              Expect.equal (serving away) (Some first) "one page away"
              let later = away |> quiet 7
              Expect.isNone (serving later) "eight pages away: the main story goes on"
              Expect.isTrue (tellsMain later) "with its lines"

              let goodwin = world.Characters.Values |> Seq.find (fun who -> who.Name = "Goodwin Tansley")
              let met = play never later [ CharacterMoved(goodwin.Id, elsewhere) ]
              Expect.equal (serving met) (Some first) "whom the party returns to is here"
              Expect.isTrue ((noteOf met).Contains (List.last (sideIn 0 met).Beats).What) "and the reward is due"
          }

          test "an earned truth is told only while its own story is served, and for three such pages" {
              let situation = situations.Value.Head
              let serve story (pages: Page list) = play never pages [ QuestServed(story, pages.Length) ]
              let tells (beat: Beat) (pages: Page list) = (noteOf pages).Contains beat.Lead

              // The main story's truth, during a job.
              let main = play never (opening situation) []
              let turn = (StoryArc.aim (Evolve.ofPages main)).Value
              let known = earn turn main
              Expect.isTrue (tells turn known) "the main story's truth"
              let during = takenAfter known situation (oneJob situation)
              Expect.isFalse (tells turn during) "not in the job's note"

              // The job's truth, while the main story is served.
              let start = play never (taken situation (oneJob situation)) []
              let aim = (World.sideAim (sideIn 0 start)).Value
              let learned = earn aim start
              Expect.isTrue (tells aim learned) "one"
              let other = serve None learned
              Expect.isFalse (tells aim other) "not in the main story's note"
              let back = other |> quiet 5 |> serve (Some first)
              Expect.isTrue (tells aim back) "two: it was not lost"
              Expect.isTrue (tells aim (quiet 1 back)) "three"
              Expect.isFalse (tells aim (quiet 2 back)) "then no longer"
          }

          test "a climax on the page that completes the quest settles the job once" {
              let situation = situations.Value.Head

              let ready =
                  taken situation (oneJob situation)
                  |> playUntil (fun pages ->
                      StoryArc.nextTurn (Evolve.ofPages pages) |> Option.exists (fun beat -> beat.Turn && beat.Act = 0))

              let quest = (sideIn 0 ready).Quest
              let calls = plotter (yesTo [ "beatcheck" ])
              let settled = play calls ready [ QuestEnded(quest, Completed "done") ]
              let last = (List.last settled).Arced |> Option.defaultValue []
              Expect.equal (last |> List.filter _.IsSideQuestReturning |> List.length) 1 "once"
              Expect.equal (last |> List.filter _.IsBeatOpened |> List.length) 1 "the reward opened once"
          }

          test "C3: after eight pages with nothing of the job here the main story is served; the job is not over" {
              let start = play never (three ()) []
              let leave = play never start (faraway (Evolve.ofPages start))
              Expect.equal (serving (quiet 6 leave)) (Some third) "seven pages away"
              let gone = quiet 7 leave
              Expect.isNone (serving gone) "eight"
              Expect.isTrue ((Evolve.ofPages gone).Sides |> List.forall _.Stage.IsSideRunning) "all three still open"
              Expect.equal (StoryArc.drift gone) 1 "only the page that set it aside is the main story's"
              let later = quiet 1 gone
              Expect.isNone (serving later) "and stays set aside"
              Expect.equal (StoryArc.drift later) 2 "and it goes on from there"
          }

          test "C3: a job whose clues are anywhere, or whose beat was brought to the party, is set aside all the same" {
              let start = play never (three ()) []
              let side = sideIn 2 start
              let aim = (World.sideAim side).Value
              let leave = faraway (Evolve.ofPages start)

              let anywhere =
                  let notebook = (Evolve.ofPages start).Notebook

                  { notebook with
                      Secrets =
                          notebook.Secrets
                          |> List.map (fun secret ->
                              { secret with
                                  Clues = secret.Clues |> List.map (fun clue -> { clue with Site = Anywhere "" }) }) }

              Expect.isNone
                  (serving (play never start (NotebookUpdated anywhere :: leave) |> quiet 7))
                  "its clues can turn up anywhere"

              let brought = [ BeatOpened(aim.Key, 7); BeatPushed(aim.Key, 7) ]
              // The page that brings it is progress, so eight more follow.
              Expect.isNone (serving (play never start (brought @ leave) |> quiet 8)) "it was brought to the party"
          }

          test
              "a job left on a safe page is not counted; one that is here and stuck gets the main arc's push, elsewhere none" {
              let start = play never (three ()) []
              let safe = PlaceJudged(elsewhere, true)
              let resting = play never start (faraway (Evolve.ofPages start) @ [ safe ]) |> quiet 20
              Expect.equal (serving resting) (Some third) "a rest in a safe place"

              // Unsafe from now on, with its people present: sixteen pages without progress bring the beat.
              let here = (Evolve.ofPages start).PartyLocation
              let stuck = play never start [ PlaceJudged(here, false) ] |> quiet (2 * StoryArc.driftAfter)
              Expect.equal (serving stuck) (Some third) "it is here"

              Expect.isTrue
                  (events stuck
                   |> List.exists (function
                       | BeatPushed(key, _) -> StoryArc.beatKey key = "s3b1"
                       | _ -> false))
                  "brought"

              let away = play never start (faraway (Evolve.ofPages start)) |> quiet 20

              Expect.isFalse
                  (events away
                   |> List.exists (function
                       | BeatPushed(key, _) -> (StoryArc.beatKey key).StartsWith "s"
                       | _ -> false))
                  "never one that is not here"
          } ]
