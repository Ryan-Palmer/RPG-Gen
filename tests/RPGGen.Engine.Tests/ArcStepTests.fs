/// The story arc's steps (#211, ArcStep and the arc's part of PlotStep.plotStep) with a fake model: the draft and its
/// retry, the opening's people, binds, judged places, the beat question and the act's end, and what the players'
/// prompts never hold.
module RPGGen.Engine.Tests.ArcStepTests

open System.Collections.Concurrent
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open FSharp.Control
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
          Happening = fun _ _ _ -> Task.FromResult(Error "none drafted")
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
          Hooks = None
          Noted = ignore } }

let private run (work: Task<'result>) = work.GetAwaiter().GetResult()

let private drafted () =
    let fake = fakeWriter [ spine ]

    let events, problem =
        Expect.wantOk (run (ArcStep.draft fake.Writer world [] world.PartyLocation 0 CancellationToken.None)) "drafted"

    Expect.isNone problem "whole"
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
      Looks = None }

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

let private agents (fake: Fake) = fake.Asked |> Seq.map fst |> Seq.filter ((<>) "arccheck") |> Seq.toList

/// Answers every structured request with `reply`.
let private answering (reply: string) =
    { new IChatClient with
        member _.GetResponseAsync(_, _, _) = Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))
        member _.GetStreamingResponseAsync(_, _, _) = failwith "not streamed"
        member _.GetService(_, _) = null
        member _.Dispose() = () }

/// Streams one of `replies` for each call in turn; a None call fails. `seen` gets each request's words.
let private narrating (seen: ResizeArray<string>) (replies: string option list) =
    let calls = ref 0

    { new IChatClient with
        member _.GetResponseAsync(_, _, _) = failwith "the narrator only streams"

        member _.GetStreamingResponseAsync(messages, _, _) =
            seen.Add(messages |> Seq.map _.Text |> String.concat "\n")
            let reply = replies[calls.Value]
            calls.Value <- calls.Value + 1

            taskSeq {
                match reply with
                | Some words -> yield ChatResponseUpdate(ChatRole.Assistant, words)
                | None -> failwith "the narrator is down"
            }

        member _.GetService(_, _) = null
        member _.Dispose() = () }

/// A turn whose page is where the party has just come to this arc's turning point (it names no place, so any new one).
let private arrivalTurn (seen: ResizeArray<string>) (opening: Page) (replies: string option list) =
    let start = Evolve.ofPages [ opening ]
    let there = LocationId "somewhere-new"

    let moved =
        { blank 1 with
            Events =
                [ LocationCreated
                      { Id = there
                        Name = "Somewhere New"
                        Description = ""
                        Visual = ""
                        Exits = []
                        Tags = Set.empty }
                  PartyMoved(there, start.Party) ]
            Input = "We go."
            Narration = "one" }

    // Bound as the plot step binds a page's new places.
    let moved =
        { moved with
            Events = moved.Events @ StoryArc.bind start 1 moved.Events }

    use http = new System.Net.Http.HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))
    let agent name client = Llm.agent client name "" 0.0f

    let action =
        { Actor = List.head start.Party
          Intent = "look about"
          Kind = NoRoll "looking" }

    let resolution: Resolution =
        { Beat = "The party looks about."
          Time = Moments 6
          Ops = []
          Illustration = { Shot = "a place"; Mood = "calm" }
          Summary = "They looked." }

    let engine =
        { Shared.create http Llm.defaults with
            Interpreter = agent "interpreter" (answering (Json.serialize { Actions = [ action ] }))
            Resolver = agent "resolver" (answering (Json.serialize resolution))
            Narrator = agent "narrator" (narrating seen replies) }

    let shown = ResizeArray<Shared.TurnEvent>()

    let page =
        Pipeline.turn engine PipelineTests.header [ opening; moved ] "We look." shown.Add CancellationToken.None
        |> run

    [ opening; moved ], Expect.wantOk page "played", List.ofSeq shown

[<Tests>]
let tests =
    testList
        "arc step"
        [ test "the draft: the spine, act 1's beats and their routes, as ArcDrafted and ActDetailed" {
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

              Expect.equal
                  (noted |> List.ofSeq |> List.filter (fun line -> line.StartsWith "underWay"))
                  [ "underWay fired"; "underWay kept" ]
                  "noted"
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
              let note = NotebookPrompts.notebookNote before (opening @ [ opened ]) false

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

          yield!
              [ false; true ]
              |> List.map (fun told ->
                  test
                      $"arriving at the turning point's place: written on the page unless it already happened ({told}) (#336)" {
                      let opening = openingPage ()
                      let start = Evolve.ofPages [ opening ]
                      let arc = start.Arc.Value
                      let turn = (StoryArc.turnOf 1 arc).Value
                      // This arc's turning point names no place: any place new to the party is its place.
                      Expect.isNone (StoryArc.placeOf arc turn) "no place"
                      let there = LocationId "somewhere-new"

                      let built =
                          [ LocationCreated
                                { Id = there
                                  Name = "Somewhere New"
                                  Description = ""
                                  Visual = ""
                                  Exits = []
                                  Tags = Set.empty } ]

                      let page =
                          { blank 1 with
                              Events = built @ [ PartyMoved(there, start.Party) ]
                              Input = "We go."
                              Narration = "one" }

                      let asked = System.Collections.Generic.List<string>()

                      let ask (agent: string) (_: string) (_: string list -> string) =
                          asked.Add agent
                          System.Threading.Tasks.Task.FromResult told

                      let arriving =
                          (ArcStep.arrive ask [ opening; page ]).GetAwaiter().GetResult()
                          |> Option.defaultWith (fun () -> failtest "nothing arrived")

                      Expect.contains asked "beatcheck" "the story may have told it"
                      Expect.contains arriving.Events (BeatReached(turn.Key, 1)) "told"

                      if told then
                          Expect.isNone arriving.Tell "nothing to write"
                      else
                          Expect.contains arriving.Events (BeatOpened(turn.Key, 1)) "opened"
                          Expect.equal arriving.Tell (Some turn.What) "written now"

                      // The act waits for the party's reply.
                      let arrived =
                          { page with
                              Events = page.Events @ arriving.Events }

                      let calls = plotter (fun _ -> false) (fakeWriter [])
                      let first = step calls [ opening; arrived ]
                      Expect.isEmpty (first.Arc |> List.filter _.IsActEnded) "a reply first"
                      let replied = recorded first [ opening; arrived ] @ [ { blank 2 with Narration = "we answer" } ]
                      let second = step calls replied
                      Expect.contains second.Arc (ActEnded(1, 2)) "then the act ends"
                  })

          test "an arrival is written as the page's last paragraph, and recorded (#336)" {
              let earlier, page, shown =
                  arrivalTurn (ResizeArray()) (openingPage ()) [ Some "The path opens."; Some "A crate splits." ]

              Expect.equal page.Narration "The path opens.\n\nA crate splits." "the whole page"
              Expect.stringContains page.Beat "A crate splits." "what later readers read"
              Expect.contains shown (Shared.NarrationDelta "\n\nA crate splits.") "streamed after the page"

              let turn = (StoryArc.turnOf 1 (Evolve.ofPages earlier).Arc.Value).Value
              Expect.contains page.Events (BeatReached(turn.Key, 2)) "recorded on the page"

              let after = earlier @ [ page ]
              Expect.isNone (StoryArc.arrival after (Evolve.ofPages after)) "not told twice"
          }

          test "a call that fails leaves the page as it was, and the event waits (#336)" {
              let earlier, page, _ = arrivalTurn (ResizeArray()) (openingPage ()) [ Some "The path opens."; None ]

              Expect.equal page.Narration "The path opens." "the page stands"
              Expect.isEmpty (page.Events |> List.filter _.IsBeatReached) "nothing recorded"

              let after = earlier @ [ page ]
              Expect.isSome (StoryArc.arrival after (Evolve.ofPages after)) "still waiting"
          }

          test "an event is told on the page where the party has come to it, once (#336)" {
              let opening = openingPage ()
              let start = Evolve.ofPages [ opening ]
              let arc = start.Arc.Value

              let here =
                  arc.Cast |> List.find (fun entry -> StoryArc.entityOf entry = Some(Location start.PartyLocation))

              let happening: Happening =
                  { Key = HappeningKey "h1-1"
                    Of = OfAct 1
                    When = OnArrival here.Key
                    What = "A crate splits."
                    Needs = []
                    Told = None }

              let drafted =
                  { opening with
                      Events = opening.Events @ [ HappeningsDrafted([ happening ], []) ] }

              let ask (_: string) (_: string) (_: string list -> string) = System.Threading.Tasks.Task.FromResult false

              let pages = [ drafted; { blank 1 with Narration = "one" } ]

              let arriving =
                  (ArcStep.arrive ask pages).GetAwaiter().GetResult()
                  |> Option.defaultWith (fun () -> failtest "nothing arrived")

              Expect.equal arriving.Tell (Some happening.What) "written now"
              Expect.contains arriving.Events (HappeningTold(happening.Key, 1)) "recorded on the page"

              let told =
                  [ drafted
                    { blank 1 with
                        Narration = "one"
                        Events = arriving.Events }
                    { blank 2 with Narration = "two" } ]

              Expect.isNone (((ArcStep.arrive ask told).GetAwaiter().GetResult())) "not again"

              let note = NotebookPrompts.notebookNote (Evolve.ofPages told) told false
              Expect.isFalse (note.Contains happening.What) "nor in a later page's note"
          }

          test "the party arrives on the page that makes the place (#336)" {
              let opening = openingPage ()
              let start = Evolve.ofPages [ opening ]
              let arc = start.Arc.Value
              let turn = (StoryArc.turnOf 1 arc).Value

              let some =
                  arc.Cast |> List.find (fun entry -> StoryArc.entityOf entry = Some(Location start.PartyLocation))

              let market =
                  { some with
                      Key = CastKey "k99"
                      Name = "Eel Market"
                      Bound = None }

              let happening: Happening =
                  { Key = HappeningKey "h1-1"
                    Of = OfAct 1
                    When = OnArrival market.Key
                    What = "A crate splits."
                    Needs = []
                    Told = None }

              // The turning point is out of the way, so the event is the one that is due.
              let drafted =
                  { opening with
                      Events = opening.Events @ [ HappeningsDrafted([ happening ], [ market ]); BeatGone(turn.Key, 0) ] }

              let there = LocationId "eel-market"

              let travel =
                  { blank 1 with
                      Events =
                          [ LocationCreated
                                { Id = there
                                  Name = "Eel Market"
                                  Description = ""
                                  Visual = ""
                                  Exits = []
                                  Tags = Set.empty }
                            PartyMoved(there, start.Party) ] }

              let ask (_: string) (_: string) (_: string list -> string) = System.Threading.Tasks.Task.FromResult false

              let arriving = (ArcStep.arrive ask [ drafted; travel ]).GetAwaiter().GetResult()

              Expect.equal (arriving |> Option.bind _.Tell) (Some happening.What) "due on the travel page"
          }

          test "a newcomer's secret role never reaches the call's view (#336)" {
              let opening = openingPage ()
              let start = Evolve.ofPages [ opening ]
              let arc = start.Arc.Value

              let here =
                  arc.Cast |> List.find (fun entry -> StoryArc.entityOf entry = Some(Location start.PartyLocation))

              // The place the turn's party is in, and no turning point before the event.
              let turn = (StoryArc.turnOf 1 arc).Value

              let there =
                  { here with
                      Key = CastKey "k97"
                      Name = "Somewhere New"
                      Bound = None }

              let netta =
                  { here with
                      Key = CastKey "k98"
                      Kind = CastPerson
                      Name = "Ysolde Marr"
                      Role = "the secret poisoner of the wells"
                      Bound = None }

              let happening: Happening =
                  { Key = HappeningKey "h1-1"
                    Of = OfAct 1
                    When = OnArrival there.Key
                    What = "Ysolde Marr waves."
                    Needs = [ netta.Key ]
                    Told = None }

              let drafted =
                  { opening with
                      Events =
                          opening.Events @ [ HappeningsDrafted([ happening ], [ there; netta ]); BeatGone(turn.Key, 0) ] }

              let seen = ResizeArray<string>()

              let _, page, _ = arrivalTurn seen drafted [ Some "The path opens."; Some "Ysolde Marr waves." ]

              Expect.isTrue
                  (page.Events
                   |> List.exists (fun event ->
                       match event with
                       | CharacterCreated who -> who.Concept = netta.Role
                       | _ -> false))
                  "made, with the role the arc gave"

              Expect.equal seen.Count 2 "the page and the arrival"
              Expect.isFalse (seen[1].Contains netta.Role) "and the call never sees it"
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
                    Taken = Some(QuestId "q", 2) }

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

              let note = NotebookPrompts.notebookNote known opened false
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

              let next = NotebookPrompts.notebookNote (Evolve.ofPages after) after false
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

              let telling = { blank 2 with Narration = "two" }
              let page = { blank 3 with Narration = "three" }
              let told = opening @ [ ready; telling ]
              let result = step calls (recorded (step calls told) told @ [ page ])
              Expect.contains result.Arc (ActEnded(1, 3)) "act 1 ends"
              Expect.contains result.Arc (ActBegan(2, 3)) "act 2 begins"
              Expect.isTrue (result.Arc |> List.exists (fun event -> event.IsActDetailed)) "act 2 detailed"
              Expect.contains (agents fake) "revise" "the act break revision is asked"
          }

          test "a final event told on the last page still gets the ending (#335)" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun agent -> agent = "beatcheck") fake
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]
              let final = (StoryArc.turnOf 3 (Evolve.ofPages opening).Arc.Value).Value

              let opened =
                  { blank 1 with
                      Arced =
                          Some
                              [ ActEnded(1, 1)
                                ActBegan(2, 1)
                                ActEnded(2, 1)
                                ActBegan(3, 1)
                                BeatOpened(final.Key, 1) ]
                      Narration = "one" }

              let telling =
                  opening
                  @ [ opened
                      { blank 2 with
                          Narration = "it happens" } ]

              let first = step calls telling
              Expect.isEmpty (first.Arc |> List.filter _.IsActEnded) "the party has a reply first"

              let replied = recorded first telling @ [ { blank 3 with Narration = "we answer" } ]
              let second = step calls replied
              Expect.contains second.Arc (ActEnded(3, 3)) "the last act ends"

              let after = recorded second replied @ [ { blank 4 with Narration = "after" } ]
              Expect.contains (step calls after).Arc (BookClosed 4) "closed"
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
                  (NotebookPrompts.notebookNote before (opening @ [ ended ]) false)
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
                  (NotebookPrompts.notebookNote after pages false)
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

              let note = NotebookPrompts.notebookNote opened [ openingPage () ] false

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
        [ test "once a page names them, what the arc made gets a look written for it, never told the role (#243)" {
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
