/// The suggestions route (#43): three moves for the latest page, never while a turn is being written, never stored.
/// The players-only prompt is checked for leaks in PlayersViewTests.
module RPGGen.Server.Tests.SuggestTests

open System
open System.IO
open System.Text
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection
open Giraffe
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

/// A backend whose Suggest answers `answer` and counts its calls.
let private suggesting (calls: int ref) (answer: Result<Schema.Suggestions, string>) : Backend.Backend =
    { Tales = []
      Opening = fun _ _ _ _ -> Task.FromResult(Error "not used")
      Turn = fun _ _ _ _ _ -> Task.FromResult(Error "not used")
      Suggest =
        fun _ _ ->
            Interlocked.Increment &calls.contents |> ignore
            Task.FromResult answer
      Builder = FakeEngine.builder (fun _ -> Task.CompletedTask)
      RollWorld = fun _ _ -> Task.FromResult(Error "not used")
      Chronicle = fun _ _ -> Task.FromResult(Error "not used")
      Ask = fun _ _ _ -> Task.FromResult(Error "not used") }

/// The fixture stored under a story id of its own (scribes are per id and live as long as the process).
let private stored () =
    let root = Path.Combine(Path.GetTempPath(), $"rpggen-suggest-{Guid.NewGuid():N}")
    let stories = Store.StoriesRoot root
    let id = $"suggest-{Guid.NewGuid():N}"
    let header = { Fixture.story.Header with Id = id }
    Expect.isOk (Store.create stories header) "created"

    for page in Fixture.story.Pages do
        Expect.isOk (Store.append stories id page) $"page {page.Number}"

    root, stories, id

/// GET the route: the status and the reply's text.
let private get (stories: Store.StoriesRoot) (backend: Backend.Backend) (id: string) : Task<int * string> =
    task {
        let context = DefaultHttpContext()

        context.RequestServices <-
            ServiceCollection()
                .AddGiraffe()
                .AddSingleton<Json.ISerializer>(Json.Serializer(RPGGen.Engine.Json.options))
                .BuildServiceProvider()

        context.Response.Body <- new MemoryStream()
        let finish: HttpFunc = fun ctx -> Task.FromResult(Some ctx)
        let! _ = Suggest.suggestions stories backend (Pictures.none ()) id finish context
        let text = Encoding.UTF8.GetString((context.Response.Body :?> MemoryStream).ToArray())
        return context.Response.StatusCode, text
    }

[<Tests>]
let tests =
    testList
        "suggestions route"
        [ testTask "three moves for the latest page, and nothing stored" {
              let root, stories, id = stored ()
              let calls = ref 0

              try
                  let! status, text = get stories (suggesting calls (Ok FakeEngine.suggestions)) id
                  Expect.equal status 200 "answered"
                  Expect.equal calls.Value 1 "one model call"

                  match Json.deserialize<Suggest.Reply> text with
                  | Ok reply ->
                      Expect.equal reply.Page (Fixture.story.Pages.Length - 1) "for the latest page"
                      Expect.equal reply.Bold FakeEngine.suggestions.Bold "bold"
                      Expect.equal reply.Careful FakeEngine.suggestions.Careful "careful"
                      Expect.equal reply.Strange FakeEngine.suggestions.Strange "strange"
                  | Error error -> failtest error

                  match Store.load stories id with
                  | Ok story -> Expect.equal story.Pages Fixture.story.Pages "the story is unchanged"
                  | Error error -> failtest error
              finally
                  Directory.Delete(root, true)
          }

          testTask "no model call while a turn is being written" {
              let root, stories, id = stored ()
              let calls = ref 0
              let scribe = Scribe.forStory id

              try
                  match! Scribe.claim scribe with
                  | Error refusal -> failtestf "could not take the pen: %A" refusal
                  | Ok claim ->
                      try
                          let! status, _ = get stories (suggesting calls (Ok FakeEngine.suggestions)) id
                          Expect.equal status 409 "refused while the pen is held"
                          Expect.equal calls.Value 0 "no model call"
                      finally
                          Scribe.release scribe claim

                  let! status, _ = get stories (suggesting calls (Ok FakeEngine.suggestions)) id
                  Expect.equal status 200 "answered once the pen is free"
              finally
                  Directory.Delete(root, true)
          }

          testTask "no model call once the whole party is dead (#153)" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-suggest-{Guid.NewGuid():N}")
              let stories = Store.StoriesRoot root
              let id = $"suggest-{Guid.NewGuid():N}"
              let calls = ref 0

              try
                  Expect.isOk (Store.create stories { Fixture.story.Header with Id = id }) "created"
                  let pages = Fixture.story.Pages

                  let avalanche =
                      match FakeFight.next (Evolve.ofPages pages) pages.Length "The avalanche comes down" with
                      | Some(Ok page) -> page
                      | other -> failtestf "no avalanche page: %A" other

                  for page in pages @ [ avalanche ] do
                      Expect.isOk (Store.append stories id page) $"page {page.Number}"

                  let! status, text = get stories (suggesting calls (Ok FakeEngine.suggestions)) id
                  Expect.equal status 409 "refused"
                  Expect.stringContains text "the tale has ended" "with the reason"
                  Expect.equal calls.Value 0 "no model call"
              finally
                  Directory.Delete(root, true)
          }

          testTask "asking does not hold the pen" {
              let root, stories, id = stored ()

              try
                  let! _ = get stories (suggesting (ref 0) (Ok FakeEngine.suggestions)) id
                  let scribe = Scribe.forStory id
                  let! writing = Scribe.isWriting scribe
                  Expect.isFalse writing "the pen is free"

                  match! Scribe.claim scribe with
                  | Ok claim -> Scribe.release scribe claim
                  | Error refusal -> failtestf "a turn could not take the pen: %A" refusal
              finally
                  Directory.Delete(root, true)
          }

          testTask "no moves from the model: a short 502, and the page shows no chips" {
              let root, stories, id = stored ()

              try
                  let! status, text =
                      get
                          stories
                          (suggesting (ref 0) (Error "the suggester's answer could not be read\n{raw reply}"))
                          id

                  Expect.equal status 502 "bad gateway"
                  Expect.isFalse ((text: string).Contains "raw reply") "only the reader's line"
              finally
                  Directory.Delete(root, true)
          }

          testTask "an unknown story is a 404 with no model call" {
              let root, stories, _ = stored ()
              let calls = ref 0

              try
                  let! status, _ = get stories (suggesting calls (Ok FakeEngine.suggestions)) "no-such-story"
                  Expect.equal status 404 "not found"
                  Expect.equal calls.Value 0 "no model call"
              finally
                  Directory.Delete(root, true)
          }

          testTask "the fake engine suggests the same three moves" {
              let backend: Backend.Backend = FakeEngine.create "canned" Fixture.story.Pages 0.0
              let! moves = backend.Suggest "anything" CancellationToken.None
              Expect.equal moves (Ok FakeEngine.suggestions) "canned moves"
          } ]
