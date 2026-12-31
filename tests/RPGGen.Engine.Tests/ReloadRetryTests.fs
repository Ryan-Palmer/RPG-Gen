/// A call survives LM Studio's server going away and coming back (#231): no model, a fake handler.
module RPGGen.Engine.Tests.ReloadRetryTests

open System
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Engine

let private settings = Llm.defaults

/// Asks every second for half a minute, on a clock of its own.
let private quick () =
    { Llm.Limit = TimeSpan.FromSeconds 30.0
      Llm.Poll = TimeSpan.FromSeconds 1.0
      Llm.Clock = WaitedClock() }

let private completion =
    """{"id":"x","object":"chat.completion","created":1,"model":"m","choices":[{"index":0,"message":{"role":"assistant","content":"hello"},"finish_reason":"stop"}],"usage":{"prompt_tokens":3,"completion_tokens":1,"total_tokens":4}}"""

/// `/api/v0/models`: the model is always downloaded, and loaded only when `loaded`.
let private models (loaded: bool) =
    let state = if loaded then "loaded" else "not-loaded"
    $"""{{"data":[{{"id":"{settings.Model}","state":"{state}"}}]}}"""

let private isModels (request: HttpRequestMessage) =
    match request.RequestUri with
    | null -> false
    | uri -> uri.AbsolutePath.EndsWith "/api/v0/models"

/// A fake server. Chat requests fail with a connection error for the first `failures`, then answer. `/models` lists
/// the model only from the `modelBack`th ask on (1 = always). Counts both.
type FakeServer(failures: int, modelBack: int) =
    inherit HttpMessageHandler()
    let mutable chats = 0 // a test fake's counters
    let mutable asks = 0

    member _.Chats = chats
    member _.Asks = asks

    override _.SendAsync(request, _) =
        let reply (text: string) =
            Task.FromResult(
                new HttpResponseMessage(
                    HttpStatusCode.OK,
                    Content = new StringContent(text, Text.Encoding.UTF8, "application/json")
                )
            )

        if isModels request then
            asks <- asks + 1
            reply (models (asks >= modelBack))
        else
            chats <- chats + 1

            if chats <= failures then
                raise (HttpRequestException "Connection reset by peer")
            else
                reply completion

/// A fake server that answers each request with `respond`; the chat calls numbered in `Failing` (1 = first) raise instead.
type Script(respond: HttpRequestMessage -> HttpResponseMessage) =
    inherit HttpMessageHandler()
    let mutable calls = 0 // a test fake's counter

    member val Failing: int list = [] with get, set
    member _.Calls = calls

    override this.SendAsync(request, _) =
        let models =
            match request.RequestUri with
            | null -> false
            | uri -> uri.AbsolutePath.EndsWith "/api/v0/models"

        if models then
            Task.FromResult(respond request)
        else
            calls <- calls + 1

            if List.contains calls this.Failing then
                raise (new HttpRequestException "reset")
            else
                Task.FromResult(respond request)

/// The exception a task fails with (the inner one, not the AggregateException).
let private failureOf (work: Task) : Task<exn> =
    task {
        try
            do! work
            return failwith "expected the call to fail"
        with error ->
            return error
    }

let private retriedTag (response: ChatResponse) =
    match response.AdditionalProperties with
    | null -> false
    | properties -> properties.ContainsKey Llm.retriedKey

let private retriedPath (response: ChatResponse) =
    match response.AdditionalProperties with
    | null -> None
    | properties ->
        match properties.TryGetValue Llm.retriedKey with
        | true, (:? string as path) -> Some path
        | _ -> None

let private ask (server: FakeServer) : Task<ChatResponse> =
    let client = Llm.chatClientWith (quick ()) (new HttpClient(server)) settings
    client.GetResponseAsync([ ChatMessage(ChatRole.User, "hi") ], null, CancellationToken.None)

type Answer = { X: int }

[<Tests>]
let tests =
    testList
        "reload retry (#231)"
        [ testTask "the reader is told why no page can be written yet, and nothing when the model is there (cold start)" {
              let list (fields: string) = $"""{{"data":[{{"id":"{settings.Model}",{fields}}}]}}"""

              let told (respond: unit -> HttpResponseMessage) =
                  let http = new HttpClient(new Script(fun _ -> respond ()))
                  Llm.readiness http settings CancellationToken.None

              /// The case and its words.
              let saying respond = told respond |> Task.map string

              let says (text: string) () = new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(text))

              let! off = saying (fun () -> raise (HttpRequestException "refused"))
              Expect.stringContains off "LM Studio is not answering" "off"
              Expect.stringContains off "scripts/dev.ps1 up" "how to start it"
              let! unloaded = saying (says (list "\"state\":\"not-loaded\""))
              Expect.stringContains unloaded "not loaded yet" "still loading"
              let! small = saying (says (list "\"state\":\"loaded\",\"loaded_context_length\":4096"))
              Expect.stringContains small "dev.ps1 mode play" "other settings"

              for well in
                  [ list "\"state\":\"loaded\",\"loaded_context_length\":12288"
                    list "\"state\":\"loaded\",\"loaded_context_length\":24576"
                    list "\"state\":\"loaded\"" // an LM Studio that does not say
                    """{"data":[]}"""
                    "no list" ] do
                  let! nothing = told (says well)
                  Expect.equal nothing Llm.Ready well
          }

          testTask "one failure, the model listed again: the call is retried once and succeeds, tagged retried" {
              let server = new FakeServer(1, 3)
              let! (response: ChatResponse) = ask server
              Expect.equal response.Text "hello" "the second try's reply"
              Expect.equal server.Chats 2 "two tries"
              Expect.equal server.Asks 3 "waited until /api/v0/models reported the model loaded"
              Expect.isTrue (retriedTag response) "recorded on the reply"
          }

          testTask "no failure: one call, no wait, not tagged" {
              let server = new FakeServer(0, 1)
              let! (response: ChatResponse) = ask server
              Expect.equal server.Chats 1 "one try"
              Expect.equal server.Asks 0 "never asked /models"

              Expect.isFalse (retriedTag response) "not tagged"
          }

          testTask "the model never comes back inside the limit: the first failure is raised, no second try" {
              let server = new FakeServer(1, Int32.MaxValue)
              let! outcome = failureOf (ask server :> Task)
              Expect.isTrue (Llm.isTransportFailure outcome) "the transport failure itself"
              Expect.equal server.Chats 1 "no retry"
              Expect.equal server.Asks 31 "asked at once, then each second to the limit"
          }

          testTask "the retry fails too: that failure is raised after one retry only" {
              let server = new FakeServer(5, 1)
              let! outcome = failureOf (ask server :> Task)
              Expect.equal server.Chats 2 "the call and one retry"
          }

          testTask "a reply with an error status is not a transport failure and is not retried" {
              let handler =
                  new Script(fun _ ->
                      new HttpResponseMessage(HttpStatusCode.BadRequest, Content = new StringContent("{}")))

              let client = Llm.chatClientWith (quick ()) (new HttpClient(handler)) settings

              let! outcome =
                  failureOf (
                      client.GetResponseAsync([ ChatMessage(ChatRole.User, "hi") ], null, CancellationToken.None)
                      :> Task
                  )

              Expect.isFalse (Llm.isTransportFailure outcome) "a 400 is an answer"
              Expect.equal handler.Calls 1 "not retried"
          }

          testTask "no /api/v0/models endpoint: the model is taken as not back and the first failure is raised" {
              let handler =
                  new Script(fun request ->
                      if isModels request then
                          new HttpResponseMessage(HttpStatusCode.NotFound)
                      else
                          new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(completion)))

              handler.Failing <- [ 1 ]
              let client = Llm.chatClientWith (quick ()) (new HttpClient(handler)) settings

              let! outcome =
                  failureOf (
                      client.GetResponseAsync([ ChatMessage(ChatRole.User, "hi") ], null, CancellationToken.None)
                      :> Task
                  )

              Expect.isTrue (Llm.isTransportFailure outcome) "the first failure"
              Expect.equal handler.Calls 1 "no second try, no load triggered"
          }

          testTask "the client still retries a 429 reply itself" {
              let mutable limited = true // a test fake's flag

              let handler =
                  new Script(fun _ ->
                      if limited then
                          limited <- false
                          new HttpResponseMessage(HttpStatusCode.TooManyRequests, Content = new StringContent("{}"))
                      else
                          new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(completion)))

              let client = Llm.chatClientWith (quick ()) (new HttpClient(handler)) settings

              let! (response: ChatResponse) =
                  client.GetResponseAsync([ ChatMessage(ChatRole.User, "hi") ], null, CancellationToken.None)

              Expect.equal response.Text "hello" "answered"
              Expect.equal handler.Calls 2 "the SDK's retry"
              Expect.isFalse (retriedTag response) "not our retry"
          }

          testTask "jsonWithLogprobs retries after a transport failure" {
              let reply = """{"choices":[{"message":{"content":"{}"}}]}"""

              let handler =
                  new Script(fun request ->
                      new HttpResponseMessage(
                          HttpStatusCode.OK,
                          Content = new StringContent(if isModels request then models true else reply)
                      ))

              handler.Failing <- [ 1 ]

              let! (outcome: Result<Llm.JsonReply, string>), (_: float) =
                  Llm.jsonWithLogprobs
                      (new HttpClient(handler))
                      settings
                      "s"
                      "u"
                      "n"
                      """{"type":"object"}"""
                      10
                      CancellationToken.None

              Expect.isOk outcome "answered after the retry"
              Expect.equal handler.Calls 2 "one retry"
          }

          testTask "a 400 while the model is not loaded, then loaded: waits, retries once, records the path" {
              let asks = ref 0
              let chats = ref 0

              let handler =
                  new Script(fun request ->
                      if isModels request then
                          asks.Value <- asks.Value + 1
                          // asks 1 and 2 (the check after the 400, the first poll): unloading; the third: loaded.
                          new HttpResponseMessage(
                              HttpStatusCode.OK,
                              Content = new StringContent(models (asks.Value >= 3))
                          )
                      else
                          chats.Value <- chats.Value + 1

                          if chats.Value = 1 then
                              new HttpResponseMessage(
                                  HttpStatusCode.BadRequest,
                                  Content = new StringContent("{\"error\":\"no model\"}")
                              )
                          else
                              new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(completion)))

              let client = Llm.chatClientWith (quick ()) (new HttpClient(handler)) settings

              let! (response: ChatResponse) =
                  client.GetResponseAsync([ ChatMessage(ChatRole.User, "hi") ], null, CancellationToken.None)

              Expect.equal response.Text "hello" "the retry's reply"
              Expect.equal chats.Value 2 "one retry"
              Expect.equal (retriedPath response) (Some "400-while-unloaded") "the path"
          }

          testTask "a 400 while the model is loaded is a plain error: not retried" {
              let handler =
                  new Script(fun request ->
                      if isModels request then
                          new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(models true))
                      else
                          new HttpResponseMessage(HttpStatusCode.BadRequest, Content = new StringContent("{}")))

              let client = Llm.chatClientWith (quick ()) (new HttpClient(handler)) settings

              let! _ =
                  failureOf (
                      client.GetResponseAsync([ ChatMessage(ChatRole.User, "hi") ], null, CancellationToken.None)
                      :> Task
                  )

              Expect.equal handler.Calls 1 "not retried"
          }

          testTask "a direct call's 400 while the model is not loaded is retried too" {
              let asks = ref 0
              let chats = ref 0

              let handler =
                  new Script(fun request ->
                      if isModels request then
                          asks.Value <- asks.Value + 1

                          new HttpResponseMessage(
                              HttpStatusCode.OK,
                              Content = new StringContent(models (asks.Value >= 2))
                          )
                      else
                          chats.Value <- chats.Value + 1

                          if chats.Value = 1 then
                              new HttpResponseMessage(HttpStatusCode.BadRequest, Content = new StringContent("{}"))
                          else
                              new HttpResponseMessage(
                                  HttpStatusCode.OK,
                                  Content = new StringContent("""{"choices":[{"message":{"content":"{}"}}]}""")
                              ))

              let! (outcome: Result<Llm.JsonReply, string>), (_: float) =
                  Llm.jsonWithLogprobs
                      (new HttpClient(handler))
                      settings
                      "s"
                      "u"
                      "n"
                      """{"type":"object"}"""
                      10
                      CancellationToken.None

              Expect.isOk outcome "answered after the retry"
              Expect.equal chats.Value 2 "one retry"
          }

          test "which errors count as the server going away" {
              Expect.isTrue (Llm.isTransportFailure (new HttpRequestException "x")) "connection"
              Expect.isTrue (Llm.isTransportFailure (IO.IOException "reset")) "io"

              Expect.isTrue
                  (Llm.isTransportFailure (InvalidOperationException("wrapped", new HttpRequestException "x")))
                  "inner"

              Expect.isFalse (Llm.isTransportFailure (OperationCanceledException())) "cancelled"
              Expect.isFalse (Llm.isTransportFailure (InvalidOperationException "x")) "other"
          }

          testTask "runJson through the agent marks the call record retried" {
              let reply = completion.Replace("hello", "{\\\"X\\\":7}")

              let handler =
                  new Script(fun request ->
                      new HttpResponseMessage(
                          HttpStatusCode.OK,
                          Content = new StringContent(if isModels request then models true else reply)
                      ))

              handler.Failing <- [ 1 ]
              let client = Llm.chatClientWith (quick ()) (new HttpClient(handler)) settings
              let agent = Llm.agent client "t" "sys" 0.0f

              let! (result: Result<Answer, string>), (_: string), (record: Llm.CallRecord) =
                  Llm.runJson<Answer> agent "answer" """{"type":"object"}""" "q" CancellationToken.None

              Expect.equal result (Ok { X = 7 }) "the retried call's reply"
              Expect.equal record.Retried (Some "transport") "the call record says which way"
              Expect.equal handler.Calls 2 "one failure, one retry"
          }

          testTask "firstWordOdds retries too and records it" {
              let body =
                  """{"choices":[{"message":{"content":"YES"},"logprobs":{"content":[{"token":"YES","logprob":-0.1,"top_logprobs":[{"token":"YES","logprob":-0.1}]}]}}]}"""

              let handler =
                  new Script(fun request ->
                      if isModels request then
                          new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(models true))
                      else
                          new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(body)))

              // The first chat call fails: Script raises for the call numbers in `failing`.
              handler.Failing <- [ 1 ]

              let! (odds: Map<string, float> option), (record: Llm.CallRecord) =
                  Llm.firstWordOdds
                      (new HttpClient(handler))
                      settings
                      "t"
                      "sys"
                      "q"
                      [ "YES"; "NO" ]
                      CancellationToken.None

              Expect.isSome odds "answered after the retry"
              Expect.equal record.Retried (Some "transport") "recorded"
          }

          testTask "a side question that is never answered is a failure after its limit, and is asked once (#594)" {
              let asked = ref 0

              let hung =
                  { new HttpMessageHandler() with
                      member _.SendAsync(_, ct) =
                          task {
                              incr asked
                              do! Task.Delay(Timeout.Infinite, ct)
                              return new HttpResponseMessage(HttpStatusCode.OK)
                          } }

              let! (odds: Map<string, float> option), (record: Llm.CallRecord) =
                  Llm.firstWordOddsWithin
                      (TimeSpan.FromMilliseconds 50.0)
                      (new HttpClient(hung))
                      settings
                      "t"
                      "sys"
                      "q"
                      [ "YES"; "NO" ]
                      CancellationToken.None

              Expect.isNone odds "nothing was read, so the caller keeps its default"
              Expect.equal record.Retried None "a silent model is not asked again"
              Expect.equal asked.Value 1 "one call"
          } ]
