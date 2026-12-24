/// The Resolver chooses how a page ends (#387): its schema, both requests and the page.
module RPGGen.Engine.Tests.EndingTests

open System.Collections.Generic
open System.Net.Http
open System.Threading
open Microsoft.Extensions.AI
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Replies with `reply` and keeps what it was asked.
let private recording (reply: string) =
    let asked = List<string>()

    let keep (messages: IEnumerable<ChatMessage>) = messages |> Seq.map _.Text |> String.concat "\n" |> asked.Add

    asked,
    { new IChatClient with
        member _.GetResponseAsync(messages, _, _) =
            keep messages
            System.Threading.Tasks.Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))

        member _.GetStreamingResponseAsync(messages, options, ct) =
            keep messages
            (new NarrationTests.StubChat([ reply ]) :> IChatClient).GetStreamingResponseAsync(messages, options, ct)

        member _.GetService(_, _) = null
        member _.Dispose() = () }

let private compass = Setup.opening Samples.compass |> Result.defaultWith (failwithf "%A")

let private opening =
    { NotebookPromptTests.blank 0 with
        Events = compass
        Narration = "The rain falls." }

let private world = Evolve.fold Evolve.empty compass

let private schemaWith kinds = Schema.forType<Resolution>((Schema.Ids.ofWorld world).ending kinds)

/// A turn whose Resolver answers with `ending`: the page, the Resolver's request, the requests to the two narrators.
let private turnOn (pages: Page list) (ending: PageEnding option) =
    task {
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))
        let agent name client = Llm.agent client name "" 0.0f

        let _, interpreter = recording (Json.serialize { Actions = [] })

        let resolved, resolver =
            recording (
                Json.serialize
                    { Beat = "Bram opens the box."
                      Ending = ending
                      Time = Moments 6
                      Ops = []
                      Illustration = { Shot = "The box"; Mood = "calm" }
                      Summary = "Bram opened a box." }
            )

        let plain, narrator = recording "He opened it."
        let toLine, narratorToLine = recording "He opened it. A key!"

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = agent "interpreter" interpreter
                Resolver = agent "resolver" resolver
                Narrator = agent "narrator" narrator
                NarratorToLine = agent "narrator" narratorToLine }

        let! page =
            Pipeline.turn engine PipelineTests.header pages "Bram opens the box." ignore CancellationToken.None

        return Expect.wantOk page "played", Seq.exactlyOne resolved, List.ofSeq plain, List.ofSeq toLine
    }

let private key =
    { Ends = PageEnd.Find
      Line = "It holds a key." }

[<Tests>]
let tests =
    testList
        "how a page ends (#387)"
        [ test "the schema asks for the ending after the beat, of the kinds on offer" {
              let schema = schemaWith [ PageEnd.Find; PageEnd.Quiet ]
              Expect.stringContains schema "\"enum\":[\"Find\",\"Quiet\"]" "only those"
              Expect.isLessThan (schema.IndexOf "\"Beat\"") (schema.IndexOf "\"Ending\"") "after the beat"
              Expect.isLessThan (schema.IndexOf "\"Ends\"") (schema.IndexOf "\"Line\"") "the choice before the line"
          }

          test "with none on offer the schema and the request are as before" {
              Expect.equal (schemaWith []) (Schema.forType<Resolution>(Schema.Ids.ofWorld world)) "the schema"
              Expect.isFalse ((schemaWith []).Contains "Ending") "no field"
              Expect.equal (Prompts.endingNote []) "" "no note"
              Expect.equal (Prompts.lastLineNote None) "" "nor for the Narrator"
          }

          test "only the last line of the Narrator's instructions differs" {
              let invites = "End on a moment that invites the next deed, without asking a question."
              Expect.stringEnds Prompts.narrator invites "today's"
              let shared = Prompts.narrator.Replace(invites, "")
              Expect.stringStarts Prompts.narratorToLine shared "the rest is the same"
              Expect.isFalse (Prompts.narratorToLine.Contains invites) "not both"
          }

          testTask "the line reaches the page, its beat and the Narrator who ends on it" {
              let! page, resolve, plain, toLine = turnOn [ opening ] (Some key)
              Expect.stringContains resolve "THE PAGE'S ENDING, after the Beat." "asked for"
              Expect.stringContains resolve "- Sign: " "a sign is on offer"
              Expect.equal page.EndsOn (Some PageEnd.Find) "kept"
              Expect.equal page.Beat "Bram opens the box. It holds a key." "the beat ends on it"
              Expect.isEmpty plain "not the other Narrator"

              Expect.stringEnds
                  (List.exactlyOne toLine)
                  "THE PAGE'S LAST LINE: It holds a key."
                  "the end of its request"
          }

          testTask "after a page that ended on a sign, no sign is on offer" {
              let! _, resolve, _, _ =
                  turnOn
                      [ { opening with
                            EndsOn = Some PageEnd.Sign } ]
                      (Some key)

              Expect.isFalse ((resolve: string).Contains "- Sign: ") "off the list"
              Expect.stringContains resolve "- Quiet: " "the others stay"
          }

          testTask "a page with no ending is told as today" {
              let! page, _, plain, toLine = turnOn [ opening ] None
              Expect.equal page.EndsOn None "none kept"
              Expect.isEmpty toLine "the usual Narrator"
              Expect.isFalse ((List.exactlyOne plain: string).Contains "LAST LINE") "no note"
          } ]
