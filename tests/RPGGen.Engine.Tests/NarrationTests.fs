/// Model calls against stub chat clients (no cassette): the narration cap and the empty narration (#76), and an
/// unreadable structured reply (#78).
module RPGGen.Engine.Tests.NarrationTests

open System
open System.Collections.Concurrent
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open FSharp.Control
open Microsoft.Extensions.AI
open RPGGen.Engine

/// A chat client that streams `deltas` as the reply, keeping every delta it produced and noting when the stream is
/// disposed (the HTTP response, in the real client).
type StubChat(deltas: string seq) =
    let produced = ConcurrentQueue<string>()
    let disposed = TaskCompletionSource()
    let asked = ConcurrentQueue<string>()

    /// The words of every message it was sent.
    member _.Asked = asked |> String.concat "\n"

    member _.Produced = produced.Count
    member _.Disposed = disposed.Task.IsCompleted

    interface IChatClient with
        member _.GetResponseAsync(_, _, _) = failwith "the narrator only streams"

        member _.GetStreamingResponseAsync(messages, _, _) =
            messages |> Seq.iter (_.Text >> asked.Enqueue)

            taskSeq {
                try
                    for text in deltas do
                        produced.Enqueue text
                        yield ChatResponseUpdate(ChatRole.Assistant, text)
                finally
                    disposed.TrySetResult() |> ignore
            }

        member _.GetService(_, _) = null
        member _.Dispose() = ()

/// A handler that fails every request: a test here never reaches LM Studio, ComfyUI or the voice sidecar (#211's arc
/// writer reached LM Studio through a plain HttpClient from 17 Dec to 20 Dec, #260).
type Offline() =
    inherit HttpMessageHandler()

    override _.SendAsync(request, _) = raise (HttpRequestException $"no live calls in tests: {request.RequestUri}")

/// `Offline`, and it counts what it refuses.
type private Counting() =
    inherit HttpMessageHandler()
    let refused = ConcurrentQueue<unit>()
    member _.Refused = refused.Count

    override _.SendAsync(request, _) =
        refused.Enqueue()
        raise (HttpRequestException $"no live calls in tests: {request.RequestUri}")

/// An engine whose Narrator is the stub, with no notebook (so an opening drafts no arc) and an HTTP client that fails
/// every request (the other agents are never called by an opening).
let private engineWith (stub: StubChat) =
    let engine = Shared.create (new HttpClient(new Offline())) Llm.defaults

    { engine with
        Narrator = Llm.agent stub "narrator" Prompts.narrator 0.9f
        Notebook = false }

let private open' (stub: StubChat) : Task<Result<RPGGen.Core.Page, string> * Shared.TurnEvent list> =
    task {
        let events = ConcurrentQueue<Shared.TurnEvent>()
        let! outcome = Pipeline.opening (engineWith stub) Samples.compass events.Enqueue CancellationToken.None
        return outcome, List.ofSeq events
    }

/// The number of text deltas in each streamed (narration) reply recorded in the compass cassette.
let private recordedNarrations () =
    IO.Directory.GetFiles(PipelineTests.cassette, "*.json")
    |> Array.toList
    |> List.choose (fun path -> Json.deserialize<Cassette.Entry>(IO.File.ReadAllText path) |> Result.toOption)
    |> List.filter (fun entry -> entry.Response.StartsWith "data:")
    |> List.map (fun entry ->
        entry.Response.Split('\n')
        |> Array.filter (fun line -> line.StartsWith "data: {")
        |> Array.sumBy (fun line ->
            use chunk = Text.Json.JsonDocument.Parse(line.Substring 6)

            chunk.RootElement.GetProperty("choices").EnumerateArray()
            |> Seq.sumBy (fun choice ->
                match choice.TryGetProperty "delta" with
                | true, delta ->
                    match delta.TryGetProperty "content" with
                    | true, content when
                        content.ValueKind = Text.Json.JsonValueKind.String && content.GetString() <> ""
                        ->
                        1
                    | _ -> 0
                | _ -> 0)))

[<Tests>]
let tests =
    testList
        "narration"
        [ testTask "a finished narration is the page's text" {
              let stub = new StubChat([ "The tide "; "turns at "; "Cliff Foot." ])
              let! (outcome: Result<RPGGen.Core.Page, string>), _ = open' stub
              let page = Expect.wantOk outcome "narrated"
              Expect.equal page.Narration "The tide turns at Cliff Foot." "the deltas joined"
          }

          testTask "an empty narration is a turn error, not a page" {
              let stub = new StubChat([ ""; "  "; "\n" ])
              let! (outcome: Result<RPGGen.Core.Page, string>), (events: Shared.TurnEvent list) = open' stub
              Expect.equal outcome (Error "the storyteller wrote nothing") "no page"
              Expect.isFalse (events |> List.exists _.IsPageReady) "no PageReady"
          }

          testTask "a narration that never ends stops at the cap, is a turn error and its stream is disposed" {
              let stub = new StubChat(Seq.initInfinite (fun index -> $"again {index} "))
              let! (outcome: Result<RPGGen.Core.Page, string>), (events: Shared.TurnEvent list) = open' stub

              Expect.equal
                  outcome
                  (Error $"the storyteller ran past {Llm.maxProseDeltas} tokens without finishing (a repetition loop)")
                  "no page"

              Expect.isFalse (events |> List.exists _.IsPageReady) "no PageReady"
              // The reader saw the deltas up to the cap, and nothing after it was asked for.
              Expect.equal
                  (events |> List.filter _.IsNarrationDelta |> List.length)
                  Llm.maxProseDeltas
                  "deltas up to the cap"

              Expect.isLessThanOrEqual stub.Produced (Llm.maxProseDeltas + 1) "nothing read past the cap"
              Expect.isTrue stub.Disposed "the stream (the HTTP response) was disposed"
          }

          testTask "a campaign's page 0 is told with its own plan, and no other is asked for (#515)" {
              let root = RepoRoot.find (IO.DirectoryInfo __SOURCE_DIRECTORY__)
              let text = IO.File.ReadAllText(IO.Path.Combine(root, "campaigns", "the-quiet-part.json"))
              let ready = Expect.wantOk (CampaignStore.read text) "reads"
              let stub = new StubChat([ "It rained on the rails." ])

              let engineOf (others: Counting) (stub: StubChat) notebook =
                  { Shared.create (new HttpClient(others)) Llm.defaults with
                      Narrator = Llm.agent stub "narrator" Prompts.narrator 0.9f
                      Notebook = notebook }

              // An opening without a plan asks only about its picture's setting.
              let plain = new Counting()

              let! (_: Result<RPGGen.Core.Page, string>) =
                  Pipeline.opening
                      (engineOf plain (new StubChat([ "It rained." ])) false)
                      Samples.compass
                      ignore
                      CancellationToken.None

              let others = new Counting()
              let engine = engineOf others stub true

              let! (outcome: Result<RPGGen.Core.Page, string>) =
                  Pipeline.campaign engine ready.Events ignore CancellationToken.None

              let page = Expect.wantOk outcome "told"
              Expect.equal (List.truncate ready.Events.Length page.Events) ready.Events "the file's page 0"
              let drafts = page.Events |> List.filter _.IsArcDrafted
              Expect.equal drafts.Length 1 "one plan"
              Expect.equal page.Narration "It rained on the rails." "in the storyteller's words"
              Expect.equal others.Refused plain.Refused "nothing is asked that an opening with no plan does not ask"

              // L3 on the words that are sent.
              let campaign = ready.Campaign
              Expect.stringContains stub.Asked campaign.Situation "what goes on as the book opens"

              for secret in
                  [ campaign.Throughline
                    campaign.Ending
                    yield! campaign.Places |> List.map _.Name
                    yield! campaign.Things |> List.map _.Name
                    for person in campaign.People do
                        person.Role

                        if person.Home <> "Railfoot" then
                            person.Name
                    for act in campaign.Acts do
                        act.Question

                        for event in act.Big :: act.Events do
                            event.What
                            event.Lead ] do
                  Expect.isFalse (stub.Asked.Contains secret) $"told to the storyteller: {secret}"
          }

          test "the cap leaves clear headroom over the longest recorded narration" {
              let longest = recordedNarrations () |> List.max
              Expect.isGreaterThan longest 100 "the cassette's narrations were found"
              Expect.isGreaterThanOrEqual Llm.maxProseDeltas (5 * longest) $"five times the longest ({longest} deltas)"
          } ]

/// A chat client whose every (non-streamed) reply is `text`.
type StubReply(text: string) =
    interface IChatClient with
        member _.GetResponseAsync(_, _, _) = Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, text)))

        member _.GetStreamingResponseAsync(_, _, _) = failwith "not streamed"
        member _.GetService(_, _) = null
        member _.Dispose() = ()

[<Tests>]
let unreadable =
    testList
        "model errors"
        [ testTask "an unreadable structured reply: the first line is for the reader, the raw reply follows (#78)" {
              let raw = """{"Beat": "C:\Users\someone\secret.txt" and then it stops"""
              let resolver = Llm.agent (new StubReply(raw)) "resolver" Prompts.resolver 0.4f

              let! (result: Result<int, string>), _, (call: Llm.CallRecord) =
                  Llm.runJson<int> resolver "Count" "{}" "prompt" CancellationToken.None

              let error = Expect.wantError result "does not parse"
              let lines = error.Split '\n'
              Expect.equal lines[0] "the storyteller's answer could not be read" "a short first line"
              Expect.stringContains error raw "the raw reply is kept after it (for the logs)"
              Expect.isTrue call.Resampled "resampled once"
          }

          testTask "the look writer: a person's fields become the stored line, a place keeps its one look (#258)" {
              let http = new System.Net.Http.HttpClient()

              let person =
                  """{"Who":"Adult","People":"Dwarf","Kind":"none","Age":"Old","Build":"Stout","Hair":"grey braids","Clothes":"a sea coat","Mark":"NoMark"}"""

              let engine =
                  { Shared.create http Llm.defaults with
                      PersonDescriber =
                          Llm.agent (new StubReply(person)) "persondescriber" LookPrompts.personDescriber 0.7f
                      Describer =
                          Llm.agent
                              (new StubReply("""{"Look":"a leaning stone tower"}"""))
                              "describer"
                              LookPrompts.describer
                              0.7f }

              let ask kind : RPGGen.Core.PlayersView.LookAsk =
                  { Kind = kind
                    Name = "Someone"
                    Pronouns = Some RPGGen.Core.Pronouns.She
                    Words = [] }

              let! (woman: Result<string, string>) =
                  LookStep.writer engine (ask RPGGen.Core.CastPerson) "prompt" CancellationToken.None

              Expect.equal woman (Ok "An old dwarf woman, stout, grey braids, a sea coat.") "her line"

              let! (tower: Result<string, string>) =
                  LookStep.writer engine (ask RPGGen.Core.CastPlace) "prompt" CancellationToken.None

              Expect.equal tower (Ok "a leaning stone tower") "the place's look as written"

              let broken =
                  { engine with
                      PersonDescriber = engine.Describer }

              let! (failed: Result<string, string>) =
                  LookStep.writer broken (ask RPGGen.Core.CastPerson) "prompt" CancellationToken.None

              Expect.isError failed "an answer without the fields is a failure"
          } ]

/// A chat client that answers each call from `replies`, in order, with 10 input and 5 output tokens counted for each.
type CountedReplies(replies: string list) =
    let calls = ref 0

    interface IChatClient with
        member _.GetResponseAsync(_, _, _) =
            let call = Interlocked.Increment &calls.contents - 1
            let reply = replies[min call (replies.Length - 1)]

            let response = ChatResponse(ChatMessage(ChatRole.Assistant, reply))
            response.Usage <- UsageDetails(InputTokenCount = 10L, OutputTokenCount = 5L)
            Task.FromResult response

        member _.GetStreamingResponseAsync(_, _, _) = failwith "not streamed"
        member _.GetService(_, _) = null
        member _.Dispose() = ()

[<Tests>]
let tokens =
    testList
        "model call tokens (#153)"
        [ testTask "a resampled call counts the tokens of both attempts, as it counts the seconds of both" {
              let resolver = Llm.agent (new CountedReplies([ "not json"; "5" ])) "resolver" Prompts.resolver 0.4f

              let! (_: Result<int, string>), _, (call: Llm.CallRecord) =
                  Llm.runJson<int> resolver "Count" "{}" "prompt" CancellationToken.None

              Expect.isTrue call.Resampled "the first reply did not parse"
              Expect.equal (call.InputTokens, call.OutputTokens) (Some 20L, Some 10L) "two calls' worth"
          }

          testTask "a call that parses the first time counts one attempt" {
              let resolver = Llm.agent (new CountedReplies([ "5" ])) "resolver" Prompts.resolver 0.4f

              let! (_: Result<int, string>), _, (call: Llm.CallRecord) =
                  Llm.runJson<int> resolver "Count" "{}" "prompt" CancellationToken.None

              Expect.isFalse call.Resampled "no resample"
              Expect.equal (call.InputTokens, call.OutputTokens) (Some 10L, Some 5L) "one call's worth"
          }

          test "the engine keeps no list of every call that only grows (#153)" {
              let calls =
                  typeof<RPGGen.Engine.Shared.Engine>.GetProperties()
                  |> Array.filter (fun property -> property.Name = "Calls")

              Expect.isEmpty calls "a long-lived server would hold every call record for ever"
          } ]
