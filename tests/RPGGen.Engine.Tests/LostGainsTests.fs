/// #309: a page whose gain the rules refused has its beat, shot and summary made true, and the Narrator is told.
module RPGGen.Engine.Tests.LostGainsTests

open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open FSharp.Control
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine

let private miraId = CharacterId "mira"

let private opening =
    let setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")

    { NotebookPromptTests.blank 0 with
        Events = setup
        Summary = "They came to the beach." }

let private agent name (client: IChatClient) = Llm.agent client name "" 0.0f

/// Answers every structured request with `reply` and keeps what it was asked.
type private Answering(reply: string) =
    let asked = System.Collections.Concurrent.ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    interface IChatClient with
        member _.GetResponseAsync(messages, _, _) =
            asked.Enqueue(messages |> Seq.map _.Text |> String.concat "\n")
            Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))

        member _.GetStreamingResponseAsync(_, _, _) = failwith "not streamed"
        member _.GetService(_, _) = null
        member _.Dispose() = ()

/// The storyteller, keeping what it was asked.
type private Telling() =
    let asked = System.Collections.Concurrent.ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    interface IChatClient with
        member _.GetResponseAsync(_, _, _) = failwith "streamed"

        member _.GetStreamingResponseAsync(messages, _, _) =
            asked.Enqueue(messages |> Seq.map _.Text |> String.concat "\n")
            taskSeq { ChatResponseUpdate(ChatRole.Assistant, "The rain falls.") }

        member _.GetService(_, _) = null
        member _.Dispose() = ()

let private resolution ops : Resolution =
    { Beat = "A stranger pays Mira."
      Time = Moments 6
      Ops = ops
      Illustration =
        { Shot = "Mira takes the gold"
          Mood = "glad" }
      Summary = "Mira collects her gold." }

/// 10,000 gp from nowhere: over the page's limit (#271), whatever else the rules say.
let private fortune = ChangeGold(miraId, 1_000_000)

let private amended =
    """{"Beat":"The stranger keeps his gold.","Shot":"The stranger shakes his head","Summary":"The stranger kept his gold."}"""

/// A turn whose Resolver answers `ops`, first and in the repair: the page, what the amender and the storyteller were
/// asked, and the summary shown on the open page.
let private turn (amender: string) ops =
    task {
        // Every side question fails (no server there), which keeps its default.
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))
        let rewriting, telling = new Answering(amender), new Telling()
        let events = System.Collections.Concurrent.ConcurrentQueue<Shared.TurnEvent>()

        let action =
            { Actor = miraId
              Intent = "wait"
              Kind = NoRoll "waiting" }

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = agent "interpreter" (new Answering(Json.serialize { Actions = [ action ] }))
                Resolver = agent "resolver" (new Answering(Json.serialize (resolution ops)))
                Amender = agent "amender" rewriting
                Narrator = agent "narrator" telling }

        let! page =
            Pipeline.turn
                engine
                PipelineTests.header
                [ opening ]
                "Mira takes her gold."
                events.Enqueue
                CancellationToken.None

        let shown =
            events
            |> Seq.choose (function
                | Shared.Resolved(_, summary, _, _) -> Some summary
                | _ -> None)
            |> Seq.toList

        return Expect.wantOk page "played", rewriting.Asked, List.exactlyOne telling.Asked, shown
    }

[<Tests>]
let tests =
    testList
        "lost gains (#309)"
        [ testTask "a refused gain: the words are written again, kept, shown and told" {
              let! (page: Page), (asked: string list), (told: string), (shown: string list) = turn amended [ fortune ]
              Expect.isNonEmpty page.Rejected "refused"
              Expect.equal page.Beat "The stranger keeps his gold." "the beat"
              Expect.equal page.Summary "The stranger kept his gold." "the summary"
              Expect.equal shown [ page.Summary ] "what the open page shows is what is kept"

              Expect.equal
                  page.Shot
                  (Some
                      { Shot = "The stranger shakes his head"
                        Mood = "glad" })
                  "the shot, its mood kept"

              let request = List.exactlyOne asked
              Expect.stringContains request "Summary: Mira collects her gold." "the draft"
              Expect.stringContains request "- Mira did not get 10000 gp." "what did not happen"
              Expect.stringContains told "The stranger keeps his gold." "the storyteller has the new beat"
              Expect.stringContains told "Keep to the beat in this: Mira did not get 10000 gp." "and the note"
              Expect.isFalse (told.Contains "- Mira did not get") "not among the facts"
              Expect.isFalse (told.Contains "A stranger pays Mira") "not the old beat"
              Expect.equal page.Timings["amendasked"] 1.0 "counted"
              Expect.equal page.Timings["amendfailed"] 0.0 "not failed"
          }

          testTask "a fact the same answer wrote about the gain reaches neither call; without a lost gain it does" {
              let rich = SetFact("party", "carries a fortune")
              let! _, (asked: string list), (told: string), _ = turn amended [ fortune; rich ]
              Expect.isFalse ((List.exactlyOne asked).Contains "carries a fortune") "the rewrite"

              Expect.isFalse
                  ((told.Split "\nFACTS:" |> Array.last).Contains "carries a fortune")
                  "the storyteller's facts"

              let! _, _, (told: string), _ = turn amended [ rich ]
              Expect.stringContains (told.Split "\nFACTS:" |> Array.last) "carries a fortune" "as before"
          }

          testTask "a rewrite that cannot be read or is empty: code says it after the draft" {
              for reply in [ "not json"; """{"Beat":"","Shot":"","Summary":""}""" ] do
                  let! (page: Page), _, _, _ = turn reply [ fortune ]
                  Expect.equal page.Beat "A stranger pays Mira. Mira did not get 10000 gp." "the beat"
                  Expect.equal page.Summary "Mira collects her gold. Mira did not get 10000 gp." "the summary"
                  Expect.equal page.Timings["amendfailed"] 1.0 "counted"
          }

          testTask "nothing refused, or a refusal that is no gain: no call and no word changed" {
              for ops in [ []; [ SetFact("stranger", "rich") ]; [ ChangeGold(miraId, -1_000_000) ] ] do
                  let! (page: Page), (asked: string list), (told: string), _ = turn amended ops
                  Expect.isEmpty asked $"{ops}: not asked"
                  Expect.equal page.Beat "A stranger pays Mira." "as written"
                  Expect.equal page.Summary "Mira collects her gold." "as written"
                  Expect.isFalse (told.Contains "did not get") "no fact"
                  Expect.equal page.Timings["amendasked"] 0.0 "counted"
          } ]
