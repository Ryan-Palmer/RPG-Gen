/// Retrieval in a whole turn (#31, docs/design/retrieval.md section 7), without a GPU: who reads the recalled section.
/// Each model request is answered with a recording of the same agent from the compass cassette, and every request
/// body is kept, so the bodies of a turn with the switch on can be compared with the same turn with it off.
module RPGGen.Engine.Tests.RecallTurnTests

open System
open System.IO
open System.Net
open System.Net.Http
open System.Text
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// The system message of a chat request (the agent's instructions, or a side question's rule), with CRLF turned into
/// LF: the compass cassette was recorded on Windows, where prompt literals carry CRLF, and on Linux the same prompts
/// carry LF (as Cassette.key normalises request bodies, #90).
let private systemOf (body: string) =
    use document = JsonDocument.Parse body

    document.RootElement.GetProperty("messages").[0].GetProperty("content").GetString()
    |> Option.ofObj
    |> Option.defaultValue ""
    |> _.Replace("\r\n", "\n")

/// An agent's instructions as `systemOf` gives them.
let private normal (instructions: string) = instructions.Replace("\r\n", "\n")

/// A model that answers each request with the first recording (by file name) of the same agent in `folder`, whatever
/// the request's user turn says, and keeps every request as (system message, body). A request from an agent the
/// cassette never heard (a side question) gets a 500, which those callers take as "no answer".
type ByAgent(folder: string) =
    inherit HttpMessageHandler()

    let recordings =
        Directory.GetFiles(folder, "*.json")
        |> Array.sort
        |> Array.toList
        |> List.choose (fun path -> Json.deserialize<Cassette.Entry>(File.ReadAllText path) |> Result.toOption)
        |> List.map (fun entry -> systemOf entry.Request, entry)

    let sent = Collections.Concurrent.ConcurrentQueue<string * string>() // a test fake's sink

    member _.Sent = List.ofSeq sent

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult "{}"
                | content -> content.ReadAsStringAsync ct

            let system = systemOf body
            sent.Enqueue(system, body)

            match recordings |> List.tryFind (fun (recorded, _) -> recorded = system) with
            | Some(_, entry) ->
                return
                    new HttpResponseMessage(
                        enum<HttpStatusCode> entry.Status,
                        Content =
                            new StringContent(
                                entry.Response,
                                Encoding.UTF8,
                                Headers.MediaTypeHeaderValue.Parse entry.ContentType
                            )
                    )
            | None ->
                return
                    new HttpResponseMessage(
                        HttpStatusCode.InternalServerError,
                        Content = new StringContent("no recording of this agent")
                    )
        }

/// One turn after `pages` with retrieval as given: the page, every request sent, and the embedder's requests.
let private turn (recall: bool) (pages: Page list) (input: string) =
    task {
        let model = new ByAgent(PipelineTests.cassette)
        use http = new HttpClient(model)
        let embedder, embedded = RecallTests.listening ()

        let recaller =
            { RecallTests.recallerOver embedder with
                // Whatever the word-hash scores are, the closest four are recalled.
                Settings = { Recall.defaults with Floor = 0.0 } }

        let engine =
            { Pipeline.create http Llm.defaults with
                Recall = if recall then Some recaller else None }

        let! page = Pipeline.turn engine PipelineTests.header pages input ignore CancellationToken.None
        return Expect.wantOk page "the turn is written", model.Sent, List.ofSeq embedded
    }

let private bodiesOf (system: string) (sent: (string * string) list) =
    sent |> List.filter (fun (agent, _) -> agent = normal system) |> List.map snd

let private hidden =
    [ "hidden-truth-of-the-ferry"
      "clue-on-the-beach"
      "clue-in-the-mill"
      "clue-tam-carries"
      "agenda-of-tam"
      "agenda-of-the-absent"
      "clock-name"
      "step-one"
      "scene-question?"
      "ending-good" ]

let private recallKeys =
    [ "recall"; "recalled"; "recalledchars"; "recallcandidates"; "recallbelow"; "recallfailed" ]

[<Tests>]
let tests =
    testList
        "recall in a turn"
        [ testTask "with the switch on and nothing to recall, the recorded story replays and nothing is embedded" {
              // Six pages and no chronicle entry: every request must be byte-identical, or the replay misses.
              let http = Cassette.httpClient (Cassette.Replay PipelineTests.cassette)
              let embedder, embedded = RecallTests.listening ()

              let engine =
                  { Pipeline.create http Llm.defaults with
                      Recall = Some(RecallTests.recallerOver embedder) }

              let! opening = Pipeline.opening engine Samples.compass ignore CancellationToken.None
              let first = Expect.wantOk opening "the opening replays"

              let! (pages: Page list) =
                  Samples.smokeScript
                  |> List.fold
                      (fun (written: Task<Page list>) input ->
                          task {
                              let! pages = written

                              let! page =
                                  Pipeline.turn engine PipelineTests.header pages input ignore CancellationToken.None

                              return pages @ [ Expect.wantOk page $"the turn '{input}' replays with the switch on" ]
                          })
                      (Task.FromResult [ first ])

              Expect.equal pages.Length 6 "opening + 5 turns"
              Expect.isEmpty embedded "no embedding request"

              for page in pages |> List.skip 1 do
                  Expect.equal (page.Timings.TryFind "recalled") (Some 0.0) "retrieval ran and recalled nothing"
                  Expect.equal (page.Timings.TryFind "recallcandidates") (Some 0.0) "there was nothing to recall"
          }

          testTask "only the Resolver reads what is recalled; the Interpreter's and Narrator's requests do not change" {
              let! played, _ = PipelineTests.playAll ()

              // The story so far, with chronicle entries on page 4 and on the last page (so pages 0 to 4 and the
              // first entry may be recalled) and the DM's notebook, secrets and all, as the plot step would have left it.
              let last = (List.last played).Number

              let pages =
                  played
                  |> List.map (fun page ->
                      { page with
                          Chronicle =
                              if page.Number = 4 then
                                  Some
                                      { From = 0
                                        ThesePages = "The party searched the shore and found a compass."
                                        WholeStory = "The party searched the shore and found a compass." }
                              elif page.Number = last then
                                  Some
                                      { From = 5
                                        ThesePages = "The party went on."
                                        WholeStory = "The party searched the shore, found a compass and went on." }
                              else
                                  None
                          Plotted = Some NotebookPromptTests.notebook })

              let input = "Mira studies the compass again"
              let! pageOff, sentOff, embeddedOff = turn false pages input
              let! pageOn, sentOn, embeddedOn = turn true pages input

              Expect.isEmpty embeddedOff "off: nothing is embedded"
              Expect.isNonEmpty embeddedOn "on: the memories and the query are embedded"

              Expect.equal
                  (List.last embeddedOn)
                  [ Recall.queryPrefix + Recall.question input pageOn.Actions ]
                  "the query: the player's words and the actions' intents"

              // The Resolver's request, and only it, carries the section.
              let resolverOn = bodiesOf Prompts.resolver sentOn
              let resolverOff = bodiesOf Prompts.resolver sentOff
              Expect.isNonEmpty resolverOn "the Resolver was asked"

              Expect.all
                  resolverOn
                  (fun body -> body.Contains Recall.heading)
                  "on: every Resolver request has the section"

              Expect.all resolverOn (fun body -> body.Contains "- Page ") "with a recalled page"
              Expect.all resolverOff (fun body -> not (body.Contains Recall.heading)) "off: none has"

              for system, name in
                  [ Prompts.interpreter, "Interpreter"
                    Prompts.narrator, "Narrator"
                    Prompts.objectCopier, "object copier"
                    Prompts.rollRule, "roll check" ] do
                  Expect.equal
                      (bodiesOf system sentOn)
                      (bodiesOf system sentOff)
                      $"the {name}'s requests are byte-identical"

              Expect.isNonEmpty (bodiesOf Prompts.narrator sentOn) "the Narrator was asked"
              Expect.isNonEmpty (bodiesOf Prompts.interpreter sentOn) "the Interpreter was asked"

              for system, body in sentOn do
                  if system <> normal Prompts.resolver then
                      Expect.isFalse (body.Contains Recall.heading) "no other request has the section"

              // The notebook is in no request and in nothing that was embedded.
              for text in (sentOn |> List.map snd) @ List.concat embeddedOn do
                  for secret in hidden do
                      Expect.isFalse (text.Contains secret) $"'{secret}' is in no request"

              // The same page either way (the canned Resolver answers the same), with the counts only when on.
              Expect.equal pageOn.Narration pageOff.Narration "the same page"
              Expect.equal pageOn.Events pageOff.Events "the same events"
              Expect.isGreaterThan pageOn.Timings.["recalled"] 0.0 "something was recalled"
              Expect.equal pageOn.Timings.["recallfailed"] 0.0 "and nothing failed"

              for key in recallKeys do
                  Expect.isFalse (pageOff.Timings.ContainsKey key) $"off: no '{key}' count"
          }

          testTask "an embedder that is away costs the turn nothing but the section" {
              let! played, _ = PipelineTests.playAll ()
              let last = (List.last played).Number

              let pages =
                  played
                  |> List.map (fun page ->
                      if page.Number = 4 then
                          { page with
                              Chronicle =
                                  Some
                                      { From = 0
                                        ThesePages = "The party searched the shore."
                                        WholeStory = "The party searched the shore." } }
                      elif page.Number = last then
                          { page with
                              Chronicle =
                                  Some
                                      { From = 5
                                        ThesePages = "The party went on."
                                        WholeStory = "The party searched the shore and went on." } }
                      else
                          page)

              let model = new ByAgent(PipelineTests.cassette)
              let http = new HttpClient(model)

              let away = Recall.embedderOf (fun _ -> raise (HttpRequestException "connection refused"))

              let engine =
                  { Pipeline.create http Llm.defaults with
                      Recall = Some(RecallTests.recallerOver away) }

              let! page =
                  Pipeline.turn
                      engine
                      PipelineTests.header
                      pages
                      "Mira studies the compass"
                      ignore
                      CancellationToken.None

              let written = Expect.wantOk page "the page is written all the same"

              Expect.equal written.Timings.["recallfailed"] 1.0 "the failure is counted"
              Expect.equal written.Timings.["recalled"] 0.0 "nothing recalled"

              Expect.all
                  (bodiesOf Prompts.resolver model.Sent)
                  (fun body -> not (body.Contains Recall.heading))
                  "the Resolver's request is as with the switch off"
          } ]
