/// Roll a world (#42): the route asks the backend once with the world roller's prompt over the reader's line, and
/// returns the world with Core's reasons beside it. The prompt and schema themselves are tested in the Engine tests.
module RPGGen.Server.Tests.RollTests

open System.Collections.Concurrent
open System.IO
open System.Text
open System.Threading.Tasks
open Expecto
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection
open Giraffe
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

/// A backend whose RollWorld answers `answer` and keeps the prompts it was asked with.
let private rolling
    (prompts: ConcurrentQueue<string>)
    (answer: Result<Creation.WorldChoice, string>)
    : Backend.Backend =
    { Tales = []
      Opening = fun _ _ _ _ -> Task.FromResult(Error "not used")
      Turn = fun _ _ _ _ _ -> Task.FromResult(Error "not used")
      Suggest = fun _ _ -> Task.FromResult(Error "not used")
      Builder = FakeEngine.builder (fun _ -> Task.CompletedTask)
      RollWorld =
        fun prompt _ ->
            prompts.Enqueue prompt
            Task.FromResult answer
      Ask = fun _ _ _ -> Task.FromResult(Error "not used")
      Chronicle = fun _ _ -> Task.FromResult(Error "not used") }

/// POST the route with `body`: the status and the reply's text.
let private post (backend: Backend.Backend) (body: string) : Task<int * string> =
    task {
        let context = DefaultHttpContext()

        context.RequestServices <-
            ServiceCollection()
                .AddGiraffe()
                .AddSingleton<Json.ISerializer>(Json.Serializer(RPGGen.Engine.Json.options))
                .BuildServiceProvider()

        context.Request.Method <- "POST"
        context.Request.Body <- new MemoryStream(Encoding.UTF8.GetBytes body)
        context.Response.Body <- new MemoryStream()
        let finish: HttpFunc = fun ctx -> Task.FromResult(Some ctx)
        let! _ = Roll.roll backend (Pictures.none ()) finish context
        let text = Encoding.UTF8.GetString((context.Response.Body :?> MemoryStream).ToArray())
        return context.Response.StatusCode, text
    }

let private replyOf (text: string) =
    match Json.deserialize<Roll.Reply> text with
    | Ok reply -> reply
    | Error error -> failtest error

[<Tests>]
let tests =
    testList
        "roll a world"
        [ test "the fake engine's world passes Core's rules, and its twins do not" {
              Expect.isOk (Creation.opening FakeEngine.rolledWorld) "the canned world begins"
              Expect.equal (Roll.reply FakeEngine.rolledWorld).Reasons [] "no reasons"

              Expect.contains
                  (Roll.reply (FakeEngine.rollWorld "a pair of twins")).Reasons
                  "two characters share a name"
                  "the twins are refused by Core"
          }

          testTask "one call with the reader's line; the world comes back with no reasons" {
              let prompts = ConcurrentQueue()

              let! status, text =
                  post (rolling prompts (Ok FakeEngine.rolledWorld)) """{"Line":"  a heist in a city of canals "}"""

              Expect.equal status 200 "answered"

              Expect.equal
                  (List.ofSeq prompts)
                  [ TablePrompts.rollWorldUser "a heist in a city of canals" ]
                  "one call, the trimmed line"

              let reply = replyOf text
              Expect.equal reply.World FakeEngine.rolledWorld "the world as the roller gave it"
              Expect.equal reply.Reasons [] "no reasons"
          }

          testTask "a world Core refuses is still an answer, with every reason" {
              let broken =
                  { FakeEngine.rolledWorld with
                      Title = ""
                      Party =
                          FakeEngine.rolledWorld.Party
                          |> List.map (fun pc ->
                              { pc with
                                  Array = { pc.Array with Str = 15; Dex = 15 } }) }

              let! status, text = post (rolling (ConcurrentQueue()) (Ok broken)) """{"Line":"anything"}"""
              Expect.equal status 200 "answered: the reader edits the form"
              let reply = replyOf text
              Expect.equal reply.World broken "the world as given, unrepaired"
              Expect.contains reply.Reasons "the title is empty" "the world's reason"

              Expect.isTrue
                  (reply.Reasons |> List.exists (fun reason -> reason.Contains "Standard Array"))
                  "each character's reason"

              Expect.equal reply.Reasons (Roll.reply broken).Reasons "Core's reasons"
          }

          testTask "an empty body or line leaves the world to the roller" {
              let prompts = ConcurrentQueue()
              let! status, _ = post (rolling prompts (Ok FakeEngine.rolledWorld)) ""
              Expect.equal status 200 "an empty body"
              let! status, _ = post (rolling prompts (Ok FakeEngine.rolledWorld)) """{"Line":null}"""
              Expect.equal status 200 "a null line"

              Expect.equal
                  (List.ofSeq prompts)
                  [ TablePrompts.rollWorldUser ""; TablePrompts.rollWorldUser "" ]
                  "the empty-line prompt"
          }

          testTask "a long line or unreadable JSON is refused before any model call" {
              let prompts = ConcurrentQueue()
              let long = String.replicate (Creation.maxLine + 1) "a"
              let! status, text = post (rolling prompts (Ok FakeEngine.rolledWorld)) $$"""{"Line":"{{long}}"}"""
              Expect.equal status 400 "too long"
              Expect.stringContains text $"longer than {Creation.maxLine}" "says why"
              let! status, _ = post (rolling prompts (Ok FakeEngine.rolledWorld)) "{not json"
              Expect.equal status 400 "unreadable"
              Expect.isEmpty prompts "no model call"
          }

          testTask "no readable world from the model is a 502 with a short reason" {
              let! status, text =
                  post (rolling (ConcurrentQueue()) (Error "the worldroller's answer could not be read")) "{}"

              Expect.equal status 502 "no world"
              Expect.stringContains text "could not be read" "the reader's part"
          } ]
