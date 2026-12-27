/// The story arc's steps (#211, ArcStep and the arc's part of PlotStep.plotStep) with a fake model: the draft and its
/// retry, the opening's people, binds, judged places, the beat question and the act's end, and what the players'
/// prompts never hold.
module RPGGen.Engine.Tests.ArcStepTests

open System.Collections.Concurrent
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private castDraft name kind role : ArcDraft.Cast =
    { Name = name
      Pronouns = None
      Kind = kind
      Role = role
      Wants = ""
      Safety = ArcDraft.Dangerous
      Hub = ArcDraft.NotHub }

let private act question owner what needs : ArcDraft.Act =
    { Question = question
      Front =
        { Name = $"front of {question}"
          Owner = owner
          Wants = "wants-of-the-front"
          Steps = [ "front-step-one"; "front-step-two"; "front-outcome" ]
          Pace = ClockPace.Steady }
      TurningPoint =
        { What = what
          Lead = $"lead-to {what}"
          Needs = needs } }

let spine: ArcDraft.Spine =
    { Throughline = "throughline-secret-words"
      Ending = "ending-question-words?"
      Cast =
        [ castDraft "Idle Extra" ArcDraft.Person "role-of-an-extra-nothing-uses"
          castDraft "Oriel Vane" ArcDraft.Person "role-of-oriel"
          castDraft "Salt Ledger" ArcDraft.Thing "role-of-the-ledger"
          castDraft "Netta Crane" ArcDraft.Person "role-of-netta" ]
      Opening =
        { Situation = "situation-at-the-opening"
          Present = [ "Netta Crane" ] }
      Acts =
        [ act "act-one-question?" "Oriel Vane" "turn-one-event" [ "Oriel Vane" ]
          act "act-two-question?" "nobody" "turn-two-event" [ "Salt Ledger" ]
          act "act-three-question?" "nobody" "turn-three-event" [ "Netta Crane" ] ] }

let private node what needs : ArcDraft.NodeBeat =
    { What = what
      Lead = $"lead-to {what}"
      Needs = needs }

let private detail: ArcDraft.Detail =
    { Cast = []
      Beats =
        [ node "node-one-event" []
          node "node-two-event" [ "Salt Ledger" ]
          node "node-three-event" [ "Oriel Vane" ] ] }

let private routes (beats: string list) : ArcDraft.Routes =
    { Beats =
        beats
        |> List.map (fun beat ->
            { Beat = beat
              Routes =
                [ { Text = $"route-anywhere-{beat}"
                    Via = "anywhere" }
                  { Text = $"route-netta-{beat}"
                    Via = "Netta Crane" }
                  { Text = $"route-ledger-{beat}"
                    Via = "Salt Ledger" } ] }) }

type Fake =
    { Asked: ConcurrentQueue<string * string>
      Writer: ArcStep.ArcWriter }

/// A fake arc writer: spines from `spines` in turn (the last repeats), the detail and routes above.
let fakeWriter (spines: ArcDraft.Spine list) =
    let asked = ConcurrentQueue<string * string>()
    let count = ref 0

    { Asked = asked
      Writer =
        { Places =
            fun prompt _ ->
                asked.Enqueue("places", prompt)

                Task.FromResult(
                    Ok(
                        { Places =
                            [ { Name = "Oakhaven"
                                Description = "a stock town"
                                Visual = "oaks" }
                              { Name = "Glasswater"
                                Description = "a town of glassblowers"
                                Visual = "smoking chimneys" } ] }
                        : ArcDraft.NewPlaces
                    )
                )
          Spine =
            fun prompt _ ->
                asked.Enqueue("spine", prompt)
                let index = min count.Value (spines.Length - 1)
                count.Value <- count.Value + 1
                Task.FromResult(Ok spines[index])
          Detail =
            fun _ prompt _ ->
                asked.Enqueue("detail", prompt)
                Task.FromResult(Ok detail)
          Routes =
            fun beats _ prompt _ ->
                asked.Enqueue("routes", prompt)
                Task.FromResult(Ok(routes beats))
          Revise =
            fun _ prompt _ ->
                asked.Enqueue("revise", prompt)

                Task.FromResult(
                    Ok(
                        { Rewords = []
                          Routes = []
                          Recasts = []
                          Replacements = []
                          Owners = []
                          Moves = []
                          Turns = []
                          Beats = []
                          Throughline = [] }
                        : ArcDraft.Revision
                    )
                )
          Odds =
            fun agent _ question _ ->
                asked.Enqueue(agent, question [ "YES"; "NO" ])
                let yes = Some(Map [ "YES", 1.0; "NO", 0.0 ])
                Task.FromResult [ yes; yes ]
          Nights = fun _ _ _ _ -> Task.FromResult(Ok { Nights = [] })
          Where =
            fun question answers _ ->
                asked.Enqueue("wherecheck", question)
                Task.FromResult(Ok Map.empty)
          Hooks = None
          Noted = ignore } }

let private run (work: Task<'result>) = work.GetAwaiter().GetResult()

/// A draft's events without the place that each event with none of its own is given (#469): where the story starts.
let placeless (events: Event list) =
    let start =
        events
        |> List.pick (fun event ->
            match event with
            | ArcDrafted arc -> Some arc.Opening.Place
            | _ -> None)

    events
    |> List.map (fun event ->
        match event with
        | ActDetailed(number, beats, cast) ->
            let without =
                beats
                |> List.map (fun beat ->
                    { beat with
                        Needs = beat.Needs |> List.filter ((<>) start) })

            ActDetailed(number, without, cast)
        | other -> other)

let private drafted () =
    let fake = fakeWriter [ spine ]

    let events, problem =
        Expect.wantOk (run (ArcStep.draft fake.Writer world [] world.PartyLocation 0 CancellationToken.None)) "drafted"

    Expect.isNone problem "whole"

    let events = placeless events
    let arcWorld = Evolve.fold world events
    let people = ArcStep.openingPeople arcWorld
    events @ people

let private openingPage () =
    { blank 0 with
        Events = setupEvents @ drafted () }

let private plotter (answer: string -> bool) (fake: Fake) : PlotStep.Plotter =
    { Odds =
        fun agent _ question _ ->
            fake.Asked.Enqueue(agent, question [ "YES"; "NO" ])
            let odds = if answer agent then Map [ "YES", 1.0; "NO", 0.0 ] else Map [ "YES", 0.0; "NO", 1.0 ]
            Task.FromResult [ Some odds; Some odds ]
      Plan =
        fun _ _ _ ->
            Task.FromResult(
                Ok(
                    { Secrets = []
                      Clocks = []
                      Scene = { Question = "scene?"; Endings = [] } }
                    : Plot.Plan
                )
            )
      Scene = fun _ _ -> Task.FromResult(Ok({ Scene = { Question = "scene?"; Endings = [] } }: Plot.NextScene))
      Arc = Some fake.Writer
      Looks = None
      Shops = None
      Ways = None }

let private step (calls: PlotStep.Plotter) (pages: Page list) =
    run (PlotStep.plotStep calls pages CancellationToken.None)

/// The pages with the step's results on the last one, as the store merges them.
let private recorded (result: PlotStep.PlotStep) (pages: Page list) =
    match List.rev pages with
    | last :: earlier ->
        List.rev (
            { last with
                Plotted = result.Notebook |> Option.orElse last.Plotted
                Arced = (if result.Arc.IsEmpty then None else Some result.Arc) }
            :: earlier
        )
    | [] -> pages

let private sideBeat key reached : Beat =
    { Key = BeatKey key
      Act = 0
      What = "w"
      Lead = "l"
      Turn = false
      Needs = [ CastKey "s1k1" ]
      Routes =
        [ { Text = "t"
            Via = Some(CastKey "s1k1") }
          { Text = "u"; Via = None } ]
      Opened = None
      Pushed = None
      Reached = reached
      Lost = None }

/// The calls made, without the notes of the checks and the place question (#469), which has its own tests.
let private agents (fake: Fake) =
    fake.Asked
    |> Seq.map fst
    |> Seq.filter (fun agent -> agent <> "arccheck" && agent <> "wherecheck")
    |> Seq.toList

/// The opening's world with the party at a place that the first smaller beat waits at.
let private waitingHere () =
    let world = Evolve.ofPages [ openingPage () ]
    let arc = world.Arc.Value
    let beat = arc.Beats |> List.find (fun beat -> not beat.Turn)
    let place = arc.Cast |> List.find (fun entry -> entry.Kind = CastPlace)
    let bound = Evolve.fold world [ CastBound(place.Key, EntityRef.Location world.PartyLocation, 0) ]

    { bound with
        Arc =
            Some
                { bound.Arc.Value with
                    Beats =
                        bound.Arc.Value.Beats
                        |> List.map (fun other ->
                            if other.Key = beat.Key then { other with Needs = [ place.Key ] } else other) } },
    beat

/// `arrival` after page 3 with these answers to "there?" and "told?".
let private arrived (there: bool) (told: bool) =
    let world, beat = waitingHere ()

    let calls: ArcStep.Calls =
        { Ask = fun _ _ _ -> failwith "both questions are asked for sure"
          Sure = fun _ rule _ -> Task.FromResult(if rule = ArrivalPrompts.shownRule then told else there)
          Writer = (fakeWriter [ spine ]).Writer }

    beat.Key, run (ArcStep.arrival calls world [ blank 3 ])

/// The opening with its first smaller beat waiting where the party is, and its second at a far tower.
let private placedPages () =
    let world, beat = waitingHere ()
    let arc = world.Arc.Value
    let here = arc.Cast |> List.find (fun entry -> entry.Kind = CastPlace)

    let far =
        { here with
            Key = CastKey "far"
            Name = "Far Tower"
            Bound = None }

    let other =
        arc.Beats
        |> List.find (fun other -> other.Act = beat.Act && not other.Turn && other.Key <> beat.Key)

    let needing (found: Beat) =
        if found.Key = beat.Key then { found with Needs = [ here.Key ] }
        elif found.Key = other.Key then { found with Needs = [ far.Key ] }
        else found

    let opening = openingPage ()

    let events =
        opening.Events
        |> List.map (fun event ->
            match event with
            | ActDetailed(act, beats, cast) -> ActDetailed(act, List.map needing beats, cast @ [ far ])
            | _ -> event)

    let bound = CastBound(here.Key, EntityRef.Location world.PartyLocation, 0)

    { opening with
        Events = events @ [ bound ] },
    beat,
    other

[<Tests>]
let arrivalTests =
    testList
        "an event told at its place"
        [ test "the page has them there and does not tell it: the next page may be given it" {
              let key, events = arrived true false
              Expect.equal events [ BeatDue(key, 3) ] "due"
          }

          test "the page tells it already: it has happened" {
              let key, events = arrived true true
              Expect.contains events (BeatReached(key, 3)) "reached"
          }

          test "the page does not have them there: nothing" {
              let _, events = arrived false false
              Expect.isEmpty events "waits"
          }

          test "after a page that was given an event, none is due, though the party stands where another waits" {
              let world, _ = waitingHere ()

              let calls: ArcStep.Calls =
                  { Ask = fun _ _ _ -> failwith "nothing is asked"
                    Sure = fun _ _ _ -> failwith "nothing is asked"
                    Writer = (fakeWriter [ spine ]).Writer }

              let given =
                  { blank 3 with
                      Events = [ BeatGiven(BeatKey "a9", 3) ] }

              Expect.isEmpty (run (ArcStep.arrival calls world [ given ])) "one event, and no other on its heels"
          }

          test "whether it happened is read over the pages since the party came, not the last alone" {
              let world, _ = waitingHere ()
              let asked = ConcurrentQueue<string>()

              let calls: ArcStep.Calls =
                  { Ask = fun _ _ _ -> failwith "both questions are asked for sure"
                    Sure =
                      fun _ rule question ->
                          if rule = ArrivalPrompts.shownRule then
                              asked.Enqueue(question [ "YES"; "NO" ])

                          Task.FromResult true
                    Writer = (fakeWriter [ spine ]).Writer }

              let pages =
                  [ { blank 0 with
                        Narration = "what-the-opening-told" }
                    { blank 1 with
                        Narration = "what-came-next" } ]

              run (ArcStep.arrival calls world pages) |> ignore
              let question = Expect.wantSome (asked |> Seq.tryHead) "asked"
              Expect.stringContains question "what-the-opening-told" "the opening"
              Expect.stringContains question "what-came-next" "and the last"
          }

          test "the step after a page passes on what the arrival found" {
              let opening, beat, _ = placedPages ()

              let calls: ArcStep.Calls =
                  { Ask = fun _ _ _ -> Task.FromResult false
                    Sure = fun _ rule _ -> Task.FromResult(rule <> ArrivalPrompts.shownRule)
                    Writer = (fakeWriter [ spine ]).Writer }

              let events, _ = run (ArcStep.before calls [ opening; blank 1 ] CancellationToken.None)
              Expect.contains events (BeatDue(beat.Key, 1)) "due"
          }

          test "a given page whose beat took up nothing of the event: nothing may build on it" {
              let opening, beat, _ = placedPages ()
              let arc = (Evolve.ofPages [ opening ]).Arc.Value

              let page (text: string) =
                  { blank 1 with
                      Events = StoryArc.givenTo arc 1 beat
                      Beat = text }

              Expect.equal (StoryArc.unshown arc [ opening; page "They wait." ]) (Set.ofList [ beat.Key ]) "dropped"
              Expect.isEmpty (StoryArc.unshown arc [ opening; page beat.What ]) "taken up"
          }

          test "a given page: it has happened, and the party has the way to the next one" {
              let opening, beat, other = placedPages ()
              let arc = (Evolve.ofPages [ opening ]).Arc.Value

              let given =
                  { blank 1 with
                      Events = StoryArc.givenTo arc 1 beat }

              let world = Evolve.ofPages [ opening; given ]
              Expect.isNone (StoryArc.atParty world) "nothing more waits here"
              let _, notebook = ArcStep.after [ opening; given ] world.Notebook

              Expect.equal
                  (notebook.Secrets |> List.filter (fun secret -> secret.EarnedOn = Some 1) |> List.map _.Truth)
                  [ other.Lead ]
                  "the next beat's lead"

              Expect.stringContains (StoryArc.withPlace world other.Lead) "Far Tower" "names its place"
          }

          test "a due page that the words leave room on gets the note; leaving words do not" {
              let world, beat = waitingHere ()
              let due = Evolve.fold world [ BeatDue(beat.Key, 0) ]

              let outcome: Mechanics.Outcome =
                  { World = due
                    Events = []
                    Rolls = []
                    Attacked = Set.empty
                    Rested = false
                    Played = [] }

              let nothing: Arrival.Moment =
                  { Answered = false
                    Joining = false
                    InTheWay = false
                    SpokenTo = []
                    Offered = []
                    Asked = false }

              let ask (share: float) _ =
                  let odds = Some(Map [ "YES", share; "NO", 1.0 - share ])
                  Task.FromResult [ odds; odds ]

              let arriving share =
                  run (Resolve.arriving (ask share) due outcome [ openingPage () ] "We look around." [] nothing)

              match arriving 0.0 with
              | Some(given, note) ->
                  Expect.equal given.Key beat.Key "the beat"
                  Expect.stringContains note beat.What "in the note"
              | None -> failtest "expected the note"

              Expect.isNone (arriving 0.5) "doubt waits"
          }

          test "a beat that waits at a place has no next-turn line: a page there is given it, once" {
              let world, beat = waitingHere ()
              let aimed = Evolve.fold world [ BeatOpened(beat.Key, 1) ]

              Expect.isTrue
                  (StoryArc.waitsAtPlace aimed (StoryArc.tryBeat beat.Key aimed.Arc.Value).Value)
                  "at its place"

              Expect.equal
                  (ArcPrompts.noteLines aimed 2 |> List.filter (fun line -> line.Contains beat.What))
                  []
                  "not offered as the next turn"
          } ]

let private wayTests =
    testList
        "the way to an event"
        [ test "an event with no place is asked for one, and a way that names it is written, then made" {
              let fake = fakeWriter [ spine ]

              let writer =
                  { fake.Writer with
                      Detail =
                          fun _ _ _ ->
                              Task.FromResult(
                                  Ok
                                      { detail with
                                          Cast = [ castDraft "Drowned Mill" ArcDraft.Place "where it waits" ] }
                              )
                      // The mill, whichever word it stands at.
                      Where =
                          fun question _ _ ->
                              let line = question.Split '\n' |> Array.find (fun line -> line.EndsWith ": Drowned Mill")

                              Task.FromResult(Ok(Map [ line.Split(':').[0], 1.0 ])) }

              let events, _ =
                  Expect.wantOk
                      (run (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None))
                      "drafted"

              let after = Evolve.fold world events
              let arc = after.Arc.Value
              let mill = arc.Cast |> List.find (fun entry -> entry.Name = "Drowned Mill")
              let beats = StoryArc.beatsOf 1 arc

              Expect.isTrue
                  (beats |> List.forall (fun beat -> List.contains mill.Key beat.Needs))
                  "every event of act 1 has the place"

              Expect.isEmpty
                  (StoryArc.lackingWays arc.Opening.Place arc.Cast (beats |> List.sortBy _.Turn))
                  "every later one has a way"

              Expect.equal
                  (fake.Asked |> Seq.filter (fst >> (=) "routes") |> Seq.length)
                  2
                  "the writer is asked once more before code writes"

              let made = ArcStep.siteRoutes after 1
              let sited = Evolve.fold after made

              Expect.isSome
                  (StoryArc.tryCast mill.Key sited.Arc.Value |> Option.bind _.Bound)
                  "the place is made and bound"
          }

          test "through the plot step: the clue is on offer on page 1, and the place next door has a button (#536)" {
              let fake = fakeWriter [ spine ]

              let writer =
                  { fake.Writer with
                      Detail =
                          fun _ _ _ ->
                              Task.FromResult(
                                  Ok
                                      { detail with
                                          Cast = [ castDraft "Drowned Mill" ArcDraft.Place "where it waits" ] }
                              )
                      Where =
                          fun question _ _ ->
                              let line = question.Split '\n' |> Array.find (fun line -> line.EndsWith ": Drowned Mill")

                              Task.FromResult(Ok(Map [ line.Split(':').[0], 1.0 ])) }

              let events, _ =
                  Expect.wantOk
                      (run (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None))
                      "drafted"

              let arced = Evolve.fold world events

              let opening =
                  { blank 0 with
                      Events = setupEvents @ events @ ArcStep.openingPeople arced }

              let calls = plotter (fun _ -> false) { fake with Writer = writer }
              let pages = recorded (step calls [ opening ]) [ opening ]
              let after = Evolve.ofPages pages
              let offered = StoryArc.wayOnOffer after 1
              Expect.isSome offered "a clue at the start"

              let mill = after.Locations.Values |> Seq.find (fun place -> place.Name = "Drowned Mill")

              let button (pages: Page list) =
                  (Chart.ofPages pages (Evolve.ofPages pages)).Places
                  |> List.exists (fun place -> place.Id = mill.Id && place.MaySetOut)

              Expect.isTrue (button pages) "next door: on the map before a page names it"

              let told =
                  { blank 1 with
                      Narration = (snd offered.Value).Text }

              Expect.isTrue (button (pages @ [ told ])) "and after the clue's page"
          }

          test "through the plot step: a clue that followed the party opens the way from where it stands (#469)" {
              let fake = fakeWriter [ spine ]

              let writer =
                  { fake.Writer with
                      Detail =
                          fun _ _ _ ->
                              Task.FromResult(
                                  Ok
                                      { detail with
                                          Cast = [ castDraft "Drowned Mill" ArcDraft.Place "where it waits" ] }
                              )
                      Where =
                          fun question _ _ ->
                              let line = question.Split '\n' |> Array.find (fun line -> line.EndsWith ": Drowned Mill")

                              Task.FromResult(Ok(Map [ line.Split(':').[0], 1.0 ])) }

              let events, _ =
                  Expect.wantOk
                      (run (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None))
                      "drafted"

              let arced = Evolve.fold world events
              let moor = LocationId "moor"

              let opening =
                  { blank 0 with
                      Events = setupEvents @ events @ ArcStep.openingPeople arced }

              // The page takes the party to a place that no clue was made for.
              let gone =
                  { blank 1 with
                      Events =
                          [ LocationCreated
                                { Id = moor
                                  Name = "Moor"
                                  Description = ""
                                  Visual = ""
                                  Exits = []
                                  Tags = Set.empty }
                            PartyMoved(moor, [ tam ]) ] }

              let calls = plotter (fun _ -> false) { fake with Writer = writer }
              let first = recorded (step calls [ opening; gone ]) [ opening; gone ]
              let shown = Evolve.ofPages first

              // The plot step put what it sited where the party was; the party goes on to a place with nothing of it.
              let fen = LocationId "fen"

              let onward =
                  { blank 2 with
                      Events =
                          [ LocationCreated
                                { Id = fen
                                  Name = "Fen"
                                  Description = ""
                                  Visual = ""
                                  Exits = []
                                  Tags = Set.empty }
                            PartyMoved(fen, [ tam ]) ] }

              let first = recorded (step calls (first @ [ onward ])) (first @ [ onward ])
              let shown = Evolve.ofPages first
              let beat, clue = (StoryArc.wayOnOffer shown 3).Value
              Expect.stringStarts clue.Text "Word of" "code's clue, here"

              let found = { blank 3 with Narration = clue.Text }

              let calls = plotter (fun _ -> true) { fake with Writer = writer }
              let pages = recorded (step calls (first @ [ found ])) (first @ [ found ])
              let after = Evolve.ofPages pages
              let mill = after.Locations.Values |> Seq.find (fun place -> place.Name = "Drowned Mill")
              Expect.isTrue (after.WaysFound.ContainsKey beat.Key) "found"

              Expect.isTrue
                  (after.Locations[fen].Exits |> List.exists (fun exit -> exit.To = mill.Id))
                  "a way from where the party stands"

              Expect.isTrue
                  ((Chart.ofPages pages after).Places
                   |> List.exists (fun place -> place.Id = mill.Id && place.MaySetOut))
                  "and its button"

              Expect.notEqual
                  (StoryArc.wayOnOffer after 4 |> Option.map (fun (other, _) -> other.Key))
                  (Some beat.Key)
                  "not offered again"
          } ]

[<Tests>]
let tests =
    testList
        "arc step"
        [ wayTests
          test "the draft: the spine, act 1's beats and their routes, as ArcDrafted and ActDetailed" {
              let fake = fakeWriter [ spine ]

              let events, problem =
                  Expect.wantOk
                      (run (ArcStep.draft fake.Writer world [] world.PartyLocation 0 CancellationToken.None))
                      "ok"

              Expect.isNone problem "no problem"
              Expect.equal (agents fake) [ "spine"; "detail"; "routes" ] "three calls"
              let arc = (Evolve.fold world events).Arc.Value

              Expect.equal
                  (StoryArc.beatsOf 1 arc |> List.map (_.Key >> StoryArc.beatKey))
                  [ "a2"; "a3"; "a4"; "a1" ]
                  "act 1"

              Expect.isTrue (StoryArc.beatsOf 1 arc |> List.forall (fun beat -> beat.Routes.Length = 3)) "routed"
              Expect.isEmpty (StoryArc.problems arc) "clean"

              Expect.isFalse
                  (arc.Cast |> List.exists (fun entry -> entry.Name = "Idle Extra"))
                  "the unused extra is dropped"

              let spinePrompt = fake.Asked |> Seq.head |> snd
              Expect.stringContains spinePrompt "the story starts at Cliff Foot" "the start is given"
          }

          test "a brief's people and places stay in the cast when nothing uses them (#222)" {
              let asked: World =
                  { world with
                      Brief =
                          Some
                              { Premise = "The tides no longer go out."
                                MainQuest = "Find the Tide Witch."
                                People =
                                  [ { Name = "Quill"
                                      Pronouns = None
                                      Nature = "a harbourmaster" } ]
                                Places =
                                  [ { Name = "Hollow Reef"
                                      About = "a ring of black rock"
                                      Safe = false } ]
                                Scale = StoryScale.Full } }

              let events, problem =
                  Expect.wantOk
                      (run (
                          ArcStep.draft
                              (fakeWriter [ spine ]).Writer
                              asked
                              []
                              asked.PartyLocation
                              0
                              CancellationToken.None
                      ))
                      "drafted"

              Expect.isNone problem "whole"
              let names = (Evolve.fold asked events).Arc.Value.Cast |> List.map _.Name
              Expect.containsAll names [ "Quill"; "Hollow Reef" ] "asked for"
              Expect.isFalse (List.contains "Idle Extra" names) "the writer's own extra is still dropped"
          }

          test "a part that fails a check is redrafted once with the question named; a second failure is kept and noted" {
              let fake = fakeWriter [ spine ]
              let noted = ConcurrentQueue<string>()

              // The opening's situation fails the under-way check every time; every other check passes.
              let writer =
                  { fake.Writer with
                      Odds =
                          fun _ _ question _ ->
                              let text = question [ "YES"; "NO" ]
                              let yes = text.StartsWith "Opening situation" |> not

                              let odds =
                                  Some(Map [ "YES", (if yes then 1.0 else 0.0); "NO", (if yes then 0.0 else 1.0) ])

                              Task.FromResult [ odds; odds ]
                      Noted = noted.Enqueue }

              let result = run (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None)
              Expect.isOk result "kept"
              Expect.equal (agents fake) [ "spine"; "spine"; "detail"; "routes" ] "one redraft, no loop"
              let again = fake.Asked |> Seq.filter (fst >> (=) "spine") |> Seq.item 1 |> snd
              Expect.stringContains again "FAILED A CHECK" "told"
              Expect.stringContains again ArcPrompts.underWayFailed "the question named"
              Expect.equal (List.ofSeq noted) [ "underWay fired"; "underWay kept" ] "noted"
          }

          test "the reviser's schema keeps every field outside an act break, so a reply to it reads (smoke run fault)" {
              let ids: Schema.ReviseIds =
                  { Beats = [ "a2" ]
                    Nodes = [ "a2" ]
                    Cast = [ "k1" ]
                    Unbound = []
                    World = []
                    Acts = [ 1; 2; 3 ]
                    ActBreak = false }

              let text = Schema.arcRevision ids
              let root = nonNull (System.Text.Json.Nodes.JsonNode.Parse text)
              let properties = (nonNull root["properties"]).AsObject()

              let maxItems (field: string) =
                  let list = nonNull properties[field]
                  (nonNull list["maxItems"]).GetValue<int>()

              for field in
                  [ "Rewords"
                    "Routes"
                    "Recasts"
                    "Replacements"
                    "Owners"
                    "Moves"
                    "Turns"
                    "Beats"
                    "Throughline" ] do
                  Expect.isTrue (properties.ContainsKey field) $"{field} is in the schema"

              Expect.equal (maxItems "Beats") 0 "no new beats mid-act"
              Expect.equal (maxItems "Replacements") 0 "nothing unbound to replace"

              let reply =
                  """{"Rewords":[{"Beat":"a2","What":"x"}],"Routes":[],"Recasts":[],"Replacements":[],"Owners":[],"Moves":[],"Turns":[],"Beats":[],"Throughline":[]}"""

              Expect.isOk (Json.deserialize<ArcDraft.Revision> reply) "reads"
          }

          test "a refused spine is asked again with code's problems; twice refused is an error" {
              let bad =
                  { spine with
                      Acts = List.truncate 2 spine.Acts }

              let fake = fakeWriter [ bad; spine ]
              let result = run (ArcStep.draft fake.Writer world [] world.PartyLocation 0 CancellationToken.None)
              Expect.isOk result "the retry passes"
              let again = fake.Asked |> Seq.item 1 |> snd
              Expect.stringContains again "YOUR LAST DRAFT HAD THESE PROBLEMS" "told why"
              Expect.stringContains again "2 acts" "the problem"
              let failing = fakeWriter [ bad ]
              let failed = run (ArcStep.draft failing.Writer world [] world.PartyLocation 0 CancellationToken.None)
              Expect.isError failed "no arc"
              Expect.equal (agents failing) [ "spine"; "spine" ] "two tries"
          }

          test "the opening's people are made where the story starts and bound; the brief is the situation" {
              let opened = Evolve.fold Evolve.empty (openingPage ()).Events
              let netta = opened.Characters.Values |> Seq.find (fun who -> who.Name = "Netta Crane")
              Expect.equal netta.Location opened.PartyLocation "at the start"
              let entry = opened.Arc.Value.Cast |> List.find (fun entry -> entry.Name = "Netta Crane")
              Expect.equal entry.Bound (Some(Character netta.Id, 0)) "bound"

              Expect.equal
                  (ArcPrompts.openingBrief opened)
                  "\nThis is already happening as the book opens: show it under way on this page, the people here in the middle of it, and the party arriving into it: situation-at-the-opening"
                  "brief"
          }

          test "after the opening: the start place is judged, the aim becomes a secret and the front a clock" {
              let fake = fakeWriter [ spine ]
              let result = step (plotter (fun _ -> false) fake) [ openingPage () ]
              Expect.contains (agents fake) "safecheck" "the start place is asked"
              Expect.contains result.Arc (PlaceJudged(world.PartyLocation, false)) "not safe"
              let notebook = Expect.wantSome result.Notebook "recorded"
              Expect.equal (notebook.Secrets |> List.map _.Truth) [ "lead-to node-one-event" ] "the aim's lead"
              Expect.equal (notebook.Clocks |> List.map _.Name) [ "front of act-one-question?" ] "the front"
          }

          test
              "the aim's clue routes are sited at once: an unsited entry is made where the party is and bound (Ryan: Site clues at once)" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun _ -> false) fake
              let result = step calls [ openingPage () ]
              let after = Evolve.ofPages (recorded result [ openingPage () ])
              let ledger = after.Items.Values |> Seq.tryFind (fun item -> item.Name = "Salt Ledger")
              let made = Expect.wantSome ledger "the ledger is made"
              Expect.equal made.Holder (InLocation after.PartyLocation) "where the party is"
              let entry = after.Arc.Value.Cast |> List.find (fun entry -> entry.Name = "Salt Ledger")
              Expect.equal entry.Bound (Some(Item made.Id, 0)) "bound"
              Expect.isEmpty (StoryArc.unsited after) "nothing left to site"
              let secret = after.Notebook.Secrets |> List.find (fun secret -> secret.Truth = "lead-to node-one-event")
              Expect.equal secret.Clues.Length 3 "all three routes are clues now"
          }

          test "what the arc makes shows the players no role, and stays hidden until a page names it (#238)" {
              let fake = fakeWriter [ spine ]
              let opening = openingPage ()
              let pages = recorded (step (plotter (fun _ -> false) fake) [ opening ]) [ opening ]
              let after = Evolve.ofPages pages
              let netta = after.Characters.Values |> Seq.find (fun character -> character.Name = "Netta Crane")
              let ledger = after.Items.Values |> Seq.find (fun item -> item.Name = "Salt Ledger")

              for text in [ netta.Description; netta.Visual; ledger.Description ] do
                  Expect.isFalse (text.Contains "role-of") $"no role in '{text}'"

              Expect.equal netta.Concept "role-of-netta" "the role stays on the DM's side"

              // The opening's people are page 0's own events, the sited ledger the plot step's.
              let hidden = PlayersView.unrevealed pages "" after
              Expect.contains hidden (EntityRef.Character netta.Id) "Netta, made on the opening page"
              Expect.contains hidden (EntityRef.Item ledger.Id) "the ledger, a thing"

              let named narration = PlayersView.unrevealed (pages @ [ { blank 1 with Narration = narration } ]) "" after

              Expect.contains
                  (named "Nettacrane and the Salt Ledgers wait.")
                  (EntityRef.Character netta.Id)
                  "whole words"

              let shown = named "Netta Crane holds out the Salt Ledger."
              Expect.isFalse (shown.Contains(EntityRef.Character netta.Id)) "Netta, named on a page"
              Expect.isFalse (shown.Contains(EntityRef.Item ledger.Id)) "the ledger, named on a page"

              let players = PlayersView.world pages after
              Expect.isTrue (players.Items[ledger.Id].Tags.Contains "hidden") "hidden in the players' world"
              Expect.isFalse (after.Items[ledger.Id].Tags.Contains "hidden") "never in the world itself"
          }

          test "the beat question: asked about the next turn line's beat; YES in both orders reaches it" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun agent -> agent = "beatcheck") fake
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]
              // Open the aim (node-one-event needs nobody, so its line is due at once).
              let opened =
                  { blank 1 with
                      Arced = Some [ BeatOpened(BeatKey "a2", 1) ]
                      Narration = "one" }

              let before = Evolve.ofPages (opening @ [ opened ])
              Expect.equal (StoryArc.nextTurn before |> Option.map _.Key) (Some(BeatKey "a2")) "the next turn"
              let note = NotebookPrompts.notebookNote before (opening @ [ opened ]) false false

              Expect.stringContains
                  note
                  "THE STORY'S NEXT TURN, if the party's action allows it here: node-one-event"
                  "in the note"

              let page =
                  { blank 2 with
                      Input = "We look."
                      Beat = "It happens."
                      Narration = "two" }

              let result = step calls (opening @ [ opened; page ])
              Expect.contains (agents fake) "beatcheck" "asked"
              Expect.contains result.Arc (BeatReached(BeatKey "a2", 2)) "reached"
          }

          test "an event that waits at a place is not pushed at the party; one that waits for a person is (#469)" {
              let pushes (placed: bool) =
                  let opening, beat, far = placedPages ()
                  let made = Evolve.ofPages [ opening ]
                  let arc = made.Arc.Value
                  let oriel = arc.Cast |> List.find (fun entry -> entry.Name = "Oriel Vane")
                  let tower = LocationId "far-tower"

                  let person =
                      { (made.Characters.Values |> Seq.find (fun who -> who.Name = "Netta Crane")) with
                          Id = CharacterId "oriel-vane"
                          Name = "Oriel Vane"
                          Location = tower }

                  // The far event is the only smaller one left, so the story leans on it.
                  let gone =
                      StoryArc.beatsOf 1 arc
                      |> List.filter (fun other -> not other.Turn && other.Key <> far.Key)
                      |> List.map (fun other -> BeatGone(other.Key, 1))

                  let waiting =
                      { blank 1 with
                          Events = [ CharacterCreated person ]
                          Arced =
                              Some(
                                  [ CastBound(CastKey "far", EntityRef.Location tower, 1)
                                    CastBound(oriel.Key, Character person.Id, 1)
                                    BeatOpened(far.Key, 1) ]
                                  @ gone
                              ) }

                  let events =
                      opening.Events
                      |> List.map (fun event ->
                          match event with
                          | ActDetailed(act, beats, cast) when not placed ->
                              let beats =
                                  beats
                                  |> List.map (fun other ->
                                      if other.Key = far.Key then { other with Needs = [ oriel.Key ] } else other)

                              ActDetailed(act, beats, cast)
                          | other -> other)

                  let pages =
                      [ { opening with Events = events }; waiting ]
                      @ [ for number in 2 .. StoryArc.openWait + 2 -> blank number ]

                  let arced, _ = ArcStep.after pages (Evolve.ofPages pages).Notebook
                  arced |> List.exists (fun event -> event.IsBeatPushed)

              Expect.isTrue (pushes false) "the control: one that waits for a person comes to the party"
              Expect.isFalse (pushes true) "one that waits at a place does not"
          }

          test "no push of the main arc on a side quest's page, though the count before it calls for one (#227)" {
              let arc = Evolve.fold world (drafted ())
              let blank = openingPage ()

              let at number events =
                  { blank with
                      Number = number
                      Events = events }

              let idle =
                  { blank with
                      Events = blank.Events @ [ PlaceJudged(world.PartyLocation, false) ] }
                  :: [ for number in 1 .. 2 * StoryArc.driftAfter -> at number [] ]

              let pushes pages =
                  ArcStep.after pages arc.Notebook
                  |> fst
                  |> List.exists (fun event ->
                      match event with
                      | BeatPushed _ -> true
                      | _ -> false)

              Expect.isTrue (pushes idle) "sixteen idle pages push"

              // Nothing of it is here: its cast is empty.
              let side: SideQuest =
                  { Key = SideKey "s1"
                    Hook = HookKey "h1"
                    Quest = QuestId "q"
                    Shape = Fetch
                    Stakes = { Who = CastKey "s1k1"; Loses = "x" }
                    HandIn = None
                    Cast = []
                    Beats = [ sideBeat "s1b1" None ]
                    Drafted = 17
                    Stage = SideRunning }

              let during = idle @ [ at 17 (SideQuests.drafted side 17); at 18 [] ]
              Expect.isFalse (pushes during) "not while it is served"

              // Page 16's push was held back: the count is past sixteen when the main story is served again.
              let over = during @ [ at 19 [ QuestServed(None, 19) ]; at 20 [] ]
              Expect.equal (StoryArc.drift over) (2 * StoryArc.driftAfter + 2) "eighteen"
              Expect.isTrue (pushes over) "the push still comes"

              let pushed =
                  match ArcStep.after over arc.Notebook with
                  | events, notebook ->
                      List.updateAt
                          (over.Length - 1)
                          { List.last over with
                              Arced = Some events
                              Plotted = Some notebook }
                          over

              Expect.isFalse (pushes (pushed @ [ at 21 [] ])) "once"
          }

          test "the side-quest events survive the log (#227)" {
              let key = SideKey "s1"

              let side handIn stage : SideQuest =
                  { Key = key
                    Hook = HookKey "h1"
                    Quest = QuestId "q"
                    Shape = Hunt
                    Stakes = { Who = CastKey "s1k1"; Loses = "x" }
                    HandIn = handIn
                    Cast = []
                    Beats = [ sideBeat "s1b1" (Some 3); sideBeat "s1b2" None ]
                    Drafted = 2
                    Stage = stage }

              let hook holder : Hook =
                  { Key = HookKey "h1"
                    Title = "t"
                    Goal = "g"
                    Holder = holder
                    Pay = Rich
                    Taken = Some(QuestId "q", 2)
                    Place = None }

              let place, person = LocationId "inn", CharacterId "tam"

              let events =
                  [ HubJudged(place, true)
                    HooksSeeded(place, 1, [])
                    HooksSeeded(place, 1, [ hook (ContactPlace place); hook (ContactPerson person) ])
                    HookTaken(HookKey "h1", QuestId "q", 2)
                    SideQuestDrafted(side None SideRunning)
                    SideQuestDrafted(side (Some(ContactPerson person)) (SideReturning 4))
                    SideQuestDrafted(side (Some(ContactPlace place)) (SideEnded(5, Broken)))
                    QuestServed(Some key, 2)
                    QuestServed(None, 3)
                    SideQuestReturning(key, 4)
                    SideQuestEnded(key, Rewarded, 5) ]

              Expect.equal (Json.deserialize<Event list>(Json.serialize events)) (Ok events) "read back"
          }

          test "without the jobs' writer no place is asked about work and no job is written (#272, until slice 4)" {
              let fake = fakeWriter [ spine ]
              let result = step (plotter (fun _ -> true) fake) [ openingPage () ]
              Expect.contains (agents fake) "safecheck" "the safe-place question is"
              Expect.isFalse (agents fake |> List.contains "hubcheck") "never asked"

              Expect.isEmpty
                  (result.Arc |> List.filter (fun event -> event.IsHooksSeeded || event.IsHubJudged))
                  "nothing recorded"
          }

          test
              "a hub's jobs: asked about once, written by the arc writer, offered in the note, taken when the party agrees (#272)" {
              let offers = ConcurrentQueue<string list>()

              let fake jobs =
                  let fake = fakeWriter [ spine ]

                  { fake with
                      Writer =
                          { fake.Writer with
                              Hooks =
                                  Some(fun holders prompt _ ->
                                      offers.Enqueue holders
                                      fake.Asked.Enqueue("hooks", prompt)
                                      Task.FromResult jobs) } }

              let place = Id.location world.PartyLocation

              let job title : SideDraft.Hook =
                  { Title = title
                    Goal = "goal-of-the-job"
                    Holder = place
                    Pay = Small }

              let written = fake (Ok { Hooks = [ job "The Lost Net"; job "The Loud Ghost" ] })
              let result = step (plotter (fun agent -> agent = "hubcheck") written) [ openingPage () ]
              Expect.contains result.Arc (HubJudged(world.PartyLocation, true)) "a hub"
              Expect.contains (Seq.head offers) place "the place can hold a job"
              let opened = recorded result [ openingPage () ]
              let known = Evolve.ofPages opened
              Expect.equal (known.Hooks |> List.map _.Title) [ "The Lost Net"; "The Loud Ghost" ] "kept"

              let note = NotebookPrompts.notebookNote known opened false false
              Expect.stringContains note "\"The Lost Net\"" "the title"
              Expect.stringContains note "goal-of-the-job" "the goal"

              let hubsAsked () = agents written |> List.filter ((=) "hubcheck") |> List.length
              let first = hubsAsked ()

              let next =
                  opened
                  @ [ { blank 1 with
                          Input = "words-of-the-player" } ]

              let refused = step (plotter (fun _ -> false) written) next
              Expect.isFalse (refused.Arc |> List.exists _.IsHookTaken) "not agreed"

              let taking = step (plotter (fun agent -> agent = "takencheck") written) next
              Expect.contains taking.Arc (HookTaken(HookKey "h1", QuestId "the-lost-net", 1)) "the first yes takes it"

              Expect.equal
                  (taking.Arc |> List.filter (fun event -> event.IsQuestStarted || event.IsHookTaken) |> List.length)
                  2
                  "one job, its quest made from it"

              let asked = written.Asked |> Seq.filter (fst >> (=) "takencheck") |> Seq.map snd |> Seq.toList

              Expect.equal asked.Length 3 "both jobs, then the first alone"
              Expect.stringContains asked.Head "words-of-the-player" "what the player wrote"
              Expect.equal (hubsAsked ()) first "no place is asked about twice"

              let after = opened @ [ { blank 1 with Arced = Some taking.Arc } ]

              let next = NotebookPrompts.notebookNote (Evolve.ofPages after) after false false
              Expect.isFalse (next.Contains "JOBS ON OFFER") "one job at a time"

              let away = fake (Ok { Hooks = [ job "The Lost Net" ] })
              let nothing = step (plotter (fun _ -> false) away) [ openingPage () ]
              Expect.contains nothing.Arc (HubJudged(world.PartyLocation, false)) "not a hub"
              Expect.isFalse (agents away |> List.contains "hooks") "no job is written"

              let failing = fake (Error "no model")
              let failed = step (plotter (fun agent -> agent = "hubcheck") failing) [ openingPage () ]
              Expect.isEmpty (failed.Arc |> List.filter _.IsHooksSeeded) "asked for again after the next page"
              Expect.stringContains (Expect.wantSome failed.Problem "said") "the jobs" "the reason"
              Expect.isSome failed.Notebook "the step goes on"
          }

          test "the jobs' schema offers two or three, held by the ids given" {
              let schema = Schema.jobHooks [ "old-tam"; "cliff-foot" ]
              Expect.stringContains schema "\"old-tam\"" "an id"
              Expect.stringContains schema "\"minItems\":2" "at least two"
              Expect.stringContains schema "\"maxItems\":3" "at most three"
          }

          test "a turning point given to the page ends its act there, and the act's break is revised" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun _ -> false) fake
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]

              let page =
                  { blank 1 with
                      Events =
                          [ BeatGiven(BeatKey "a1", 1); BeatReached(BeatKey "a1", 1); ActEnded(1, 1); ActBegan(2, 1) ]
                      Narration = "one" }

              step calls (opening @ [ page ]) |> ignore
              Expect.contains (agents fake) "revise" "the act break revision is asked"
          }

          test "a failed place question is said, and the event is put at the start" {
              let fake = fakeWriter [ spine ]

              let writer =
                  { fake.Writer with
                      Where = fun _ _ _ -> Task.FromResult(Error "transport: gone") }

              let _, problem =
                  Expect.wantOk
                      (run (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None))
                      "drafted"

              // No place is cast by this spine, so only the start is offered and it is still asked.
              Expect.stringContains (Expect.wantSome problem "a problem line") "transport: gone" "why"
          }

          test "the turning point ends the act; the next act is detailed in the same step" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun agent -> agent = "beatcheck") fake
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]

              let oriel =
                  (Evolve.ofPages opening).Arc.Value.Cast |> List.find (fun entry -> entry.Name = "Oriel Vane")

              let made = Evolve.ofPages opening

              let person =
                  { (made.Characters.Values |> Seq.find (fun who -> who.Name = "Netta Crane")) with
                      Id = CharacterId "oriel-vane"
                      Name = "Oriel Vane" }

              let ready =
                  { blank 1 with
                      Events = [ CharacterCreated person ]
                      Arced =
                          Some
                              [ CastBound(oriel.Key, Character person.Id, 1)
                                BeatReached(BeatKey "a2", 1)
                                BeatReached(BeatKey "a3", 1)
                                BeatOpened(BeatKey "a1", 1) ]
                      Narration = "one" }

              let page = { blank 2 with Narration = "two" }
              let result = step calls (opening @ [ ready; page ])
              Expect.contains result.Arc (ActEnded(1, 2)) "act 1 ends"
              Expect.contains result.Arc (ActBegan(2, 2)) "act 2 begins"
              Expect.isTrue (result.Arc |> List.exists (fun event -> event.IsActDetailed)) "act 2 detailed"
              Expect.contains (agents fake) "revise" "the act break revision is asked"
          }

          test "after the last act's turning point the next turn page closes the book" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun _ -> false) fake
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]

              let ended =
                  { blank 1 with
                      Arced = Some [ ActEnded(1, 1); ActBegan(2, 1); ActEnded(2, 1); ActBegan(3, 1); ActEnded(3, 1) ]
                      Narration = "one" }

              let before = Evolve.ofPages (opening @ [ ended ])
              Expect.isTrue (StoryArc.closing before) "closing"

              Expect.stringContains
                  (NotebookPrompts.notebookNote before (opening @ [ ended ]) false false)
                  "THE STORY ENDS ON THIS PAGE"
                  "the closing line"

              let result = step calls (opening @ [ ended; { blank 2 with Narration = "two" } ])
              Expect.contains result.Arc (BookClosed 2) "closed"
          }

          test "a revision that falls due on an aftermath (#389) is asked for there, not lost" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun _ -> false) fake
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]

              let quiet =
                  [ for number in 1 .. StoryArc.driftAfter - 2 ->
                        { blank number with
                            Narration = $"quiet {number}" } ]

              let number = StoryArc.driftAfter - 1

              let fall =
                  { blank number with
                      Events = allFall (Evolve.ofPages opening) }

              let before = opening @ quiet @ [ fall ]

              let made =
                  Expect.wantSome
                      (Aftermath.after (fun _ -> true) 7UL (number + 1) (Evolve.ofPages before))
                      "an aftermath is owed"

              let pages =
                  before
                  @ [ { blank (number + 1) with
                          Events = made.Events } ]

              Expect.isTrue (Aftermath.outsidePlot pages) "outside the plot"
              Expect.isSome (StoryArc.trigger pages) "drift falls due on it"
              fake.Asked.Clear()
              step calls pages |> ignore
              Expect.equal (agents fake) [ "revise" ] "the reviser is asked, and nothing else"
          }

          test "the book does not close on an aftermath (#389): the next page is told to end it, and closes it" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun _ -> false) fake
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]

              let fall =
                  { blank 1 with
                      Events = allFall (Evolve.ofPages opening)
                      Arced = Some [ ActEnded(1, 1); ActBegan(2, 1); ActEnded(2, 1); ActBegan(3, 1); ActEnded(3, 1) ]
                      Narration = "one" }

              let made =
                  Expect.wantSome
                      (Aftermath.after (fun _ -> true) 7UL 2 (Evolve.ofPages (opening @ [ fall ])))
                      "an aftermath is owed"

              let pages =
                  opening
                  @ [ fall
                      { blank 2 with
                          Events = made.Events
                          Narration = "two" } ]

              let pages = recorded (step calls pages) pages
              let after = Evolve.ofPages pages
              Expect.isFalse (StoryArc.closed after) "still open"

              Expect.stringContains
                  (NotebookPrompts.notebookNote after pages false false)
                  "THE STORY ENDS ON THIS PAGE"
                  "told"

              let result = step calls (pages @ [ { blank 3 with Narration = "three" } ])
              Expect.contains result.Arc (BookClosed 3) "closed on the page that was told"
          }

          test
              "the Narrator sees no arc role and nothing the arc made that no words named; the Resolver's slice keeps them (#239)" {
              let fake = fakeWriter [ spine ]
              let opening = openingPage ()
              let pages = recorded (step (plotter (fun _ -> false) fake) [ opening ]) [ opening ]
              let after = Evolve.ofPages pages
              let full = Slice.stateSlice after pages
              Expect.stringContains full "role-of-netta" "the Resolver's slice keeps the role"
              Expect.stringContains full "Salt Ledger" "and the sited ledger"
              let narrator = Slice.playersSlice (PlayersView.seen pages "" after) pages

              for words in [ "role-of"; "Netta Crane"; "Salt Ledger" ] do
                  Expect.isFalse (narrator.Contains words) $"the Narrator's slice holds no '{words}'"

              // The beat (or summary, or shot) brings them in: the Narrator sees them, never the role.
              let named = Slice.playersSlice (PlayersView.seen pages "Netta Crane lifts the Salt Ledger." after) pages

              Expect.stringContains named "Netta Crane" "named by the page's words"
              Expect.stringContains named "Salt Ledger" "the ledger too"
              Expect.isFalse (named.Contains "role-of") "still no role"
          }

          test "a page that brings one of the cast in with their role: the Narrator sees them, never the role (#489)" {
              let opening = openingPage ()
              let pages = recorded (step (plotter (fun _ -> false) (fakeWriter [ spine ])) [ opening ]) [ opening ]
              let before = Evolve.ofPages pages

              let context: Decide.Context =
                  { Rng = Rng.seeded 1UL
                    AttackedThisPage = Set.empty
                    Denials = None
                    MayStopFighting = Set.empty
                    RoundPage = false
                    Budget = Decide.Budget.Unchecked }

              let after, events, refused =
                  Decide.applyOps
                      context
                      before
                      [ CreateCharacter
                            { Name = "Oriel Vane"
                              Pronouns = None
                              Concept = "role-of-oriel"
                              Visual = "a thin man with ringed fingers"
                              Description = "Role of Oriel."
                              StatBlock = None
                              Attitude = Indifferent
                              Place = Place "here"
                              Carrying = [] } ]

              Expect.isEmpty refused "made"
              Expect.stringContains (Slice.stateSlice after pages) "role-of-oriel" "the Resolver's slice keeps the role"
              let narrator = Slice.playersSlice (PlayersView.seenOn pages events "Oriel Vane waits." after) pages
              Expect.stringContains narrator "Oriel Vane" "seen"

              for words in [ "role-of-oriel"; "Role of Oriel" ] do
                  Expect.isFalse (narrator.Contains words) $"no '{words}'"

              // What happened on the page is told beside the state (#504).
              let oriel = (after.Characters.Values |> Seq.find (fun person -> person.Name = "Oriel Vane")).Id
              let look text = UpdateDescription(EntityRef.Character oriel, text)
              let _, looks, _ = Decide.applyOps context after [ look "Role of Oriel, now afraid."; look "He sweats." ]
              let told = events @ looks
              let seen = PlayersView.seenOn pages told "Oriel Vane waits." (Evolve.fold before told)
              let facts = Slice.playersFacts seen before (Evolve.fold before told) told |> String.concat "\n"
              Expect.stringContains facts "Oriel Vane appears: a thin man with ringed fingers" "by their look"
              Expect.stringContains facts "Now afraid." "what else the page says of them is told"
              Expect.stringContains facts "He sweats." "a look of its own is told"
              Expect.isFalse (facts.Contains "Role of Oriel") "never by their role"
          }

          test "the Interpreter's request names nothing the arc made that no words named, and no role (#247)" {
              let fake = fakeWriter [ spine ]
              let opening = openingPage ()
              let pages = recorded (step (plotter (fun _ -> false) fake) [ opening ]) [ opening ]
              let after = Evolve.ofPages pages
              let input = "Mira looks around the harbour."
              let schema, prompt = Interpret.interpretRequest after (Interpret.view after pages) input

              let made =
                  pages
                  |> List.collect (fun page -> page.Events @ (page.Arced |> Option.defaultValue []))
                  |> List.choose (fun event ->
                      match event with
                      | CharacterCreated who when who.Name = "Netta Crane" -> Some(Id.character who.Id, who.Name)
                      | ItemCreated thing when thing.Name = "Salt Ledger" -> Some(Id.item thing.Id, thing.Name)
                      | _ -> None)

              Expect.equal (made |> List.map snd |> List.sort) [ "Netta Crane"; "Salt Ledger" ] "the arc made both"
              Expect.isFalse (prompt.Contains "role-of") "no role"

              for id, name in made do
                  Expect.isFalse (prompt.Contains name) $"the prompt holds no '{name}'"
                  Expect.isFalse (schema.Contains $"\"{id}\"") $"the grammar holds no '{id}'"

              // Once a page's words name them, the players know them, and so does the Interpreter (never the role).
              let told =
                  pages
                  @ [ { blank pages.Length with
                          Narration = "Netta Crane lifts the Salt Ledger." } ]

              let knownSchema, knownPrompt = Interpret.interpretRequest after (Interpret.view after told) input

              for id, name in made do
                  Expect.stringContains knownPrompt name $"named: the prompt shows '{name}'"
                  Expect.stringContains knownSchema $"\"{id}\"" $"named: the grammar offers '{id}'"

              Expect.isFalse (knownPrompt.Contains "role-of") "still no role"
          }

          test "the target question offers no unnamed arc-made person, and no arc role in any label (#247)" {
              let fake = fakeWriter [ spine ]
              let opening = openingPage ()
              let pages = recorded (step (plotter (fun _ -> false) fake) [ opening ]) [ opening ]
              let after = Evolve.ofPages pages

              let check =
                  { Actor = after.Party.Head
                    Intent = "looks around"
                    Kind = Check("to look", SkillCheck Perception, Medium, Normal, None) }

              let labels (pages: Page list) =
                  Obstacles.offered (Interpret.view after pages).Seen.World check
                  |> List.map (fun candidate -> Id.obstacle candidate.Id + " " + candidate.Label)
                  |> String.concat "\n"

              let realLabels =
                  Obstacles.here after |> List.map (fun candidate -> candidate.Label) |> String.concat "\n"

              Expect.stringContains realLabels "role-of" "the real candidates carry the arc's role"
              let unnamed = labels pages
              Expect.isFalse (unnamed.Contains "role-of") "no role"
              Expect.isFalse (unnamed.Contains "Netta Crane") "no unnamed arc-made person"

              let told =
                  pages
                  @ [ { blank pages.Length with
                          Narration = "Netta Crane waves from the quay." } ]

              let named = labels told
              Expect.stringContains named "Netta Crane" "named: offered"
              Expect.isFalse (named.Contains "role-of") "named: still no role"
          }

          test "the opening's storyteller sees the opening's people, not their role (#239)" {
              let opening = openingPage ()
              let opened = Evolve.fold Evolve.empty opening.Events
              let slice = Slice.playersSlice (PlayersView.seen [ opening ] "Netta Crane" opened) []
              Expect.stringContains slice "Netta Crane" "shown: the brief asks for the people here"
              Expect.isFalse (slice.Contains "role-of") "no role"
              let unnamed = Slice.playersSlice (PlayersView.seen [ opening ] "" opened) []
              Expect.isFalse (unnamed.Contains "Netta Crane") "the opening names them, or nothing shows them"
          }

          test "the players' prompts hold no arc: the state slice, and the note before anything is due" {
              let opened = Evolve.fold Evolve.empty (openingPage ()).Events
              let slice = Slice.stateSlice opened [ openingPage () ]

              for words in
                  [ "throughline-secret-words"
                    "ending-question-words"
                    "turn-one-event"
                    "node-two-event"
                    "role-of-oriel"
                    "lead-to" ] do
                  Expect.isFalse (slice.Contains words) $"the slice holds no '{words}'"

              let note = NotebookPrompts.notebookNote opened [ openingPage () ] false false

              for words in
                  [ "throughline-secret-words"
                    "ending-question-words"
                    "turn-one-event"
                    "node-one-event"
                    "act-one-question" ] do
                  Expect.isFalse (note.Contains words) $"the note holds no '{words}'"
          } ]

// ---------- The revealed look (#243, docs/design/revealed-look.md) ----------

/// A fake look writer: every prompt is kept; the answer is `answer prompt`.
let private lookWriter (prompts: ConcurrentQueue<string>) (answer: string -> Result<string, string>) : LookStep.Writer =
    fun _ prompt _ ->
        prompts.Enqueue prompt
        Task.FromResult(answer prompt)

let private withLooks (writer: LookStep.Writer) (calls: PlotStep.Plotter) = { calls with Looks = Some writer }

/// The opening page with the arc drafted from `drafting` and the opening's people made.
let private openingFrom (drafting: ArcDraft.Spine) =
    let fake = fakeWriter [ drafting ]

    let events, _ =
        Expect.wantOk (run (ArcStep.draft fake.Writer world [] world.PartyLocation 0 CancellationToken.None)) "drafted"

    let people = ArcStep.openingPeople (Evolve.fold world events)

    { blank 0 with
        Events = setupEvents @ events @ people }

let private person (world: World) name = world.Characters.Values |> Seq.find (fun character -> character.Name = name)

let private thing (world: World) name = world.Items.Values |> Seq.find (fun item -> item.Name = name)

/// The pages with the step's results on the last one, as the store merges them (its looks after its arc's events).
let private recordedWithLooks (result: PlotStep.PlotStep) (pages: Page list) =
    recorded
        { result with
            Arc = result.Arc @ result.Looks }
        pages

/// The opening and its plot step (no looks: nothing is named yet), then a turn page whose words name Netta and the
/// ledger.
let private namingPages (calls: PlotStep.Plotter) (opening: Page) =
    let opened = recorded (step { calls with Looks = None } [ opening ]) [ opening ]

    opened
    @ [ { blank 1 with
            Input = "We look around."
            Narration = "Netta Crane, gaunt and grey-haired, holds out the Salt Ledger." } ]

[<Tests>]
let lookTests =
    testList
        "revealed look step"
        [ test "what an arc person sells is asked by their look, once it is written, and never by their role (#328)" {
              let fake = fakeWriter [ spine ]
              let questions = ConcurrentQueue<string>()

              let calls =
                  { plotter (fun _ -> false) fake with
                      Shops =
                          Some(fun _ question _ _ ->
                              questions.Enqueue question
                              Task.FromResult(Some(Map [ "NOTHING", 1.0 ]))) }

              let ofNetta () = questions |> Seq.filter _.Contains("Netta Crane") |> Seq.toList
              let looking = calls |> withLooks (lookWriter (ConcurrentQueue()) (fun _ -> Ok "a gaunt herb seller"))
              let named = namingPages calls (openingFrom spine)
              let after = recordedWithLooks (step looking named) named
              Expect.isEmpty (ofNetta ()) "not before the page names them, nor before their look"
              step looking (after @ [ blank 2 ]) |> ignore
              let asked = ofNetta ()
              Expect.isNonEmpty asked "then they are asked about"

              for question in asked do
                  Expect.stringContains question "a gaunt herb seller" "by the look"
                  Expect.isFalse (question.Contains "role-of") "not the role"
          }

          test "once a page names them, what the arc made gets a look written for it, never told the role (#243)" {
              let fake = fakeWriter [ spine ]
              let prompts = ConcurrentQueue<string>()
              let look = "a gaunt figure in a sea-grey cloak"
              let calls = plotter (fun _ -> false) fake |> withLooks (lookWriter prompts (fun _ -> Ok look))
              let opening = openingPage ()
              let first = step calls [ opening ]
              Expect.isEmpty first.Looks "no page names anyone yet: nothing is written blind"
              Expect.isEmpty (List.ofSeq prompts) "and the writer is not asked"

              let pages = namingPages calls opening
              let result = step calls pages
              Expect.isEmpty result.LookProblems "no problem"
              let after = Evolve.ofPages (recordedWithLooks result pages)
              let netta = person after "Netta Crane"
              let ledger = thing after "Salt Ledger"
              Expect.equal netta.Visual look "Netta is drawn from her look"
              Expect.equal netta.Description look "and described by it"
              Expect.equal netta.Concept "role-of-netta" "her role stays on the DM's side"
              Expect.equal ledger.Description look "the ledger has its look too"
              Expect.contains result.Looks (LookWritten(EntityRef.Character netta.Id, look, look)) "a look event"
              Expect.isFalse (result.Arc |> List.exists _.IsLookWritten) "kept apart from the arc's events"

              for prompt in prompts do
                  for secret in [ "role-of"; "throughline-secret-words"; "lead-to"; "situation-at-the-opening" ] do
                      Expect.isFalse (prompt.Contains secret) $"the writer is never told '{secret}'"

              let nettaPrompt = prompts |> Seq.find (fun prompt -> prompt.Contains "THE PERSON: Netta Crane")
              Expect.stringContains nettaPrompt "gaunt and grey-haired" "from the words that named her"

              Expect.isTrue
                  (prompts |> Seq.exists (fun prompt -> prompt.Contains "THE THING: Salt Ledger"))
                  "the ledger's"

              let named = Slice.playersSlice (PlayersView.seen pages "Netta Crane waits." after) pages
              Expect.stringContains named look "the Narrator sees her look"
          }

          test "the writer never reads a disguise or an aim: the role's and the wants' words stay the DM's (#243)" {
              let disguised =
                  { spine with
                      Cast =
                          spine.Cast
                          |> List.map (fun entry ->
                              if entry.Name = "Netta Crane" then
                                  { entry with
                                      Role = "a goblin spy posing as a halfling net-mender"
                                      Wants = "to see the elf queen dead" }
                              else
                                  entry) }

              // The request lists every people for everyone (#258), so the proof is that the secrets change nothing in it.
              let asked (drafting: ArcDraft.Spine) =
                  let prompts = ConcurrentQueue<string>()

                  let calls =
                      plotter (fun _ -> false) (fakeWriter [ drafting ])
                      |> withLooks (lookWriter prompts (fun _ -> Ok "a gaunt figure"))

                  step calls (namingPages calls (openingFrom drafting)) |> ignore
                  List.ofSeq prompts

              let prompts = asked disguised
              Expect.isNonEmpty prompts "asked"
              Expect.equal prompts (asked spine) "the same requests, whatever the role and the wants"

              for prompt in prompts do
                  for secret in [ "spy"; "net-mender"; "queen" ] do
                      Expect.isFalse (prompt.Contains secret) $"never '{secret}'"
          }

          test "a refusal is recorded and logged as a look's, not the plotter's; the next step asks again" {
              let fake = fakeWriter [ spine ]
              let prompts = ConcurrentQueue<string>()
              let failing = plotter (fun _ -> false) fake |> withLooks (lookWriter prompts (fun _ -> Error "away"))
              let pages = namingPages failing (openingPage ())
              let first = step failing pages
              Expect.isNone first.Problem "not the plotter's problem"
              Expect.contains first.LookProblems "the look of Netta Crane: away" "the look's"
              let netta = person (Evolve.ofPages pages) "Netta Crane"
              Expect.contains first.Looks (LookRefused(EntityRef.Character netta.Id, "away")) "recorded"
              let stored = recordedWithLooks first pages
              Expect.equal (person (Evolve.ofPages stored) "Netta Crane").Visual PlayersView.publicLook "plain still"

              let look = "a gaunt woman, grey hair tied back with net-cord"
              let working = plotter (fun _ -> false) fake |> withLooks (lookWriter prompts (fun _ -> Ok look))

              let next =
                  stored
                  @ [ { blank 2 with
                          Input = "We wait."
                          Narration = "Rain." } ]

              let second = step working next
              let after = Evolve.ofPages (recordedWithLooks second next)
              Expect.equal (person after "Netta Crane").Visual look "written at the next step"
          }

          test "a creature's look is its name, and the look writer is never asked for it (#258)" {
              let creatures =
                  { spine with
                      Cast =
                          spine.Cast
                          |> List.map (fun entry ->
                              if entry.Name = "Netta Crane" then { entry with Kind = ArcDraft.Creature } else entry) }

              let prompts = ConcurrentQueue<string>()

              let calls =
                  plotter (fun _ -> false) (fakeWriter [ creatures ])
                  |> withLooks (lookWriter prompts (fun _ -> Ok "a gaunt figure"))

              let pages = namingPages calls (openingFrom creatures)
              let result = step calls pages
              let netta = person (Evolve.ofPages (recordedWithLooks result pages)) "Netta Crane"
              Expect.equal (netta.Visual, netta.Description) ("Netta Crane", "Netta Crane") "its name alone, once named"
              Expect.isFalse (prompts |> Seq.exists _.Contains(": Netta Crane")) "never asked"
              Expect.isNonEmpty prompts "the others are"
          }

          test "a person is asked for fields, a place and a thing for one look, as before (#258)" {
              let fake = fakeWriter [ spine ]
              let kinds = ConcurrentQueue<CastKind * string>()

              let recording: LookStep.Writer =
                  fun ask prompt _ ->
                      kinds.Enqueue(ask.Kind, prompt)
                      Task.FromResult(Ok "a gaunt figure")

              let calls = plotter (fun _ -> false) fake |> withLooks recording
              step calls (namingPages calls (openingPage ())) |> ignore

              for kind, prompt in kinds do
                  Expect.equal (prompt.Contains "- Who: ") (kind = CastPerson) "fields for a person only"
                  Expect.equal (prompt.Contains "THE PERSON: ") (kind = CastPerson) "the kind is the entity's"

              Expect.isTrue (kinds |> Seq.exists (fun (kind, _) -> kind = CastPerson)) "a person asked"
              Expect.isTrue (kinds |> Seq.exists (fun (kind, _) -> kind = CastThing)) "a thing asked"

              // Every choice the schema offers is written out in the request, not picked blind.
              let personPrompt = kinds |> Seq.find (fun (kind, _) -> kind = CastPerson) |> snd

              for choices in
                  [ "one of Adult, Child, Band, Creature."
                    "one of Human, Dwarf, Elf, HalfElf, Halfling, Gnome, Orc, HalfOrc, Goblin, Hobgoblin, Kobold, Dragonborn, Tiefling, Goliath, Other."
                    "one of Young, MiddleAged, Old."
                    "one of Small, Slight, Tall, Sturdy, Stout, Average."
                    "one of CloudedEyes, MissingEye, MissingEar, MissingHand, ScarredFace, CrookedNose, WeatheredSkin, Freckles, Tattoo, NoMark." ] do
                  Expect.stringContains personPrompt choices "the whole list"

              // Pinned: the looks of places and things were measured with this request and schema (§6, §7 mark 6).
              let bible =
                  { world.Bible with
                      Genre = "Low fantasy."
                      Tone = "Grim." }

              for kind, heading, word in [ CastPlace, "PLACE", "place"; CastThing, "THING", "thing" ] do
                  Expect.equal
                      (LookPrompts.user
                          bible
                          { Kind = kind
                            Name = "Gull Tower"
                            Pronouns = None
                            Words = [ " Gull Tower leans. " ] })
                      (String.concat
                          "\n"
                          [ "THE WORLD: Low fantasy.. Grim."
                            ""
                            $"THE {heading}: Gull Tower"
                            ""
                            "THE STORY'S WORDS ABOUT IT:"
                            "- Gull Tower leans."
                            ""
                            $"WRITE NOW: Look: how the {word} looks, in one or two sentences." ])
                      $"a {word}'s request"

              Expect.equal
                  Schema.look
                  """{"type":"object","properties":{"Look":{"type":"string"}},"required":["Look"],"additionalProperties":false}"""
                  "and its schema"

              Expect.equal
                  (System.Security.Cryptography.SHA256.HashData(
                      System.Text.Encoding.UTF8.GetBytes LookPrompts.describer
                   )
                   |> System.Convert.ToHexString)
                  "61A582941BE71674D217F2CEC388AE63234F978C73C1BE49E1DD0622B0DAA46F"
                  "and its instructions (a hash: changing them needs a new measurement)"
          }

          test "looks alone are no notebook change: a step that only wrote looks leaves Notebook None (#243)" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun _ -> false) fake
              let pages = namingPages calls (openingPage ())
              // The step once without looks, to learn what it records of its own.
              let without = step calls pages
              let stored = recorded without pages

              let next =
                  stored
                  @ [ { blank 2 with
                          Input = "We wait."
                          Narration = "Netta Crane nods." } ]

              let plain = step calls next

              let withLooks' =
                  step (calls |> withLooks (lookWriter (ConcurrentQueue()) (fun _ -> Ok "a gaunt figure"))) next

              Expect.isNonEmpty withLooks'.Looks "looks written"
              Expect.equal withLooks'.Notebook plain.Notebook "the notebook is as it is without them"
              Expect.equal withLooks'.Arc plain.Arc "and the arc's events"
          }

          test "no looks after a round page (#243)" {
              let fake = fakeWriter [ spine ]
              let prompts = ConcurrentQueue<string>()

              let calls =
                  plotter (fun _ -> false) fake |> withLooks (lookWriter prompts (fun _ -> Ok "a gaunt figure"))

              let pages = namingPages calls (openingPage ())

              let round =
                  (List.truncate 1 pages)
                  @ [ { (List.last pages) with
                          Round = Some 1 } ]

              let result = step calls round
              Expect.isEmpty result.Looks "none"
              Expect.isEmpty (List.ofSeq prompts) "the writer is not asked"
          }

          test "a writer that does not answer within the looks' deadline is a refusal (#243)" {
              let fake = fakeWriter [ spine ]
              let pages = namingPages (plotter (fun _ -> false) fake) (openingPage ())
              let never: LookStep.Writer = fun _ _ _ -> TaskCompletionSource<_>().Task
              use limit = new CancellationTokenSource(System.TimeSpan.FromMilliseconds 50.0)
              let looks = run (LookStep.write never pages limit.Token)
              Expect.isNonEmpty looks.Events "something recorded"
              Expect.isTrue (looks.Events |> List.forall _.IsLookRefused) "every one a refusal"
              Expect.stringContains (List.head looks.Problems) "no look within the deadline" "said so"
          }

          test
              "no word check: a look that shares a word with the role is kept; the role never reaches the prompt (#243)" {
              let secretLedger =
                  { spine with
                      Cast =
                          spine.Cast
                          |> List.map (fun entry ->
                              if entry.Name = "Salt Ledger" then
                                  { entry with
                                      Role = "the smuggler's tally of bribes, bound in cracked leather" }
                              else
                                  entry) }

              let fake = fakeWriter [ secretLedger ]
              let prompts = ConcurrentQueue<string>()
              let look = "a thick ledger bound in cracked leather"
              let calls = plotter (fun _ -> false) fake |> withLooks (lookWriter prompts (fun _ -> Ok look))
              let pages = namingPages calls (openingFrom secretLedger)
              let result = step calls pages
              Expect.isEmpty result.LookProblems "nothing refused"
              let after = Evolve.ofPages (recordedWithLooks result pages)
              Expect.equal (thing after "Salt Ledger").Description look "kept: the shared words are what it looks like"

              for prompt in prompts do
                  for secret in [ "smuggler"; "bribes"; "cracked leather" ] do
                      Expect.isFalse (prompt.Contains secret) $"the writer is never told '{secret}'"
          }

          test
              "a look written in page N's step is a new portrait; a redraw of page N uses it, the first draw did not (#243)" {
              let fake = fakeWriter [ spine ]
              let look = "a gaunt figure in a sea-grey cloak"

              let calls =
                  plotter (fun _ -> false) fake |> withLooks (lookWriter (ConcurrentQueue()) (fun _ -> Ok look))

              let opening =
                  { openingPage () with
                      Narration = "Netta Crane mends a net." }

              let pages = recordedWithLooks (step calls [ opening ]) [ opening ]
              let netta = person (Evolve.ofPages pages) "Netta Crane"
              let looks = (Portraits.looksOf pages)[netta.Id]

              Expect.equal
                  (looks |> List.map (fun drawn -> drawn.Page, drawn.Text))
                  [ 0, PlayersView.publicLook; 0, look ]
                  "two looks on page 0: the plain one page 0's first picture was drawn with, then the step's"

              let paths = (Portraits.paths pages)[netta.Id]
              Expect.equal paths.Head (Portraits.original netta.Id) "the plain look's portrait"
              Expect.notEqual paths[1] paths.Head "hers is a portrait of its own, never the plain one on disk"
              let path, latest = (Portraits.at pages 0)[netta.Id]
              Expect.equal path paths[1] "a redraw of page 0 (and every later picture) sits the look from page 0's step"

              Expect.stringContains
                  (Illustrate.portraitPrompt "ink" (Portraits.drawn latest netta))
                  look
                  "and its prompt draws her look"

              let before = Portraits.looksOf [ opening ]
              Expect.equal before[netta.Id].Length 1 "a page with no plot step has one look, as before"
          } ]
