/// A turn of a campaign file's story (#515): what is really so is sent to the Resolver on every page, and to nobody else.
module RPGGen.Engine.Tests.CampaignTurnTests

open System
open System.Collections.Concurrent
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine

/// Keeps what it is asked and fails it.
type private Overheard(asked: ConcurrentQueue<string>) =
    inherit HttpMessageHandler()

    override _.SendAsync(request, ct) =
        task {
            match request.Content with
            | null -> ()
            | content ->
                let! body = content.ReadAsStringAsync ct
                asked.Enqueue body

            return raise (HttpRequestException "no live calls in tests")
        }

let private answering (asked: ConcurrentQueue<string>) (reply: string) =
    { new IChatClient with
        member _.GetResponseAsync(messages, _, _) =
            messages |> Seq.iter (_.Text >> asked.Enqueue)
            Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))

        member _.GetStreamingResponseAsync(_, _, _) = failwith "not streamed"
        member _.GetService(_, _) = null
        member _.Dispose() = () }

[<Tests>]
let tests =
    testList
        "a turn of a campaign file's story (#515)"
        [ testTask "what is really so goes to the Resolver, and to no other reader" {
              let root = RepoRoot.find (IO.DirectoryInfo __SOURCE_DIRECTORY__)
              let text = IO.File.ReadAllText(IO.Path.Combine(root, "campaigns", "the-quiet-part.json"))
              let ready = Expect.wantOk (CampaignStore.read text) "reads"
              let hero = (Evolve.fold Evolve.empty ready.Events).Party.Head
              let interpreter, resolver, others = ConcurrentQueue(), ConcurrentQueue(), ConcurrentQueue()
              let narrator = new NarrationTests.StubChat([ "The rain falls." ])
              let agent name client = Llm.agent client name "" 0.0f

              let resolution: Resolution =
                  { Beat = "They wait in the rain."
                    Time = Moments 6
                    Ops = []
                    Reply = None
                    Illustration = { Shot = "Rain"; Mood = "grim" }
                    Summary = "They wait." }

              let planned: Interpretation =
                  { Actions =
                      [ { Actor = hero
                          Intent = "wait"
                          Kind = NoRoll "waiting" } ] }

              let engine =
                  { Shared.create (new HttpClient(new Overheard(others))) Llm.defaults with
                      Interpreter = agent "interpreter" (answering interpreter (Json.serialize planned))
                      Resolver = agent "resolver" (answering resolver (Json.serialize resolution))
                      Narrator = agent "narrator" narrator }

              let opening: Page =
                  { NotebookPromptTests.blank 0 with
                      Events = ready.Events }

              let! outcome =
                  Pipeline.turn engine PipelineTests.header [ opening ] "We wait." ignore CancellationToken.None

              let page: Page = Expect.wantOk outcome "played"

              // The plot step after the page: the plotter, the reviser and every question.
              let! (_: PlotStep.PlotStep) =
                  PlotStep.plotStep (PlotStep.plotter engine) [ opening; page ] CancellationToken.None

              let truth = ready.Campaign.Truth
              let sent (asked: ConcurrentQueue<string>) = String.concat "\n" asked
              Expect.stringContains (sent resolver) truth "the Resolver reads it"
              Expect.stringContains (sent resolver) "Never write anything against it" "with its rules"
              Expect.stringContains (sent resolver) "may tell a part of it" "and what may be told"
              Expect.isFalse ((sent interpreter).Contains truth) "not the Interpreter"
              Expect.isFalse (narrator.Asked.Contains truth) "not the storyteller"
              Expect.isGreaterThan others.Count 0 "others were asked"
              // Its first words, which JSON does not escape.
              Expect.isFalse ((sent others).Contains(truth.Substring(0, 30))) "nor anybody else"
              let world = Evolve.fold Evolve.empty ready.Events

              Expect.isFalse
                  ((ArcPrompts.reviseUser world [ opening ] world.Arc.Value (ActBreak 1)).Contains truth)
                  "nor the reviser"

              let ordinary =
                  { world with
                      Arc = world.Arc |> Option.map (fun arc -> { arc with Truth = None }) }

              Expect.equal (ArcPrompts.truthNote ordinary) "" "an ordinary story has no such line"
          } ]
