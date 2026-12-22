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
/// are contested; the arc is never revised.
let private plotter (yes: string -> bool) : PlotStep.Plotter =
    let refused _ = Task.FromResult(Error "not asked for here")

    { Odds =
        fun agent _ _ _ ->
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
            { Spine = fun _ _ -> refused ()
              Detail = fun _ _ -> refused ()
              Routes = fun _ _ _ _ -> refused ()
              Revise = fun _ _ _ -> refused ()
              Odds = fun _ _ _ _ -> Task.FromResult []
              Noted = ignore }
      Looks = None }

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
            | CastPerson ->
                CreateCharacter
                    { Name = entry.Name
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
/// goes to where a clue it has not found is.
let private willing (world: World) : Event list =
    match StoryArc.serving world, StoryArc.aim world with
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

/// The story up to the page on which these jobs were taken and drafted, the last of them served.
let private taken (situation: SideQuestSet.Situation) (jobs: SideDraft.Quest list) =
    let start = [ page 0 (SideQuestSet.opening situation) [] ]
    let world = Evolve.ofPages start

    let pages, _ =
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
                let taking = SideQuests.take (Evolve.ofPages seeded) (page number' [] []) hook
                let known = seeded @ [ page number' taking [] ]
                let taken = (Evolve.ofPages known).Hooks |> List.last

                let side = Expect.wantOk (SideQuests.ofQuest known taken draft) $"{situation.Key}: the draft passes"

                seeded @ [ page number' taking (SideQuests.drafted side number') ], number + 1)
            (start, 1)

    Expect.isNonEmpty world.Party "a party"
    pages

let private events (pages: Page list) = pages |> List.collect (fun page -> page.Arced |> Option.defaultValue [])

let private yesTo (agents: string list) (agent: string) = List.contains agent agents

/// Every line the note may hold because of a story: its beats' words, its clues and the names it may bring in.
let private wordsOf (cast: CastEntry list) (beats: Beat list) =
    [ for beat in beats do
          beat.What

          for route in beat.Routes do
              route.Text
      for entry in cast do
          $"(use this exact name): {entry.Name}, {entry.Role}" ]

let private sideIn (index: int) (pages: Page list) = (Evolve.ofPages pages).Sides[index]

let private noteOf (pages: Page list) = NotebookPrompts.notebookNote (Evolve.ofPages pages) pages

/// The side quests (by place in the world) whose words are in the next page's note.
let private toldIn (pages: Page list) =
    let note = noteOf pages

    (Evolve.ofPages pages).Sides
    |> List.indexed
    |> List.filter (fun (_, side) -> wordsOf side.Cast side.Beats |> List.exists note.Contains)
    |> List.map fst

let private whole (situation: SideQuestSet.Situation) =
    let calls = plotter (yesTo [ "cluecheck"; "beatcheck" ])

    let rec go (pages: Page list) =
        let side = sideIn 0 pages

        if side.Stage.IsSideEnded || pages.Length > 60 then
            pages
        else
            let world = Evolve.ofPages pages
            go (play calls pages (willing world))

    go (taken situation [ drafts.Value[situation.Key] ])

let private elsewhere = LocationId "far-field"

/// A place with nothing of any story in it.
let private faraway (world: World) =
    [ LocationCreated
          { Id = elsewhere
            Name = "Far Field"
            Description = "an empty field"
            Visual = "an empty field"
            Exits = []
            Tags = Set.empty }
      PartyMoved(elsewhere, world.Party) ]

let private never = plotter (fun _ -> false)

let private quiet count pages = Seq.fold (fun pages _ -> play never pages []) pages (seq { 1..count })

let private serving (pages: Page list) = (Evolve.ofPages pages).Serving
let private first, second, third = SideKey "s1", SideKey "s2", SideKey "s3"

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

          test "C3: with three jobs open, a note holds the served one's lines only, and nobody asks about the others" {
              let pages = play never (three ()) []
              Expect.equal (serving pages) (Some third) "the last one taken"
              Expect.equal (toldIn pages) [ 2 ] "its lines only"
              let world = Evolve.ofPages pages
              let main = world.Arc.Value
              let note = noteOf pages
              Expect.isFalse (wordsOf main.Cast main.Beats |> List.exists note.Contains) "nothing of the main story"

              Expect.isTrue
                  (Notebook.cluesOnOffer world pages.Length
                   |> List.forall (fun (_, clue) ->
                       clue.Text = "one"
                       || world.Sides[2].Beats
                          |> List.exists (fun beat -> beat.Routes |> List.exists (fun route -> route.Text = clue.Text))))
                  "clues on offer: the plotter's and the served job's"
          }

          test "C3: a parked secret keeps its found clue, takes no place and offers nothing; it comes back" {
              let asked = plotter (yesTo [ "cluecheck" ])
              let start = play never (three ()) []
              let found = play asked start []
              let served = sideIn 2 found
              let aim = (World.sideAim served).Value

              let cluesFound (pages: Page list) =
                  (StoryArc.secretOf (Evolve.ofPages pages).Notebook aim).Value.Clues
                  |> List.filter _.FoundOn.IsSome
                  |> List.length

              Expect.equal (cluesFound found) 1 "one clue found"
              Expect.isFalse ((Evolve.ofPages found) |> World.parked |> _.Contains(aim.Lead)) "served"

              let away = play never found (faraway (Evolve.ofPages found)) |> quiet (StoryArc.driftAfter - 1)

              Expect.isNone (serving away) "set aside"
              let world = Evolve.ofPages away
              Expect.isTrue ((World.parked world).Contains aim.Lead) "parked"
              Expect.equal (cluesFound away) 1 "still found"

              Expect.isFalse
                  (Notebook.openSecrets (World.parked world) world.Notebook
                   |> List.exists (fun secret -> secret.Truth = aim.Lead))
                  "it takes no place"

              Expect.isEmpty (toldIn away) "and no line"

              let back = play never away [ PartyMoved((Evolve.ofPages start).PartyLocation, world.Party) ]
              Expect.isTrue (serving back).IsSome "a job is served again where its people are"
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
