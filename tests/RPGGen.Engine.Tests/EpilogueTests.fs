/// The epilogue's page (#581, docs/design/epilogue.md): what the Narrator is sent, what code writes, and which words ask for it.
module RPGGen.Engine.Tests.EpilogueTests

open System.Collections.Concurrent
open System.Net.Http
open System.Threading
open Expecto
open FSharp.Control
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

/// A narrator that writes one line and keeps what it was asked.
type private ListeningChat(heard: ConcurrentQueue<string>) =
    interface IChatClient with
        member _.GetResponseAsync(_, _, _) = failwith "the narrator only streams"

        member _.GetStreamingResponseAsync(messages, _, _) =
            messages |> Seq.iter (fun message -> heard.Enqueue message.Text)
            taskSeq { yield ChatResponseUpdate(ChatRole.Assistant, "Old Tam had mended his nets.") }

        member _.GetService(_, _) = null
        member _.Dispose() = ()

let private arc: Arc =
    { Throughline = "hidden-throughline"
      Ending = "who sank the ferry?"
      Opening =
        { Place = CastKey "k1"
          Situation = ""
          Present = [] }
      Acts = []
      Beats = []
      Cast = []
      Closed = None
      Truth = None }

let private book =
    [ { blank 0 with Events = setupEvents }
      { blank 1 with
          Summary = "Old Tam showed them the wreck."
          Narration = "Old Tam showed them the wreck." }
      { blank 2 with
          Summary = "Old Tam thanked them."
          Narration = "In the end the ferry was found. Old Tam thanked them."
          Plotted = Some notebook
          Arced = Some [ ArcDrafted arc; BookClosed 2 ] } ]

let private play (words: string) =
    task {
        let heard = ConcurrentQueue<string>()
        let engine = Shared.create (new HttpClient(new NarrationTests.Offline())) Llm.defaults

        let engine =
            { engine with
                Narrator = Llm.agent (new ListeningChat(heard)) "narrator" Prompts.narrator 0.9f }

        let! turned =
            Pipeline.turnOrAsk
                engine
                PipelineTests.header
                book
                (Shared.PlayerTurn.first words)
                ignore
                CancellationToken.None

        return turned, String.concat "\n" heard
    }

[<Tests>]
let tests =
    testList
        "epilogue page"
        [ testTask "the button's words get the page: code's first line, who is on it, and the book's own lines alone" {
              let! (turned: Result<Shared.Turned, string>), (heard: string) = play Epilogue.asked

              match turned with
              | Ok(Shared.Written page) ->
                  Expect.equal page.Number 3 "the page after the last"
                  Expect.equal page.Input Epilogue.asked "the words"
                  Expect.equal page.Narration "Some months had gone by.\n\nOld Tam had mended his nets." "its text"
                  Expect.equal page.Cast (Some [ tam ]) "who is drawn beside the party"
                  Expect.stringContains page.Shot.Value.Shot "Old Tam" "and is in the shot"
                  Expect.isTrue (Epilogue.isTold (book @ [ page ])) "marked"
                  Expect.isTrue (Aftermath.outsidePlot (book @ [ page ])) "the plot step asks nothing about it"
              | other -> failtest $"no page: %A{other}"

              for told in
                  [ "Old Tam is alive."
                    "From the story: Old Tam showed them the wreck."
                    "In the end the ferry was found." ] do
                  Expect.stringContains heard told "told"

              for hidden in [ "hidden-throughline"; "hidden-truth"; "clue-"; "agenda-of" ] do
                  Expect.isFalse (heard.Contains hidden) $"{hidden} is the plan's"
          }

          testTask "other words are an ordinary turn, which asks the Interpreter first" {
              let! asked =
                  task {
                      try
                          let! _ = play "We look around."
                          return "no question"
                      with error ->
                          return error.Message
                  }

              Expect.stringContains asked "no live calls in tests" "the Interpreter's question, which no test may send"
          } ]
