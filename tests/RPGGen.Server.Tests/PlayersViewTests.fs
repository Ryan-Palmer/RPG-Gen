/// Only what the players may see leaves the server (#77): no hidden exits or the places behind them, no DM
/// notebook, facts or lore, no Resolver ops or beat, no dice seed. Checked on the JSON the browser gets (the
/// /story-files filter is tested in TurnTests).
module RPGGen.Server.Tests.PlayersViewTests

open System
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

/// A seed whose digits would show in any JSON that carried it.
let private seed = 987654321987654321UL

let private secrets =
    [ "secret-vault-name"
      "secret-vault-description"
      "a-hidden-way-label"
      "fact-key-hidden"
      "fact-value-hidden"
      "lore-hidden-entry"
      "requested-op-reason"
      "rejected-op-reason"
      "first-op-reason"
      "the-beat-the-reader-has-not-seen"
      "arc-throughline-hidden"
      "arc-ending-hidden"
      "arc-situation-hidden"
      "arc-question-hidden"
      "arc-front-hidden"
      "arc-beat-hidden"
      "arc-lead-hidden"
      "arc-route-hidden"
      "arc-cast-name-hidden"
      "arc-role-hidden"
      string seed ]

let private vault = LocationId "secret-vault"

/// A notebook whose every line is marked, and its lines.
let private notebook, notebookLines = Fixture.hiddenNotebook "notebook-hidden"

/// A story arc (#211) whose every line is marked.
let private arc: Arc =
    { Throughline = "arc-throughline-hidden"
      Ending = "arc-ending-hidden"
      Opening =
        { Place = CastKey "k1"
          Situation = "arc-situation-hidden"
          Present = [] }
      Acts =
        [ { Number = 1
            Question = "arc-question-hidden"
            Front =
              { Name = "arc-front-hidden"
                Owner = None
                Wants = "arc-front-hidden wants"
                Steps = [ "arc-front-hidden step" ] }
            Began = Some 0
            Ended = None
            Detailed = true
            Before = None
            Land = None } ]
      Beats =
        [ { Key = BeatKey "a1"
            Act = 1
            What = "arc-beat-hidden"
            Lead = "arc-lead-hidden"
            Turn = true
            Needs = [ CastKey "k1" ]
            Routes =
              [ { Text = "arc-route-hidden"
                  Via = None } ]
            Opened = None
            Pushed = None
            Reached = None
            Lost = None
            Waits = None } ]
      Cast =
        [ { Key = CastKey "k1"
            Pronouns = None
            Kind = CastPerson
            Name = "arc-cast-name-hidden"
            Role = "arc-role-hidden"
            Wants = None
            Bound = None
            Safe = false
            Hub = None } ]
      Closed = None
      Truth = None }

/// The fixture with one more page whose events add a hidden room behind a hidden exit, notebook entries, a fact and
/// lore, and whose Resolver answer carries ops, rejections and a beat.
let private story: Store.Story =
    let last = List.last Fixture.story.Pages
    let destroy reason = DestroyItem(ItemId "rope", reason)

    let page =
        { last with
            Number = last.Number + 1
            Requested = [ destroy "requested-op-reason" ]
            Rejected =
                [ { Op = destroy "rejected-op-reason"
                    Errors = [ "rejected-op-reason" ] } ]
            FirstOps = Some [ destroy "first-op-reason" ]
            FirstRejected =
                Some
                    [ { Op = destroy "first-op-reason"
                        Errors = [] } ]
            Beat = "the-beat-the-reader-has-not-seen"
            Plotted = Some notebook
            Arced = Some [ ArcEdited(RewordBeat(BeatKey "a1", "arc-beat-hidden again"), Drift 8) ]
            Events =
                [ LocationCreated
                      { Id = vault
                        Name = "secret-vault-name"
                        Description = "secret-vault-description"
                        Visual = "a vault"
                        Exits = []
                        Tags = Set.empty }
                  ExitAdded(
                      Fixture.story.World.PartyLocation,
                      { To = vault
                        Label = "a-hidden-way-label"
                        Tags = set [ "hidden" ] }
                  )
                  NotebookUpdated notebook
                  ArcDrafted arc
                  FactSet("fact-key-hidden", "fact-value-hidden")
                  LoreAdded "lore-hidden-entry" ] }

    { Header =
        { Fixture.story.Header with
            Seed = seed }
      Pages = Fixture.story.Pages @ [ page ] }

let private leaks (text: string) =
    ((secrets @ notebookLines) |> List.filter text.Contains)
    @ (if text.Contains "\"Seed\"" then [ "Seed" ] else [])

/// The events of what these ops make in this world.
let private madeIn (world: World) (ops: Op list) =
    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let _, made, rejected = Decide.applyOps context world ops
    Expect.isEmpty rejected "made"
    made

/// The events of what the arc makes on the canned story's world.
let private arcMade = madeIn Fixture.story.World

let private wennaMade concept look =
    CreateCharacter
        { Name = "Wenna Saltgrave"
          Pronouns = None
          Concept = concept
          Visual = look
          Description = look
          StatBlock = None
          Attitude = Indifferent
          Place = Place "here"
          Carrying = [] }

let private foundryMade =
    CreateLocation
        { Name = "Tallow Foundry"
          Description = "where the bell is broken up"
          Visual = "a foundry"
          ConnectTo = Some(Place "here")
          WayThere = "the way to Tallow Foundry"
          WayBack = "the way back"
          PartyEntersNow = false }

let private sealMade =
    CreateItem
        { Name = "Brass Seal"
          Description = "the guild's seal"
          Category = ItemCategory.Gear
          SrdKey = None
          Worth = None
          Destination = Destination "here"
          Quantity = 1 }

/// The canned story with one more page, on which the arc wrote `arced`.
let private withArcPage narration arced : Store.Story =
    let last = List.last Fixture.story.Pages

    { Fixture.story with
        Pages =
            Fixture.story.Pages
            @ [ { last with
                    Number = last.Number + 1
                    Narration = narration
                    Arced = Some arced } ] }

[<Tests>]
let tests =
    testList
        "players' view"
        [ test "which questions a page asked, and how many ops were refused, are not the players' (#224)" {
              let page =
                  { List.last story.Pages with
                      Timings = Map [ "resolve", 2.0; "companionasked", 1.0 ] }

              let view =
                  StoryView.ofStory
                      { story with
                          Pages =
                              story.Pages
                              @ [ { page with
                                      Number = story.Pages.Length } ] }

              for sent in
                  [ RPGGen.Engine.Json.serialize view
                    RPGGen.Engine.Json.serialize (StoryView.eventForPlayers [] (Shared.PageReady page)) ] do
                  Expect.isFalse (sent.Contains "companionasked") "no timing of a question"

              Expect.equal
                  (StoryView.eventForPlayers [] (Shared.Resolved("beat", "summary", 2, None)))
                  (Shared.Resolved("", "summary", 0, None))
                  "no beat and no count"
          }

          test "the Interpreter's words for an act that cannot be are in nothing that is sent (no-thoughts.md)" {
              let thought = "The player is attempting to manifest an item."
              let mira = CharacterId "mira"

              let act =
                  { Actor = mira
                    Intent = thought
                    Kind = Impossible thought }

              let page =
                  { List.last story.Pages with
                      Number = story.Pages.Length
                      Actions = [ act ]
                      Rolls = [ Refused(mira, thought) ] }

              let view =
                  StoryView.ofStory
                      { story with
                          Pages = story.Pages @ [ page ] }

              for sent in
                  [ Json.serialize view
                    Json.serialize (StoryView.eventForPlayers [] (Shared.PageReady page))
                    Json.serialize (StoryView.eventForPlayers [] (Shared.Interpreted [ act ])) ] do
                  Expect.isFalse (sent.Contains "attempting") "not a word"

              let last = List.last view.Dice
              Expect.equal (last.Rolls |> List.map _.Reason) [ Some Refusals.unclear ] "code's sentence"
          }

          test "what a picture was drawn from is told by a version, not by its words (no-thoughts.md)" {
              let picture: Store.Picture =
                  { Number = 1
                    Image = "pages/1.png"
                    ImagePrompt = "A quay. Now: a paid informer."
                    Timings = Map [ "portrait-hidden-one", 1.0 ] }

              let page = Store.withPicture picture (List.last story.Pages)
              let ready = StoryView.eventForPlayers [] (Shared.PictureReady picture)

              for sent in
                  [ Json.serialize ready
                    Json.serialize (StoryView.eventForPlayers [] (Shared.PageReady page))
                    Json.serialize (
                        StoryView.ofStory
                            { story with
                                Pages = story.Pages @ [ page ] }
                    ) ] do
                  Expect.isFalse (sent.Contains "informer" || sent.Contains "hidden-one") "no words of it"

              match ready with
              | Shared.PictureReady sent ->
                  Expect.equal
                      (Some sent.ImagePrompt)
                      (StoryView.forPlayers Strangers.none page).ImagePrompt
                      "one version for both"
              | other -> failtestf "%A" other
          }

          test "the story view's JSON holds nothing hidden and no seed" {
              let view = StoryView.ofStory story
              Expect.equal (leaks (RPGGen.Engine.Json.serialize view)) [] "nothing hidden in the JSON"
              // The secrets did reach the world: the test would pass vacuously otherwise.
              Expect.isTrue (story.World.Locations.ContainsKey vault) "the hidden room is in the world"
              Expect.isTrue (story.World.Facts.ContainsKey "fact-key-hidden") "the fact is in the world"
              Expect.isSome story.World.Arc "the arc is in the world (#211)"
          }

          test "people the arc made stay hidden until a page names them (#211); a place next door is on the map (#536)" {
              let made = arcMade [ wennaMade "a smuggler" "a smuggler"; foundryMade ]
              let withPage narration = withArcPage narration made

              let shows (view: StoryView.StoryView) =
                  view.Map.Places |> List.exists (fun place -> place.Name = "Tallow Foundry"),
                  view.Map.Places
                  |> List.exists (fun place -> place.Ways |> List.exists (fun exit -> exit.ToName = "Tallow Foundry")),
                  view.People |> List.exists (fun person -> person.Name = "Wenna Saltgrave")

              Expect.equal (shows (StoryView.ofStory (withPage "The rain goes on."))) (true, true, false) "one way off"

              Expect.equal
                  (shows (StoryView.ofStory (withPage "Wenna Saltgrave points toward the Tallow Foundry.")))
                  (true, true, true)
                  "named"
          }

          test "once named, the book shows the look written for what the arc made, never its role (#243)" {
              let made = arcMade [ wennaMade "a corrupt customs official" PlayersView.publicLook ]

              let wenna =
                  made
                  |> List.pick (fun event ->
                      match event with
                      | CharacterCreated character -> Some character.Id
                      | _ -> None)

              let look = "a thin woman in a grey oilskin, ink on her fingers"

              let view =
                  StoryView.ofStory (
                      withArcPage
                          "Wenna Saltgrave looks up from her desk."
                          (made @ [ LookWritten(EntityRef.Character wenna, look, look) ])
                  )

              let person = view.People |> List.find (fun person -> person.Name = "Wenna Saltgrave")
              Expect.equal person.Visual look "the People tab draws her look"
              Expect.equal person.Description look "and describes her by it"
              let json = RPGGen.Engine.Json.serialize view
              Expect.isFalse (json.Contains PlayersView.publicLook) "the plain look is gone"
              Expect.isFalse (json.Contains "corrupt customs") "never the role"
          }

          testTask
              "a role that a page wrote as somebody's look is on no page of the book, nor on the sheet of one who joined (#504)" {
              let role = "a corrupt customs official"
              let look = "a thin woman in a grey oilskin"
              let last = List.last Fixture.story.Pages

              let cast =
                  { arc.Cast.Head with
                      Name = "Wenna Saltgrave"
                      Role = role }

              let drafted = ArcDrafted { arc with Cast = [ cast ] }

              let made =
                  madeIn
                      (Evolve.evolve Fixture.story.World drafted)
                      [ CreateCharacter
                            { Name = "Wenna Saltgrave"
                              Pronouns = None
                              Concept = role
                              Visual = look
                              Description = "A corrupt customs official."
                              StatBlock = None
                              Attitude = Indifferent
                              Place = Place "here"
                              Carrying = [] } ]

              let wenna =
                  made
                  |> List.pick (function
                      | CharacterCreated character -> Some character
                      | _ -> None)

              let page number events arced =
                  { last with
                      Number = last.Number + number
                      Narration = "Wenna Saltgrave looks up, afraid."
                      Events = events
                      Arced = arced }

              let rewritten =
                  madeIn
                      (Evolve.fold Fixture.story.World (drafted :: made))
                      [ UpdateDescription(EntityRef.Character wenna.Id, "A corrupt customs official, now afraid.") ]

              let met = Fixture.story.Pages @ [ page 1 [] (Some [ drafted ]); page 2 (made @ rewritten) None ]

              let joined =
                  CompanionJoined
                      { wenna with
                          Kind = PlayerCharacter
                          Concept = "someone who joined the party"
                          Joined = Some Fixture.story.World.Clock }

              for pages, look, shown in
                  [ met,
                    "Now afraid.",
                    (fun (view: StoryView.StoryView) -> view.People |> List.map (fun one -> one.Name, one.Description))
                    met @ [ page 3 [ joined ] None ],
                    look,
                    (fun view -> view.Party |> List.map (fun one -> one.Name, one.Description)) ] do
                  let view = StoryView.ofStory { Fixture.story with Pages = pages }
                  Expect.contains (shown view) ("Wenna Saltgrave", look) "how she looks, without the role"
                  let json = (RPGGen.Engine.Json.serialize view).ToLowerInvariant()
                  Expect.isFalse (json.Contains "corrupt customs") "never the role"

              // What the DM tells at the table is added to how she looks, and the next question reads it.
              use folder = new Fixture.Stories()
              let id = $"role-{Guid.NewGuid():N}"
              Fixture.store folder.Root { Fixture.story.Header with Id = id } met

              let told = [ Ask.Describe(EntityRef.Character wenna.Id, "She wears a brass ring.") ]

              let backend: Backend.Backend =
                  { Fixture.unused with
                      Ask =
                          fun _ _ _ ->
                              Task.FromResult(
                                  Ok(
                                      Schema.Told
                                          { Answer = "A brass ring."
                                            NewFacts = told }
                                  )
                              ) }

              let! (status: int), _ =
                  Http.send
                      (Questions.ask folder.Root backend (Pictures.none ()) id)
                      "POST"
                      """{"Question":"What does she wear?"}"""

              Expect.equal status 200 "answered"
              let after = Expect.wantOk (Store.load folder.Root id) "stored"
              let prompt = (Questions.prompt after "And her hair?").ToLowerInvariant()
              Expect.stringContains prompt "brass ring" "the detail is told"
              Expect.isFalse (prompt.Contains "corrupt customs") "the role is not"
          }

          testTask "the quill, the asker and the book offer nothing the arc made before a page names it (#238)" {
              let made = arcMade [ wennaMade "a smuggler" "a smuggler"; foundryMade; sealMade ]
              let names = [ "Wenna"; "Saltgrave"; "Tallow"; "Brass Seal"; "smuggler"; "guild's seal" ]

              let storyWith narration =
                  { withArcPage narration made with
                      Header =
                          { Fixture.story.Header with
                              Id = $"arc-made-{Guid.NewGuid():N}" } }

              let served (story: Store.Story) : Task<string * int> =
                  task {
                      use folder = new Fixture.Stories()
                      let stories = folder.Root
                      let id = story.Header.Id
                      Fixture.store stories story.Header story.Pages

                      let commands = Http.request "POST" ""
                      let! _ = Quill.commands stories id Http.finish commands
                      let checking = Http.request "POST" """{"Input":"/go the way to Tallow Foundry"}"""
                      let! _ = Quill.check stories id Http.finish checking
                      let nowhere = Http.request "POST" """{"Input":"/go nowhere"}"""
                      let! _ = Quill.check stories id Http.finish nowhere
                      // What the quill offers, and the places that its refusal names.
                      return Http.answer commands + Http.answer nowhere, checking.Response.StatusCode
                  }

              let unnamed = storyWith "Two strangers argue by the old forge."
              let! (commands: string), (check: int) = served unnamed
              let asker: string = Questions.prompt unnamed "who else is here?"
              let book = RPGGen.Engine.Json.serialize (StoryView.ofStory unnamed)

              for name in names do
                  Expect.isFalse (commands.Contains name) $"the quill offers no '{name}'"
                  Expect.isFalse (asker.Contains name) $"the asker is told no '{name}'"

                  // The place is one open way off, so the map has its name (#536).
                  if name <> "Tallow" then
                      Expect.isFalse (book.Contains name) $"the book holds no '{name}'"

              Expect.isFalse (book.Contains "bell is broken up") "nor what the place is"

              Expect.equal check 400 "the quill refuses the way there"

              let named = storyWith "Wenna Saltgrave shows the Brass Seal and points down the way to Tallow Foundry."
              let! (commands: string), (check: int) = served named
              Expect.stringContains commands "Wenna Saltgrave" "offered once named"
              Expect.stringContains commands "the way to Tallow Foundry" "the way, once named"
              Expect.equal check 200 "and the quill takes it"
          }

          test "a page's heading puts a command in words, and names nobody whom no page had named" {
              let made = arcMade [ wennaMade "a smuggler" "a smuggler" ]

              let headed narration =
                  let story = withArcPage narration made
                  let last = List.last story.Pages

                  let next =
                      { last with
                          Number = last.Number + 1
                          Events = []
                          Input = "/say wenna \"Good day\""
                          Narration = "Nothing more is said." }

                  (List.last
                      (StoryView.ofStory
                          { story with
                              Pages = story.Pages @ [ next ] })
                          .Journal)
                      .Input

              Expect.equal (headed "Two strangers argue.") "/say wenna \"Good day\"" "not known: as it was typed"
              Expect.stringContains (headed "Wenna Saltgrave waves.") "says to Wenna Saltgrave" "known: in words"
          }

          test "the opening's people, made on page 0 after the arc is drafted, stay hidden until named (#238)" {
              let first = List.head Fixture.story.Pages
              let opened = Evolve.fold Evolve.empty first.Events
              let mira = World.tryCharacter opened.Party.Head opened |> Option.get

              let person id name =
                  CharacterCreated
                      { mira with
                          Id = CharacterId id
                          Name = name
                          Kind = NonPlayer
                          Tags = Set.empty }

              // Netta is the arc's (bound on page 0); the foe is a scenario's setup op (Samples.withSetup), unbound.
              let netta = person "netta-crane" "Netta Crane"
              let foe = person "setup-foe" "Setup Foe"

              let withOpening narration : Store.Story =
                  { Fixture.story with
                      Pages =
                          { first with
                              Events =
                                  first.Events
                                  @ [ ArcDrafted arc
                                      netta
                                      CastBound(CastKey "k1", EntityRef.Character(CharacterId "netta-crane"), 0)
                                      foe ]
                              Narration = narration }
                          :: List.tail Fixture.story.Pages }

              let met (story: Store.Story) =
                  (StoryView.ofStory story).People |> List.exists (fun person -> person.Name = "Netta Crane")

              Expect.isFalse (met (withOpening first.Narration)) "not named: hidden"

              Expect.isTrue
                  ((StoryView.ofStory (withOpening first.Narration)).People
                   |> List.exists (fun person -> person.Name = "Setup Foe"))
                  "a scenario's setup is not the arc's"

              Expect.isTrue (met (withOpening (first.Narration + " Netta Crane waves."))) "named: met"
          }

          test
              "what the arc made is revealed by any words the players read, a distinctive word of its name, or the party's hands (#238)" {
              let made = arcMade [ wennaMade "a smuggler" "a smuggler"; foundryMade; sealMade ]

              let pick chooser = made |> List.pick chooser

              let wenna =
                  pick (function
                      | CharacterCreated character -> Some(EntityRef.Character character.Id)
                      | _ -> None)

              let foundry =
                  pick (function
                      | LocationCreated location -> Some(EntityRef.Location location.Id)
                      | _ -> None)

              let sealId =
                  pick (function
                      | ItemCreated item when item.Name = "Brass Seal" -> Some item.Id
                      | _ -> None)

              let seal = EntityRef.Item sealId
              let last = List.last Fixture.story.Pages

              let quiet =
                  { last with
                      Number = last.Number + 1
                      Narration = "The rain goes on."
                      Summary = "It rains."
                      Shot = None
                      Asides = None
                      Counter = None
                      Arced = Some made }

              let hiddenAfter (page: Page) (events: Event list) (changeWorld: World -> World) =
                  // On a later page: `Arced` folds after its page's own events.
                  let later =
                      { quiet with
                          Number = page.Number + 1
                          Narration = ""
                          Summary = ""
                          Arced = None
                          Events = events }

                  let pages = Fixture.story.Pages @ [ page; later ]

                  PlayersView.unrevealed pages "" (changeWorld (Evolve.ofPages pages))

              let hidden page = hiddenAfter page [] id
              Expect.isTrue (Set.isSubset (set [ wenna; foundry; seal ]) (hidden quiet)) "nothing named: all hidden"

              // 2: the summary, the shot and the table's answers reach the players too.
              Expect.isFalse
                  ((hidden
                      { quiet with
                          Summary = "Wenna Saltgrave waits." })
                      .Contains
                      wenna)
                  "the summary"

              Expect.isFalse
                  ((hidden
                      { quiet with
                          Shot =
                              Some
                                  { Shot = "Wenna Saltgrave by the forge"
                                    Mood = "grim" } })
                      .Contains
                      wenna)
                  "the shot (the picture's prompt)"

              Expect.isFalse
                  ((hidden
                      { quiet with
                          Asides =
                              Some
                                  [ { Question = "who is she?"
                                      Answer = "Wenna Saltgrave, they say."
                                      Requested = []
                                      Rejected = []
                                      Events = [] } ] })
                      .Contains
                      wenna)
                  "an answer at the table"

              // 4: one distinctive word, as the shot rule reads a name.
              let narrated text = hidden { quiet with Narration = text }
              Expect.isFalse ((narrated "Wenna laughs.").Contains wenna) "a first name"
              Expect.isFalse ((narrated "Saltgrave laughs.").Contains wenna) "a family name"
              Expect.isTrue ((narrated "Saltgraves laugh, wennas weep.").Contains wenna) "whole words, as written"
              Expect.isFalse ((narrated "Smoke rises from the Foundry.").Contains foundry) "the last word"

              Expect.isTrue
                  ((narrated "Smoke rises from an old foundry.").Contains foundry)
                  "a common noun names nothing"

              Expect.isTrue
                  ((narrated "She drops a brass key, then a common seal.").Contains seal)
                  "only as the name writes it"

              // 1: what the party holds, or carries in something they hold, and who is in the party.
              let mira = Fixture.story.World.Party.Head

              let pack = Fixture.story.World.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy mira) |> _.Id

              Expect.isFalse ((hiddenAfter quiet [ ItemTransferred(sealId, HeldBy mira) ] id).Contains seal) "in hand"

              Expect.isFalse
                  ((hiddenAfter quiet [ ItemTransferred(sealId, InContainer pack) ] id).Contains seal)
                  "in something carried"

              let joined =
                  hiddenAfter quiet [] (fun after ->
                      match wenna with
                      | EntityRef.Character id ->
                          { after with
                              Party = after.Party @ [ id ] }
                      | _ -> after)

              Expect.isFalse (joined.Contains wenna) "in the party"
          }

          test "the DM screen shows the opening's arc-made people only behind the spoiler toggle (#238)" {
              let first = List.head Fixture.story.Pages
              let opened = Evolve.fold Evolve.empty first.Events
              let mira = World.tryCharacter opened.Party.Head opened |> Option.get

              let page =
                  { first with
                      Events =
                          first.Events
                          @ [ ArcDrafted arc
                              CharacterCreated
                                  { mira with
                                      Id = CharacterId "netta-crane"
                                      Name = "Netta Crane"
                                      Kind = NonPlayer }
                              CastBound(CastKey "k1", EntityRef.Character(CharacterId "netta-crane"), 0) ] }

              let events spoilers = (DmScreen.ofPage spoilers Evolve.empty page []).Events |> String.concat "\n"

              Expect.isFalse ((events false).Contains "Netta") "no name without spoilers"
              Expect.stringContains (events true) "Netta Crane is made" "named with spoilers"

              Expect.stringContains
                  (events false)
                  ((events true).Split('\n') |> Array.head)
                  "the party's own events still show"
          }

          test "an event that happened, and the question of it, show on the DM screen to spoilers only (#469)" {
              let page =
                  { List.head story.Pages with
                      Events = [ BeatReached(BeatKey "a1", 1) ] }

              let events spoilers = (DmScreen.ofPage spoilers Evolve.empty page []).Events

              Expect.isEmpty (events false) "not without spoilers"
              Expect.equal (events true).Length 1 "with them"

              let line: Store.CallLine =
                  { Number = 1
                    Run = "r"
                    Stage = "eventcheck"
                    Started = System.DateTimeOffset.UnixEpoch
                    Seconds = 0.1
                    Trace = "t"
                    Span = "s"
                    Question = None
                    Odds = None
                    Failed = None
                    Spoiler = None }

              Expect.isEmpty (DmScreen.callsOf false [ line ] 1) "no question"
              Expect.equal (DmScreen.callsOf true [ line ] 1).Length 1 "with them"
          }

          test "the table's sheet is the players' summary" {
              let sheet = (StoryView.ofStory story).TableSheet
              Expect.stringContains sheet "PARTY:" "the party heading"
              Expect.stringContains sheet "Mira" "a member"
              Expect.stringContains sheet "walk along the shore" "an open exit"
              Expect.equal (leaks sheet) [] "nothing hidden"
          }

          test "the suggester's prompt holds nothing hidden (#43)" {
              let prompt = Suggest.prompt (StoryView.ofStory story)
              Expect.stringContains prompt "- Mira, " "a member, in a log before #311"
              Expect.stringContains prompt (List.last story.Pages).Narration.[0..40] "the latest page's words"
              Expect.equal (leaks prompt) [] "nothing hidden"

              let named (event: Event) =
                  match event with
                  | CharacterCreated who ->
                      CharacterCreated
                          { who with
                              Pronouns = Some Pronouns.They }
                  | other -> other

              let they =
                  { story with
                      Pages =
                          story.Pages
                          |> List.map (fun page ->
                              { page with
                                  Events = page.Events |> List.map named }) }

              let view = StoryView.ofStory they
              Expect.stringContains (Suggest.prompt view) "- Mira (they/them), " "a member's pronouns (#311)"
          }

          testTask "the suggestions route sends the model nothing hidden (#43)" {
              // Under an id of its own: the turn test below holds this story's pen while it runs.
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let id = $"suggest-{Guid.NewGuid():N}"
              Fixture.store stories { story.Header with Id = id } story.Pages

              let prompts = Collections.Concurrent.ConcurrentQueue<string>()

              let backend: Backend.Backend =
                  { Fixture.unused with
                      Suggest =
                          fun prompt _ ->
                              prompts.Enqueue prompt
                              Task.FromResult(Ok FakeEngine.suggestions) }

              let context = Http.request "POST" ""
              let! _ = Suggest.suggestions stories backend (Pictures.none ()) id Http.finish context
              Expect.equal context.Response.StatusCode 200 "answered"
              Expect.equal prompts.Count 1 "one model call"
              Expect.equal (prompts |> Seq.collect leaks |> Seq.toList) [] "nothing hidden in the prompt"
              Expect.equal (leaks (Http.answer context)) [] "nothing hidden in the reply"
          }

          test "the asker's prompt holds nothing hidden (#120)" {
              let prompt = Questions.prompt story "what is behind the wall?"
              Expect.stringContains prompt "Mira" "a member"
              Expect.stringContains prompt "THE PLAYER ASKS: what is behind the wall?" "the question"
              Expect.stringContains prompt (List.last story.Pages).Narration.[0..40] "the latest page's words"
              Expect.equal (leaks prompt) [] "nothing hidden"
          }

          testTask "the ask route sends the model nothing hidden (#120)" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let id = $"ask-{Guid.NewGuid():N}"
              Fixture.store stories { story.Header with Id = id } story.Pages

              let prompts = Collections.Concurrent.ConcurrentQueue<string>()

              let backend: Backend.Backend =
                  { Fixture.unused with
                      Ask =
                          fun schema prompt _ ->
                              prompts.Enqueue schema
                              prompts.Enqueue prompt
                              Task.FromResult(Ok(FakeEngine.answer prompt)) }

              let context = Http.request "POST" """{"Question":"/ask is anything hidden here?"}"""
              let! _ = Questions.ask stories backend (Pictures.none ()) id Http.finish context
              Expect.equal context.Response.StatusCode 200 "answered"
              Expect.equal prompts.Count 2 "one model call: its schema and prompt"

              Expect.isFalse
                  (prompts |> Seq.exists _.Contains("secret-vault"))
                  "no hidden place id in the schema or prompt"

              Expect.equal (prompts |> Seq.collect leaks |> Seq.toList) [] "nothing hidden in the prompt"
              Expect.equal (leaks (Http.answer context)) [] "nothing hidden in the reply"
          }

          test "a place behind a hidden exit shows once the party has been there" {
              let last = List.last story.Pages

              let visited =
                  { story with
                      Pages =
                          story.Pages
                          @ [ { last with
                                  Number = last.Number + 1
                                  Events = [ PartyMoved(vault, story.World.Party) ] } ] }

              let names = (StoryView.ofStory visited).Map.Places |> List.map _.Name
              Expect.contains names "secret-vault-name" "reached, so known"
          }

          test "the map sends nothing of what is under the shroud, nor how much there is (#340)" {
              let last = List.last Fixture.story.Pages
              let here = Fixture.story.World.PartyLocation

              let place id exits =
                  LocationCreated
                      { Id = LocationId id
                        Name = $"{id}-name"
                        Description = $"{id}-told"
                        Visual = $"{id}-look"
                        Exits =
                          [ for toward in exits ->
                                { To = LocationId toward
                                  Label = $"{id}-way"
                                  Tags = Set.empty } ]
                        Tags = Set.empty }

              let way id tags =
                  ExitAdded(
                      here,
                      { To = LocationId id
                        Label = $"open-to-{id}"
                        Tags = Set.ofList tags }
                  )

              let after events =
                  let page =
                      { last with
                          Number = last.Number + 1
                          Events = events }

                  let before = Fixture.story.Pages

                  let page =
                      { page with
                          Events = page.Events @ (Chart.drawn (before @ [ page ]) |> Option.toList) }

                  let story =
                      { Fixture.story with
                          Pages = before @ [ page ] }

                  StoryView.ofStory story,
                  [ Json.serialize (StoryView.ofStory story)
                    Json.serialize (StoryView.eventForPlayers [] (Shared.PageReady page)) ]

              let few, _ = after [ place "zsight" []; way "zsight" [] ]

              let many, sent =
                  after
                      [ place "zsight" [ "zbeyond" ]
                        place "zbeyond" [ "zfar" ]
                        place "zfar" []
                        place "zhidden" []
                        way "zsight" []
                        way "zhidden" [ "hidden" ] ]

              for text in sent do
                  for hidden in [ "zbeyond"; "zfar"; "zhidden"; "zsight-told"; "zsight-look"; "zsight-way" ] do
                      Expect.isFalse (text.Contains hidden) $"{hidden} is not sent"

              Expect.stringContains sent.Head "zsight-name" "the place in sight is"
              Expect.equal many.Map few.Map "the map is the same whatever else there is"
          }

          test "only the party and the people met are named (#91)" {
              let last = List.last story.Pages
              let mira = World.tryCharacter story.World.Party.Head story.World |> Option.get
              let here = story.World.PartyLocation

              let stranger name place tags =
                  CharacterCreated
                      { mira with
                          Id = CharacterId name
                          Name = name
                          Kind = NonPlayer
                          Location = place
                          Tags = tags }

              let met =
                  { story with
                      Pages =
                          story.Pages
                          @ [ { last with
                                  Number = last.Number + 1
                                  Events =
                                      [ stranger "never-met-far-away" vault Set.empty
                                        stranger "never-met-hidden-here" here (set [ "hidden" ])
                                        stranger "met-friend-here" here Set.empty ] } ] }

              let view = StoryView.ofStory met
              let json = RPGGen.Engine.Json.serialize view

              Expect.isTrue
                  (met.World.Characters.ContainsKey(CharacterId "never-met-far-away"))
                  "the stranger is in the world"

              Expect.isTrue
                  (met.World.Characters.ContainsKey(CharacterId "never-met-hidden-here"))
                  "the lurker is in the world"

              Expect.isFalse (view.Names.ContainsKey "never-met-far-away") "not met: elsewhere"
              Expect.isFalse (view.Names.ContainsKey "never-met-hidden-here") "not met: hidden"
              Expect.isFalse (json.Contains "never-met") "neither name anywhere in the JSON"
              Expect.equal (view.Names.TryFind "met-friend-here") (Some "met-friend-here") "met, so named"
              Expect.equal (view.Names.TryFind(Id.character mira.Id)) (Some mira.Name) "the party is named"

              Expect.isTrue
                  (view.People |> List.exists (fun person -> person.Id = "met-friend-here"))
                  "and in the Bestiary"
          }

          test "a place is visited once the party has stood there, not when only heard of (#91)" {
              let last = List.last story.Pages
              let start = story.World.PartyLocation
              let rumoured = LocationId "rumoured-place"

              let moved =
                  { story with
                      Pages =
                          story.Pages
                          @ [ { last with
                                  Number = last.Number + 1
                                  Events =
                                      [ LocationCreated
                                            { Id = rumoured
                                              Name = "rumoured-place"
                                              Description = "only heard of"
                                              Visual = ""
                                              Exits = []
                                              Tags = Set.empty }
                                        ExitAdded(
                                            vault,
                                            { To = rumoured
                                              Label = "a far road"
                                              Tags = Set.empty }
                                        )
                                        PartyMoved(vault, story.World.Party) ] } ] }

              let places = (StoryView.ofStory moved).Map.Places
              let find id = places |> List.find (fun place -> place.Id = Id.location id)
              Expect.isTrue (find vault).Here "the party is in the vault"
              Expect.equal (find vault).State "visited" "here is visited"
              Expect.isFalse (find start).Here "left the old place"
              Expect.equal (find start).State "visited" "but it was visited"
              Expect.equal (find rumoured).State "sight" "a way leads there"
              Expect.equal (find rumoured).Description "" "nothing told of it but its name"

              Expect.isTrue
                  ((find start).Ways |> List.exists (fun exit -> exit.To = Id.location vault))
                  "the party went by the hidden way, so they know it"
          }

          testTask "the story list sends no seed" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              Fixture.store stories story.Header story.Pages

              let context = Http.request "POST" ""

              let! _ = Program.listStories (Fixture.services stories Fixture.unused) Http.finish context

              let text = Http.answer context
              Expect.stringContains text story.Header.Id "the story is listed"
              Expect.equal (leaks text) [] "no seed"
          }

          testTask "a turn's events carry no beat, ops, notebook or seed" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              Fixture.store stories story.Header story.Pages
              let page = List.last story.Pages

              let backend: Backend.Backend =
                  { Fixture.unused with
                      Turn =
                          fun _ _ _ emit _ ->
                              emit (Shared.Resolved(page.Beat, "summary", 1, None))

                              emit (
                                  Shared.PageReady
                                      { page with
                                          Number = story.Pages.Length }
                              )

                              Task.FromResult(
                                  Ok(
                                      Shared.Written
                                          { page with
                                              Number = story.Pages.Length }
                                  )
                              ) }

              let context = Http.request "POST" """{"Input":"We look around."}"""

              let! _ = Program.takeTurn (Fixture.services stories backend) story.Header.Id Http.finish context

              let text = Http.answer context
              Expect.stringContains text "event: PageReady" "the page was sent"
              Expect.equal (leaks text) [] "nothing hidden in the stream"
          } ]
