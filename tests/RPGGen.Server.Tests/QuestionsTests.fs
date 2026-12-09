/// The ask route (#120): a question to the DM between pages. Rules questions are answered by code with no model call;
/// others by the asker, never while a turn is being written; a check is offered as a `/check` command; nothing is
/// stored and no time passes. The players-only prompt is checked for leaks in PlayersViewTests.
module RPGGen.Server.Tests.QuestionsTests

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

/// A backend whose Ask answers as the fake engine does and counts its calls.
let private asking (calls: int ref) : Backend.Backend =
    { Tales = []
      Opening = fun _ _ _ _ -> Task.FromResult(Error "not used")
      Turn = fun _ _ _ _ _ -> Task.FromResult(Error "not used")
      Suggest = fun _ _ -> Task.FromResult(Error "not used")
      RollWorld = fun _ _ -> Task.FromResult(Error "not used")
      Ask =
        fun prompt _ ->
            Interlocked.Increment &calls.contents |> ignore
            Task.FromResult(Ok(FakeEngine.answer prompt)) }

/// The fixture stored under a story id of its own (scribes are per id and live as long as the process).
let private stored () =
    let root = Path.Combine(Path.GetTempPath(), $"rpggen-ask-{Guid.NewGuid():N}")
    let stories = Store.StoriesRoot root
    let id = $"ask-{Guid.NewGuid():N}"
    Expect.isOk (Store.create stories { Fixture.story.Header with Id = id }) "created"

    for page in Fixture.story.Pages do
        Expect.isOk (Store.append stories id page) $"page {page.Number}"

    root, stories, id

/// POST the route with a question: the status and the reply's text.
let private post (stories: Store.StoriesRoot) (backend: Backend.Backend) (id: string) (question: string) : Task<int * string> =
    task {
        let context = DefaultHttpContext()

        context.RequestServices <-
            ServiceCollection()
                .AddGiraffe()
                .AddSingleton<Json.ISerializer>(Json.Serializer(RPGGen.Engine.Json.options))
                .BuildServiceProvider()

        context.Request.Method <- "POST"
        context.Request.Body <- new MemoryStream(Encoding.UTF8.GetBytes(Json.serialize {| Question = question |}))
        context.Response.Body <- new MemoryStream()
        let finish: HttpFunc = fun ctx -> Task.FromResult(Some ctx)
        let! _ = Questions.ask stories backend (Pictures.none ()) id finish context
        let text = Encoding.UTF8.GetString((context.Response.Body :?> MemoryStream).ToArray())
        return context.Response.StatusCode, text
    }

let private replyOf (text: string) =
    match Json.deserialize<Questions.Reply> text with
    | Ok reply -> reply
    | Error error -> failtest error

/// The story as stored: unchanged by any question.
let private unchanged (stories: Store.StoriesRoot) (id: string) =
    match Store.load stories id with
    | Ok story ->
        Expect.equal story.Pages Fixture.story.Pages "no page written"
        Expect.equal story.World.Clock Fixture.story.World.Clock "no time passed"
    | Error error -> failtest error

[<Tests>]
let tests =
    testList
        "ask route (#120)"
        [ testTask "a question for the DM: one model call, the answer, nothing stored" {
              let root, stories, id = stored ()
              let calls = ref 0

              try
                  let! status, text = post stories (asking calls) id "/ask how far is the tower?"
                  Expect.equal status 200 "answered"
                  Expect.equal calls.Value 1 "one model call"
                  let reply = replyOf text
                  Expect.equal reply.Question "how far is the tower?" "the question without /ask"
                  Expect.equal reply.Source "dm" "the DM's"
                  Expect.isNone reply.Check "no check"
                  Expect.equal reply.Page (Fixture.story.Pages.Length - 1) "the latest page"
                  unchanged stories id
              finally
                  Directory.Delete(root, true)
          }

          testTask "a question a roll would settle offers a check command" {
              let root, stories, id = stored ()

              try
                  let! status, text = post stories (asking (ref 0)) id "is he lying?"
                  Expect.equal status 200 "answered"
                  let reply = replyOf text
                  Expect.equal reply.Check (Some "/check insight") "the offer"
                  Expect.equal reply.Skill (Some "Insight") "its skill"
                  unchanged stories id
              finally
                  Directory.Delete(root, true)
          }

          testTask "a rules question is answered by code, with no model call, even while a turn is written" {
              let root, stories, id = stored ()
              let calls = ref 0
              let scribe = Scribe.forStory id

              try
                  match! Scribe.claim scribe with
                  | Error refusal -> failtestf "could not take the pen: %A" refusal
                  | Ok claim ->
                      try
                          let! status, text = post stories (asking calls) id "/ask how many hit points do we have?"
                          Expect.equal status 200 "answered"
                          let reply = replyOf text
                          Expect.equal reply.Source "rules" "code's"
                          Expect.stringContains reply.Answer "hit points" "the answer"
                          Expect.equal calls.Value 0 "no model call"
                      finally
                          Scribe.release scribe claim

                  unchanged stories id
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
                          let! status, _ = post stories (asking calls) id "how far is the tower?"
                          Expect.equal status 409 "refused while the pen is held"
                          Expect.equal calls.Value 0 "no model call"
                      finally
                          Scribe.release scribe claim
              finally
                  Directory.Delete(root, true)
          }

          testTask "an empty or long question is a 400 with no model call" {
              let root, stories, id = stored ()
              let calls = ref 0

              try
                  let! empty, _ = post stories (asking calls) id "/ask   "
                  Expect.equal empty 400 "empty"
                  let! long, _ = post stories (asking calls) id (String('x', Questions.maxQuestion + 1))
                  Expect.equal long 400 "long"
                  Expect.equal calls.Value 0 "no model call"
              finally
                  Directory.Delete(root, true)
          }

          testTask "an unknown story is a 404" {
              let root, stories, _ = stored ()

              try
                  let! status, _ = post stories (asking (ref 0)) "no-such-story" "how far?"
                  Expect.equal status 404 "not found"
              finally
                  Directory.Delete(root, true)
          }

          test "the asker's schema offers both kinds of answer, every one an object, and the skills by name" {
              let schema = Schema.tableReply
              Expect.stringContains schema "\"Told\"" "told"
              Expect.stringContains schema "\"NeedsCheck\"" "needs a check"
              Expect.stringContains schema "\"Insight\"" "a skill"
              Expect.isFalse (schema.Contains "\"null\"") "no null choice"
              Expect.isLessThan (schema.IndexOf "\"Told\"") (schema.IndexOf "\"NeedsCheck\"") "told first"
          }

          test "the asker's prompt ends with the question and the ask" {
              let prompt = Questions.prompt (StoryView.ofStory Fixture.story) "  how far is the tower? "
              Expect.stringContains prompt "THE PLAYER ASKS: how far is the tower?" "the question, trimmed"
              Expect.stringEnds prompt "Your answer as the DM." "the ask last"
              Expect.stringContains Prompts.asker "Never invent new facts" "the asker keeps to what it was shown"
          }

          test "a long answer is cut on a word" {
              let tidy = Prompts.tidyAnswer (String.replicate 200 "word ")
              Expect.isLessThanOrEqual tidy.Length (Prompts.maxAnswer + 1) "capped"
              Expect.stringEnds tidy "…" "marked"
          } ]
