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
      Kind = kind
      Role = role
      Wants = ""
      Safety = ArcDraft.Dangerous }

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

let private spine: ArcDraft.Spine =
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

type private Fake =
    { Asked: ConcurrentQueue<string * string>
      Writer: ArcStep.ArcWriter }

/// A fake arc writer: spines from `spines` in turn (the last repeats), the detail and routes above.
let private fakeWriter (spines: ArcDraft.Spine list) =
    let asked = ConcurrentQueue<string * string>()
    let count = ref 0

    { Asked = asked
      Writer =
        { Spine =
            fun prompt _ ->
                asked.Enqueue("spine", prompt)
                let index = min count.Value (spines.Length - 1)
                count.Value <- count.Value + 1
                Task.FromResult(Ok spines[index])
          Detail =
            fun prompt _ ->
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
      Arc = Some fake.Writer }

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

let private agents (fake: Fake) = fake.Asked |> Seq.map fst |> Seq.filter ((<>) "arccheck") |> Seq.toList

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
              let note = NotebookPrompts.notebookNote before (opening @ [ opened ])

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
                  (NotebookPrompts.notebookNote before (opening @ [ ended ]))
                  "THE STORY ENDS ON THIS PAGE"
                  "the closing line"

              let result = step calls (opening @ [ ended; { blank 2 with Narration = "two" } ])
              Expect.contains result.Arc (BookClosed 2) "closed"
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

              let note = NotebookPrompts.notebookNote opened [ openingPage () ]

              for words in
                  [ "throughline-secret-words"
                    "ending-question-words"
                    "turn-one-event"
                    "node-one-event"
                    "act-one-question" ] do
                  Expect.isFalse (note.Contains words) $"the note holds no '{words}'"
          } ]
