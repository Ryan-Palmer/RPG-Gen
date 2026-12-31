/// A sequel's opening (#223): what its arc writer and its storyteller are told, who is brought to its start, and what
/// the store adds: its title, whether a book may be followed, and the portraits it keeps.
module RPGGen.Engine.Tests.SequelTests

open System
open System.Collections.Concurrent
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open FSharp.Control
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

/// A chat client that keeps every message it is sent and streams one line.
type private ListeningChat(heard: ConcurrentQueue<string>) =
    interface IChatClient with
        member _.GetResponseAsync(_, _, _) = failwith "the narrator only streams"

        member _.GetStreamingResponseAsync(messages, _, _) =
            messages |> Seq.iter (fun message -> heard.Enqueue message.Text)
            taskSeq { yield ChatResponseUpdate(ChatRole.Assistant, "A new tale begins.") }

        member _.GetService(_, _) = null
        member _.Dispose() = ()

let private away = LocationId "far-mill"

/// Netta, known from the first book, at another place than the party.
let private netta: Character =
    { (world.Characters.Values |> Seq.find (fun character -> character.Kind = NonPlayer)) with
        Id = CharacterId "netta-crane"
        Name = "Netta Crane"
        Location = away }

let private closing: Event list =
    [ ArcDrafted
          { Throughline = "settled-throughline"
            Ending = "settled-ending?"
            Opening =
              { Place = CastKey "k1"
                Situation = ""
                Present = [] }
            Acts = []
            Beats = []
            Cast = []
            Closed = None
            Truth = None }
      BookClosed 1 ]

let private book: Page list =
    [ { blank 0 with Events = setupEvents }
      { blank 1 with
          Events =
              [ LocationCreated
                    { Id = away
                      Name = "Far Mill"
                      Description = "a mill"
                      Visual = "a mill"
                      Exits = []
                      Tags = Set.empty }
                CharacterCreated netta ]
          Arced = Some closing } ]

let private header id title follows : StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = id
      Title = title
      Seed = 1UL
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = None
      Follows = follows }

/// An opening with the fake writer (its answers changed by `change`): the page, what the arc writer was asked in turn,
/// and what the storyteller was told.
let private openedBy
    (change: ArcStep.ArcWriter -> ArcStep.ArcWriter)
    (begin': ArcStep.ArcWriter -> Shared.Engine -> Task<Result<Page, string>>)
    =
    task {
        let heard = ConcurrentQueue<string>()
        let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]
        let engine = Shared.create (new HttpClient(new NarrationTests.Offline())) Llm.defaults

        let engine =
            { engine with
                Narrator = Llm.agent (new ListeningChat(heard)) "narrator" Prompts.narrator 0.9f }

        let! outcome = begin' (change fake.Writer) engine
        return outcome, List.ofSeq fake.Asked, String.concat "\n" heard
    }

let private open' begin' =
    task {
        let! outcome, asked, heard = openedBy id begin'
        let page: Page = Expect.wantOk outcome "opened"
        return page, asked, heard
    }

let private sequelBy (sequel: Sequel.Sequel) (writer: ArcStep.ArcWriter) (engine: Shared.Engine) =
    Pipeline.sequelWith writer engine 7UL sequel ignore CancellationToken.None

/// The requests that shape the new story.
let private planned (asked: (string * string) list) =
    asked |> List.filter (fun (call, _) -> List.contains call [ "spine"; "detail"; "routes" ])

/// A stories root of its own, deleted after `work`.
let private withStories (work: Store.StoriesRoot -> unit) =
    let root = Path.Combine(Path.GetTempPath(), $"rpggen-sequel-{Guid.NewGuid():N}")

    try
        work (Store.StoriesRoot root)
    finally
        if Directory.Exists root then
            Directory.Delete(root, true)

[<Tests>]
let tests =
    testList
        "sequel opening"
        [ testTask "the new story is planned from code's picks at a new place, and told nothing of the first book" {
              let told =
                  { book[1] with
                      Summary = "They burned the mill."
                      Events = book[1].Events @ [ FactSet("mill", "burned to the ground") ] }

              let sequel = Expect.wantOk (Sequel.ofBook "Mill Ford" [ book[0]; told ]) "a sequel"
              let! (page: Page), (asked: (string * string) list), (heard: string) = open' (sequelBy sequel)
              let opened = Evolve.ofPages [ page ]
              Expect.equal opened.Locations[opened.PartyLocation].Name "Glasswater" "the place that is no stock one"

              let plans = planned asked
              Expect.equal (plans |> List.map fst) [ "spine"; "detail"; "routes" ] "the shape, act 1, its routes"
              let old = world.Locations[world.PartyLocation]

              for call, request in plans do
                  Expect.stringContains request "- The threat is " $"{call}: the pick"
                  Expect.stringContains request "Glasswater" $"{call}: the place"

                  for word in
                      [ "settled-throughline"
                        "settled-ending?"
                        "burned"
                        "Mill Ford"
                        "Far Mill"
                        old.Name
                        world.Characters[world.Party.Head].Concept ] do
                      Expect.isFalse (request.Contains word) $"{call}: {word}"

              // One storyteller's request: the new place and that the recall is told, with nothing else of the first book.
              Expect.stringContains heard "are told already" "what stands above"
              Expect.stringContains heard "Glasswater" "the new place"

              for word in [ "settled-throughline"; "burned"; "Far Mill"; old.Name ] do
                  Expect.isFalse (heard.Contains word) $"the storyteller: {word}"

              Expect.isTrue (page.Narration.StartsWith(Sequel.recall sequel + "\n\n")) "code's words come first"
              Expect.stringContains page.Narration "A new tale begins." "then the storyteller's"

              Expect.exists
                  page.Events
                  (fun event ->
                      match event with
                      | SequelBegan(_, _, recall) -> recall = Sequel.recall sequel
                      | _ -> false)
                  "and are kept apart"

              Expect.stringContains page.Summary "Glasswater" "later pages read the right place"

              Expect.exists opened.Lore (fun line -> line.Contains "They burned the mill.") "later pages know the tale"

              // The fixture's Old Tam wears a copy of Mira's gear, so the carried world breaks a rule of its own already.
              Expect.equal
                  (Invariants.check Evolve.empty opened)
                  (Invariants.check Evolve.empty sequel.World)
                  "the opening breaks no invariant"
          }

          testTask "the one who comes back is brought to the new place, and is not made twice" {
              // Of the two the party knows, Netta is the friend.
              let friendly =
                  { book[1] with
                      Narration = "Netta Crane shares her bread with them."
                      Events =
                          book[1].Events
                          @ [ CharacterMoved(netta.Id, world.PartyLocation); AttitudeChanged(netta.Id, Friendly) ] }

              // The player had picked her from the library (#343).
              let picked =
                  { book[0] with
                      Events =
                          book[0].Events
                          @ [ PeopleGiven
                                  [ { Name = netta.Name
                                      Pronouns = netta.Pronouns
                                      Role = netta.Concept
                                      Look = None
                                      Talk = Some "Never says please."
                                      Sheet = None } ] ] }

              let sequel = Expect.wantOk (Sequel.ofBook "Mill Ford" [ picked; friendly ]) "a sequel"
              let! (page: Page), (asked: (string * string) list), (heard: string) = open' (sequelBy sequel)
              let opened = Evolve.ofPages [ page ]
              Expect.stringContains heard "when spoken to: Never says please." "she talks as her file says"

              Expect.isFalse
                  ((planned asked |> List.head |> snd).Contains "WHAT THE PLAYERS ASKED FOR")
                  "nobody asked for her in this book"

              Expect.equal opened.Characters[netta.Id].Location opened.PartyLocation "brought here"

              Expect.equal
                  (opened.Characters.Values |> Seq.filter (fun who -> who.Name = netta.Name) |> Seq.length)
                  1
                  "not made twice"

              Expect.stringContains
                  (planned asked |> List.head |> snd)
                  "Netta Crane (she/her), whom the party has met"
                  "the pick"

              Expect.stringContains
                  (planned asked |> List.head |> snd)
                  "- Mira (she/her): "
                  "the heroes' pronouns (#311)"

              Expect.stringContains heard "Netta Crane" "shown to the storyteller"

              Expect.isFalse
                  (heard.Contains "A week had gone by")
                  "code's words are not quoted, or it writes them again"
          }

          testTask
              "the finished book's kinds of threat are asked for one by one, and with no fitting place an inn will do" {
              let sequel = Expect.wantOk (Sequel.ofBook "Mill Ford" book) "a sequel"

              // Every kind but one is the first book's.
              let answers (writer: ArcStep.ArcWriter) =
                  { writer with
                      Places = fun _ _ -> Task.FromResult(Error "no answer")
                      Odds =
                          fun agent rule question ct ->
                              if agent = "threatcheck" then
                                  let yes = if (question [ "YES"; "NO" ]).Contains "Is a sickness at" then 0.0 else 1.0

                                  // One order's YES is enough.
                                  let odds yes = Some(Map [ "YES", yes; "NO", 1.0 - yes ])
                                  Task.FromResult [ odds yes; odds 0.0 ]
                              else
                                  writer.Odds agent rule question ct }

              let! (outcome: Result<Page, string>), (asked: (string * string) list), (_: string) =
                  openedBy answers (sequelBy sequel)

              let opened = Evolve.ofPages [ Expect.wantOk outcome "opened" ]
              Expect.stringContains (planned asked |> List.head |> snd) "The threat is a sickness." "the one left"
              Expect.equal opened.Locations[opened.PartyLocation].Name (Sequel.wayside sequel).Name "the inn"
          }

          testTask "a sequel with no arc is not begun: a later draft would be told the first book" {
              let sequel = Expect.wantOk (Sequel.ofBook "Mill Ford" book) "a sequel"

              let silent (writer: ArcStep.ArcWriter) =
                  { writer with
                      Spine = fun _ _ -> Task.FromResult(Error "no answer") }

              let! (outcome: Result<Page, string>), (_: (string * string) list), (heard: string) =
                  openedBy silent (sequelBy sequel)

              Expect.isError outcome "refused"
              Expect.equal heard "" "before a word was written"
          }

          testTask "a member who died is buried in code's words, and is not shown in the scene" {
              let fallen = world.Party.Head
              let looked = world.Characters[fallen].Visual

              let sequel =
                  Expect.wantOk
                      (Sequel.ofBook
                          "Mill Ford"
                          [ book[0]
                            { book[1] with
                                Events = book[1].Events @ [ LifeChanged(fallen, Dead) ] } ])
                      "a sequel"

              let! (page: Page), (_: (string * string) list), (heard: string) = open' (sequelBy sequel)
              Expect.stringContains page.Narration $"{world.Characters[fallen].Name} had not lived" "said"
              Expect.isFalse (heard.Contains $"[{Id.character fallen}]") "not in the scene"
              Expect.isFalse (heard.Contains looked) "nor their look"
          }

          testTask "a first book's opening says nothing of an earlier one" {
              let! (_: Page), (asked: (string * string) list), (heard: string) =
                  open' (fun writer engine ->
                      Pipeline.openingWith (Some writer) engine Samples.compass ignore CancellationToken.None)

              Expect.stringContains (planned asked |> List.head |> snd) "Tie at least one act" "the arc writer's own"
              Expect.isFalse (heard.Contains "new book") "the storyteller"
          }

          testTask "page 0's record tells the event the book opens with, to every step that reads it (#433)" {
              let brief: QuestBrief =
                  { Premise = "The tides no longer go out."
                    MainQuest = "Find the Tide Witch."
                    People = []
                    Places = []
                    Scale = StoryScale.Campaign }

              let opens spec writer engine =
                  Pipeline.openingWith (Some writer) engine spec ignore CancellationToken.None

              let sequel = Expect.wantOk (Sequel.ofBook "Mill Ford" book) "a sequel"
              let event = "As it began: situation-at-the-opening"

              for name, begin' in
                  [ "a new book", opens Samples.compass
                    "the quest builder's",
                    opens
                        { Samples.compass with
                            Brief = Some brief }
                    "a later book", sequelBy sequel ] do
                  let! (page: Page), (_: (string * string) list), (heard: string) = open' begin'
                  let pages = [ page ]
                  let world = Evolve.ofPages pages
                  Expect.stringStarts page.Summary "The story began at " $"{name}: where and who first"
                  Expect.stringEnds page.Summary event $"{name}: then the event, in the Journal too"
                  Expect.isFalse (heard.Contains event) $"{name}: page 0's storyteller is asked as before"

                  let wanted: Notebook.Needs =
                      { Scene = true
                        Secret = false
                        Clock = false }

                  for reader, request in
                      [ "Resolver", Slice.resolversState false world pages
                        "Narrator", Slice.narratorsState false (PlayersView.seen pages "" world) pages
                        "plotter", NotebookPrompts.plotUser world pages wanted None
                        "chronicler", TablePrompts.chronicleUser "Mill Ford" [] pages ] do
                      Expect.stringContains request event $"{name}: the {reader}"
          }

          testTask "an event that names somebody page 0 left out stays off the record (#433)" {
              let opens (spine: ArcDraft.Spine) =
                  { spine with
                      Opening =
                          { spine.Opening with
                              Situation = "Netta Crane runs up the shore path." } }

              let change (writer: ArcStep.ArcWriter) =
                  { writer with
                      Spine =
                          fun request ct ->
                              task {
                                  let! spine = writer.Spine request ct
                                  return spine |> Result.map opens
                              } }

              let! outcome, (_: (string * string) list), (_: string) =
                  openedBy change (fun writer engine ->
                      Pipeline.openingWith (Some writer) engine Samples.compass ignore CancellationToken.None)

              let page: Page = Expect.wantOk outcome "opened"
              Expect.isFalse (page.Summary.Contains "Netta") "the players have not read of her"
              let world = Evolve.ofPages [ page ]

              Expect.isTrue
                  (PlayersView.namesHidden (PlayersView.seen [ page ] "" world) "Netta Crane")
                  "and she is still hidden from them"
          }

          testTask "page 0's own words decide which names its record may use (#433)" {
              let! (page: Page), (_: (string * string) list), (_: string) =
                  open' (fun writer engine ->
                      Pipeline.openingWith (Some writer) engine Samples.compass ignore CancellationToken.None)

              let world = Evolve.ofPages [ page ]
              let arc = Expect.wantSome world.Arc "an arc"

              /// Is an event with `words` recorded, when page 0 says `narration`?
              let recorded (words: string) (narration: string) =
                  let world =
                      { world with
                          Arc =
                              Some
                                  { arc with
                                      Opening = { arc.Opening with Situation = words } } }

                  let bare =
                      { page with
                          Summary = "The story began at Cliff Foot."
                          Narration = narration }

                  (ArcPrompts.openingRecord world bare).Contains words

              // One of the cast who is in the world, and one whom the arc makes later.
              let unmade =
                  arc.Cast
                  |> List.filter (fun entry -> entry.Bound.IsNone)
                  |> List.map _.Name
                  |> List.find (fun name -> not (Cues.namingWords name).IsEmpty)

              for name in [ "Netta Crane"; unmade ] do
                  let event = $"Smoke rises by {name}."
                  Expect.isTrue (recorded event $"Smoke rose by {name}.") $"{name}: the page names it"
                  Expect.isFalse (recorded event "Smoke rose.") $"{name}: the page left the name out"

              Expect.isTrue
                  (recorded $"Smoke rises by {unmade}." $"Smoke rose by {unmade.ToLowerInvariant()}.")
                  "in any case"
          }

          testTask "a name with a hyphen counts by the words the event uses (#433)" {
              let! (page: Page), (_: (string * string) list), (_: string) =
                  open' (fun writer engine ->
                      Pipeline.openingWith (Some writer) engine Samples.compass ignore CancellationToken.None)

              let world = Evolve.ofPages [ page ]
              let arc = Expect.wantSome world.Arc "an arc"

              let unmade = arc.Cast |> List.find _.Bound.IsNone

              let recorded name (words: string) (narration: string) =
                  let world =
                      { world with
                          Arc =
                              Some
                                  { arc with
                                      Cast = [ { unmade with Name = name } ]
                                      Opening = { arc.Opening with Situation = words } } }

                  let bare =
                      { page with
                          Summary = "The story began."
                          Narration = narration }

                  (ArcPrompts.openingRecord world bare).Contains words

              Expect.isTrue
                  (recorded "The Tide-Takers" "The Tide-Takers circle a boat." "The Tide-Takers circled the boat.")
                  "the page names them"

              Expect.isTrue
                  (recorded "The Silt-Walkers" "A Silt-Walker is hauled out." "They hauled a Silt-Walker up.")
                  "one of them, in the event and on the page"

              Expect.isFalse
                  (recorded "Deep-Staircase" "Bones spill from the Deep-Staircase." "A deep roar; bones on the stairs.")
                  "a stray word of the name does not tell it"
          }

          test "a sequel is titled by its number" {
              Expect.equal (Store.sequelTitle 0 (header "a" "Mill Ford" None)) (2, "Mill Ford, book 2") "the second"

              Expect.equal
                  (Store.sequelTitle 1 (header "a" "Mill Ford" None))
                  (2, "Mill Ford, book 2, tale 2")
                  "another after the same book"

              let tale = header "c" "Mill Ford, book 2, tale 2" (Some { Story = "a"; Book = 2 })
              Expect.equal (Store.sequelTitle 0 tale) (3, "Mill Ford, book 3") "the next after a second tale"
              Expect.equal (Store.sequelTitle 1 tale) (3, "Mill Ford, book 3, tale 2") "and another after it"

              let second = Some { Story = "a"; Book = 2 }

              Expect.equal
                  (Store.sequelTitle 0 (header "b" "Mill Ford, book 2" second))
                  (3, "Mill Ford, book 3")
                  "third"

              Expect.equal
                  (Store.sequelTitle 0 (header "b" "Mill Ford, book 2, another telling" second))
                  (3, "Mill Ford, book 3, another telling")
                  "after a fork"
          }

          testTask "a second sequel of the same book has another threat, and does not start where the first did" {
              let carried = Expect.wantOk (Sequel.ofBook "Mill Ford" book) "a sequel"
              let! (first: Page), (_: (string * string) list), (_: string) = open' (sequelBy carried)

              let threat (page: Page) =
                  page.Events
                  |> List.pick (fun event ->
                      match event with
                      | SequelBegan(threat, _, _) -> Some threat
                      | _ -> None)

              let startOf (page: Page) =
                  let world = Evolve.ofPages [ page ]
                  world.Locations[world.PartyLocation].Name

              // The same seed and the same places offered: only the first sequel makes the difference.
              let! (second: Page), (asked: (string * string) list), (_: string) =
                  open' (sequelBy (Sequel.besides [ first ] carried))

              Expect.notEqual (threat second) (threat first) "another threat"
              Expect.stringContains (planned asked |> List.head |> snd) $"The threat is {threat second}." "asked for"
              Expect.notEqual (startOf second) (startOf first) "another place"
          }

          test "the books begun after a story are found by their first pages, a fork not counted" {
              withStories (fun stories ->
                  let after = Some { Story = "closed"; Book = 2 }
                  let parent = Some { Story = "one"; Page = 0 }

                  for next in
                      [ header "closed" "Mill Ford" None
                        header "one" "Mill Ford, book 2" after
                        { header "fork" "Mill Ford, book 2, another telling" after with
                            Parent = parent }
                        header "empty" "Mill Ford, book 2, tale 2" after ] do
                      Expect.isOk (Store.create stories next) "created"

                  for id in [ "closed"; "one"; "fork" ] do
                      Expect.isOk (Store.append stories id book[0]) "page 0"

                  Expect.equal (Store.sequels stories "closed").Length 1 "one book, with a page"
                  Expect.isEmpty (Store.sequels stories "one") "none after it")
          }

          test "a header from before sequels still loads, and only a closed book may be followed" {
              withStories (fun stories ->
                  Expect.isOk (Store.create stories (header "closed" "Mill Ford" None)) "created"
                  let headerPath = Path.Combine(Store.folder stories "closed", "story.json")
                  Expect.isFalse ((File.ReadAllText headerPath).Contains "Follows") "None is not written"
                  Expect.isFalse (Store.mayFollow stories "closed") "no pages yet"
                  Expect.isOk (Store.append stories "closed" book[0]) "page 0"
                  Expect.isFalse (Store.mayFollow stories "closed") "open"

                  Expect.isOk (Store.append stories "closed" { book[1] with Arced = None }) "page 1"
                  Expect.isFalse (Store.mayFollow stories "closed") "still open"

                  // As in play: the plot step after the page closes the book.
                  Expect.isOk (Store.appendPlot stories "closed" 1 world.Notebook closing) "closed"

                  Expect.isTrue (Store.mayFollow stories "closed") "closed"
                  Expect.isNone (Expect.wantOk (Store.load stories "closed") "loads").Header.Follows "a first book")
          }

          test "each person's first look goes on as their first portrait; one not drawn is left to be drawn" {
              withStories (fun stories ->
                  let member' = world.Party.Head
                  let scar = DescriptionUpdated(EntityRef.Character member', "a fresh scar across the cheek")

                  let pages =
                      [ book[0]
                        { book[1] with
                            Events = book[1].Events @ [ scar ] } ]

                  let earlier = header "first" "Mill Ford" None
                  let next = header "second" "Mill Ford, book 2" (Some { Story = "first"; Book = 2 })
                  Expect.isOk (Store.create stories earlier) "created"
                  Expect.isOk (Store.create stories next) "created"

                  let looks = Portraits.paths pages
                  Expect.equal looks[member'].Length 2 "two looks"

                  let file id (relative: string) = Path.Combine(Store.folder stories id, relative)

                  let draw (relative: string) (bytes: byte array) =
                      Directory.CreateDirectory(string (Path.GetDirectoryName(file "first" relative))) |> ignore
                      File.WriteAllBytes(file "first" relative, bytes)

                  draw (List.item 0 looks[member']) [| 1uy |]
                  draw (List.item 1 looks[member']) [| 2uy |]
                  let sequel = Expect.wantOk (Sequel.ofBook "Mill Ford" pages) "a sequel"

                  Store.carryPeople
                      (Log.text >> failwith)
                      stories
                      { Header = earlier; Pages = pages }
                      next
                      sequel.Setup

                  Expect.equal
                      (File.ReadAllBytes(file "second" (Portraits.original member')))
                      [| 1uy |]
                      "as first seen"

                  Expect.isFalse (File.Exists(file "second" (Portraits.original netta.Id))) "never drawn"

                  let opening = [ { blank 0 with Events = sequel.Setup } ]

                  Expect.equal
                      (Portraits.paths opening |> Map.find member')
                      [ Portraits.original member' ]
                      "its one look there"

                  // The look a sequel would draw is the one the copied portrait shows.
                  let look pages = Portraits.looksOf pages |> Map.find member' |> List.head |> _.Text
                  Expect.equal (look opening) (look pages) "the same look")
          }

          test
              "someone whose look was written after they were first drawn goes on with the portrait of that look (#324)" {
              withStories (fun stories ->
                  let written = "a broad woman of fifty, one white eye, a red wool shawl"

                  let pages =
                      [ book[0]
                        { book[1] with
                            Arced = Some(LookWritten(EntityRef.Character netta.Id, written, written) :: closing) } ]

                  let earlier = header "first" "Mill Ford" None
                  let next = header "second" "Mill Ford, book 2" (Some { Story = "first"; Book = 2 })
                  Expect.isOk (Store.create stories earlier) "created"
                  Expect.isOk (Store.create stories next) "created"
                  let sequel = Expect.wantOk (Sequel.ofBook "Mill Ford" pages) "a sequel"
                  let looks = Portraits.paths pages |> Map.find netta.Id
                  Expect.equal looks.Length 2 "the plain look and the written one"
                  let file id (relative: string) = Path.Combine(Store.folder stories id, relative)
                  let first = Portraits.original netta.Id

                  let carry () = Store.carryPeople ignore stories { Header = earlier; Pages = pages } next sequel.Setup

                  Store.writeWhole (file "first" looks[0]) [| 1uy |]
                  carry ()
                  Expect.isFalse (File.Exists(file "second" first)) "the plain look's portrait is not hers any more"

                  Store.writeWhole (file "first" looks[1]) [| 2uy |]
                  carry ()
                  Expect.equal (File.ReadAllBytes(file "second" first)) [| 2uy |] "the look the sequel draws")
          }

          test "a person's voice goes on with the look it was made from, and with no other (#46)" {
              withStories (fun stories ->
                  let someone id name look =
                      { netta with
                          Id = CharacterId id
                          Name = name
                          Visual = look }

                  let written id =
                      LookWritten(EntityRef.Character(CharacterId id), "a tall woman in green", "a tall woman")

                  let made =
                      [ someone "sexton" "Sexton" "a weathered face"
                        someone "ferryman" "Ferryman" "a man in a wet cloak"
                        someone "innkeeper" "Innkeeper" PlayersView.publicLook
                        someone "gondolier" "Gondolier" "a man in a striped shirt"
                        someone "gondolier-2" "Gondolier 2" "a boy with a pole" ]

                  let pages =
                      [ book[0]
                        { book[1] with
                            Events =
                                book[1].Events
                                @ (made |> List.map CharacterCreated)
                                @ [ written "ferryman"; written "innkeeper" ]
                            Narration =
                                "The Sexton, the Ferryman, the Innkeeper, the Gondolier and Gondolier 2 are here." } ]

                  let earlier = header "first" "Mill Ford" None
                  let next = header "second" "Mill Ford, book 2" (Some { Story = "first"; Book = 2 })
                  Expect.isOk (Store.create stories earlier) "created"
                  Expect.isOk (Store.create stories next) "created"
                  let clip id (person: Character) = Path.Combine(Store.folder stories id, Clips.path person)

                  for index, person in List.indexed made do
                      Store.writeWhole (clip "first" person) [| byte index |]

                  let sequel = Expect.wantOk (Sequel.ofBook "Mill Ford" pages) "a sequel"

                  for person in made do
                      Expect.isTrue (sequel.World.Characters.ContainsKey person.Id) $"{person.Name} goes on"

                  Store.carryPeople
                      (Log.text >> failwith)
                      stories
                      { Header = earlier; Pages = pages }
                      next
                      sequel.Setup

                  Expect.equal
                      (made |> List.filter (clip "second" >> File.Exists) |> List.map _.Name)
                      [ "Sexton"; "Innkeeper" ]
                      "not one whose look changed, nor two looks on one clip"

                  Expect.equal (File.ReadAllBytes(clip "second" made.Head)) [| 0uy |] "the same voice"
                  Expect.isFalse (File.Exists(clip "second" netta)) "never made")
          }
          testTask "a later story in a world is asked for with a trouble nobody told there; a first one as ever (#482)" {
              let answers (writer: ArcStep.ArcWriter) =
                  { writer with
                      Odds =
                          fun _ _ question _ ->
                              let yes = (question [ "YES"; "NO" ]).Contains Sequel.threats[0]
                              let odds = if yes then Map [ "YES", 1.0; "NO", 0.0 ] else Map [ "YES", 0.0; "NO", 1.0 ]
                              Task.FromResult [ Some odds; Some odds ] }

              let asked begin' =
                  task {
                      let! outcome, (asked: (string * string) list), (_: string) = openedBy answers begin'
                      let page: Page = Expect.wantOk outcome "opened"
                      return page, asked |> List.find (fst >> (=) "spine") |> snd
                  }

              let today spec writer engine =
                  Pipeline.openingWith (Some writer) engine spec ignore CancellationToken.None

              let after told spec writer engine =
                  Pipeline.openingAfterWith writer engine 0UL told spec ignore CancellationToken.None

              let arc = (Evolve.ofPages book).Arc |> Option.toList

              let told: Sequel.Told =
                  { Known = [ Sequel.threats[1] ]
                    Unknown = arc }

              let! (_: Page), (now: string) = asked (today Samples.compass)
              let! (first: Page), (firstAsked: string) = asked (after Sequel.noneTold Samples.compass)
              Expect.equal firstAsked now "the first story's request is the same, byte for byte"
              Expect.isNone (Evolve.ofPages [ first ]).Trouble "nothing picked"

              let! (later: Page), (laterAsked: string) = asked (after told Samples.compass)
              let picked = Sequel.pickTrouble 0UL [ Sequel.threats[0]; Sequel.threats[1] ]

              Expect.equal
                  laterAsked
                  $"{now}\n\nThe trouble at the heart of this story is {fst picked}."
                  "the tested words, last"

              Expect.contains later.Events (TroublePicked picked) "kept for the story after it"

              let world =
                  { Evolve.ofPages [ later ] with
                      Arc = None }

              Expect.stringEnds
                  (ArcPrompts.spineUser None world [ later ] world.Locations[world.PartyLocation])
                  $"is {fst picked}."
                  "a plan that failed and is asked for later has it too"

              let brief: QuestBrief =
                  { Premise = "The tides no longer go out."
                    MainQuest = "Find the Tide Witch."
                    People = []
                    Places = []
                    Scale = StoryScale.Campaign }

              let asks =
                  { Samples.compass with
                      Brief = Some brief }

              let! (_: Page), (briefNow: string) = asked (today asks)
              let! (_: Page), (briefAsked: string) = asked (after told asks)
              Expect.equal briefAsked briefNow "the quest builder's story is what the player asked for"
          }

          test "the stories told in a world are found by its title, a fork not counted (#482)" {
              withStories (fun stories ->
                  let title = (Evolve.fold Evolve.empty setupEvents).Bible.Title

                  let headers =
                      [ header "one" "Any name" None
                        { header "fork" "Any name, another telling" None with
                            Parent = Some { Story = "one"; Page = 0 } }
                        header "unplanned" "Any name" None
                        header "empty" "Any name" None ]

                  for next in headers do
                      Expect.isOk (Store.create stories next) "created"

                  for id in [ "one"; "fork" ] do
                      for page in
                          [ book[0]
                            { book[1] with
                                Events = book[1].Events @ closing
                                Arced = None } ] do
                          Expect.isOk (Store.append stories id page) "a page"

                  Expect.isOk (Store.append stories "unplanned" book[0]) "a page"

                  let told = Store.told stories (title.ToUpperInvariant() + "!")
                  Expect.isEmpty told.Known "nothing was picked"
                  Expect.equal told.Unknown.Length 1 "one story with a plan"

                  Expect.equal (Store.worldTitles stories) [ title; title; title ] "by the world's title, a fork's too"

                  Expect.equal (Store.told stories "Another World") Sequel.noneTold "none there")
          } ]
