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
            Closed = None }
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

let private open' (begin': ArcStep.ArcWriter option -> Shared.Engine -> Task<Result<Page, string>>) =
    task {
        let heard = ConcurrentQueue<string>()
        let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]
        let engine = Shared.create (new HttpClient(new NarrationTests.Offline())) Llm.defaults

        let engine =
            { engine with
                Narrator = Llm.agent (new ListeningChat(heard)) "narrator" Prompts.narrator 0.9f }

        let! outcome = begin' (Some fake.Writer) engine
        let page = Expect.wantOk outcome "opened"
        let spine = fake.Asked |> Seq.find (fst >> (=) "spine") |> snd
        return page, spine, String.concat "\n" heard
    }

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
        [ testTask "the arc writer is told what the first book settled, the storyteller that a new book opens" {
              let sequel = Expect.wantOk (Sequel.ofBook "Mill Ford" book) "a sequel"

              let! (page: Page), (spine: string), (heard: string) =
                  open' (fun writer engine -> Pipeline.sequelWith writer engine sequel ignore CancellationToken.None)

              Expect.stringContains spine "settled-throughline" "the throughline"
              Expect.stringContains spine "settled-ending?" "the ending question"
              Expect.stringContains spine "In the earlier book \"Mill Ford\"" "its story"
              Expect.stringContains heard (ArcPrompts.sequelOpening sequel) "a new book"
              Expect.isFalse (heard.Contains "settled-throughline") "the secret never reaches the storyteller"

              Expect.equal (List.take sequel.Setup.Length page.Events) sequel.Setup "page 0 makes the carried world"

              // The new arc's opening has Netta Crane present: the one the party knows, brought to the start.
              let opened = Evolve.ofPages [ page ]
              Expect.equal opened.Characters[netta.Id].Location opened.PartyLocation "brought here"

              Expect.equal
                  (opened.Characters.Values |> Seq.filter (fun who -> who.Name = netta.Name) |> Seq.length)
                  1
                  "not made twice"

              // The fixture's Old Tam wears a copy of Mira's gear, so the carried world breaks a rule of its own already.
              let broken = Invariants.check Evolve.empty
              Expect.equal (broken sequel.World) (broken (Evolve.ofPages book)) "the fixture's own"

              Expect.equal
                  (Invariants.check Evolve.empty opened)
                  (Invariants.check Evolve.empty sequel.World)
                  "the opening breaks no invariant"
          }

          testTask "one the players never met is shown to the storyteller when the new arc's opening brings them in" {
              // Netta is the finished arc's, named by no page; the ledger the page speaks of keeps her in the world.
              let made =
                  { book[1] with
                      Events = []
                      Narration = "They speak of the Tide Book."
                      Arced =
                          Some(
                              book[1].Events
                              @ [ ItemCreated
                                      { (Seq.head world.Items.Values) with
                                          Id = ItemId "tide-book"
                                          Name = "Tide Book"
                                          Holder = HeldBy netta.Id } ]
                              @ closing
                          ) }

              let sequel = Expect.wantOk (Sequel.ofBook "Mill Ford" [ book[0]; made ]) "a sequel"

              Expect.isTrue
                  (PlayersView.unrevealed [ { blank 0 with Events = sequel.Setup } ] "" sequel.World
                   |> Set.contains (EntityRef.Character netta.Id))
                  "a secret of the first book"

              let! (page: Page), (_: string), (heard: string) =
                  open' (fun writer engine -> Pipeline.sequelWith writer engine sequel ignore CancellationToken.None)

              Expect.stringContains heard "Netta Crane" "shown"
              let opened = Evolve.ofPages [ page ]
              Expect.equal opened.Characters[netta.Id].Location opened.PartyLocation "brought here"

              // As for a first book's opening people: known once the page's words name them.
              let named =
                  { page with
                      Narration = "Netta Crane waits." }

              let unknown page =
                  PlayersView.unrevealed [ page ] "" opened |> Set.contains (EntityRef.Character netta.Id)

              Expect.isTrue (unknown page) "the page did not name her"
              Expect.isFalse (unknown named) "the page named her"
          }

          testTask "someone hidden, at the start already, is hidden no more when the opening has them present" {
              let hidden =
                  { book[1] with
                      Events =
                          book[1].Events
                          @ [ CharacterMoved(netta.Id, world.PartyLocation)
                              TagSet(EntityRef.Character netta.Id, "hidden") ] }

              let sequel = Expect.wantOk (Sequel.ofBook "Mill Ford" [ book[0]; hidden ]) "a sequel"
              Expect.isTrue (sequel.World.Characters[netta.Id].Tags.Contains "hidden") "carried as she was"

              let! (page: Page), (_: string), (_: string) =
                  open' (fun writer engine -> Pipeline.sequelWith writer engine sequel ignore CancellationToken.None)

              let opened = Evolve.ofPages [ page ]
              Expect.isFalse (opened.Characters[netta.Id].Tags.Contains "hidden") "seen"
          }

          testTask "a member who died is said to be buried, and is not shown in the scene" {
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

              let! (_: Page), (_: string), (heard: string) =
                  open' (fun writer engine -> Pipeline.sequelWith writer engine sequel ignore CancellationToken.None)

              Expect.stringContains heard $"{world.Characters[fallen].Name} died in the earlier book" "said"
              Expect.isFalse (heard.Contains $"[{Id.character fallen}]") "not in the scene"
              Expect.isFalse (heard.Contains looked) "nor their look"
          }

          testTask "a first book's opening says nothing of an earlier one" {
              let! (_: Page), (spine: string), (heard: string) =
                  open' (fun writer engine ->
                      Pipeline.openingWith writer engine Samples.compass ignore CancellationToken.None)

              Expect.isFalse (spine.Contains "NEW BOOK") "the arc writer"
              Expect.isFalse (heard.Contains "earlier book") "the storyteller"
          }

          test "a sequel is titled by its number" {
              Expect.equal (Store.sequelTitle (header "a" "Mill Ford" None)) (2, "Mill Ford, book 2") "the second"

              let second = Some { Story = "a"; Book = 2 }
              Expect.equal (Store.sequelTitle (header "b" "Mill Ford, book 2" second)) (3, "Mill Ford, book 3") "third"

              Expect.equal
                  (Store.sequelTitle (header "b" "Mill Ford, book 2, another telling" second))
                  (3, "Mill Ford, book 3, another telling")
                  "after a fork"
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

                  Store.carryPeople failwith stories { Header = earlier; Pages = pages } next sequel.Setup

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

                  Store.carryPeople failwith stories { Header = earlier; Pages = pages } next sequel.Setup

                  Expect.equal
                      (made |> List.filter (clip "second" >> File.Exists) |> List.map _.Name)
                      [ "Sexton"; "Innkeeper" ]
                      "not one whose look changed, nor two looks on one clip"

                  Expect.equal (File.ReadAllBytes(clip "second" made.Head)) [| 0uy |] "the same voice"
                  Expect.isFalse (File.Exists(clip "second" netta)) "never made")
          } ]
