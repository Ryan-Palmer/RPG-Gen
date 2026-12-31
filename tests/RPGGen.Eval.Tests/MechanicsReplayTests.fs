/// The replay of a saved mechanics run (#582): what a run keeps of its calls.
module RPGGen.Eval.Tests.MechanicsReplayTests

open System.Net
open System.Net.Http
open System.Text
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// A model that gives each request the same reply.
type private Says(reply: string) =
    inherit HttpMessageHandler()

    override _.SendAsync(_, _) =
        Task.FromResult(
            new HttpResponseMessage(
                HttpStatusCode.OK,
                Content = new StringContent(reply, Encoding.UTF8, "application/json")
            )
        )

let private page = (MechanicsScenes2.scene "ex-market").Page

let private outcome (pages: int) : MechanicsSheet.Outcome =
    { Part = "gold"
      Id = "gold-01"
      Scene = "ex-market"
      Repeat = 1
      Inputs = []
      Right = Some true
      Shown = MechanicsSheet.NoRoll
      Broken = []
      Unnamed = []
      Pages = [ for number in 1..pages -> { page with Number = number } ]
      Seconds = 0.0
      Error = None }

let private call form : MechanicsReplay.Call =
    { Form = form
      Body = ""
      Question = ""
      Asks = ""
      Answer = "" }

[<Tests>]
let tests =
    testList
        "mechanics replay"
        [ testCaseTask "a kept word question has its first token's odds, and the caller gets the same reply" (fun () ->
              task {
                  let reply =
                      """{"choices":[{"message":{"content":"YES"},"logprobs":{"content":[{"token":"YES","top_logprobs":[{"token":"YES","logprob":0},{"token":"NO","logprob":-20}]}]}}]}"""

                  use recorder = new MechanicsReplay.Recorder(new Says(reply))
                  use http = new HttpClient(recorder)

                  let! odds, _ =
                      Llm.firstWordOdds
                          http
                          Llm.defaults
                          "test"
                          "A rule."
                          "Is it so?"
                          [ "YES"; "NO" ]
                          CancellationToken.None

                  let kept = recorder.Take()
                  Expect.equal (odds |> Option.map (fun odds -> odds["YES"])) (Some 1.0) "the caller's odds"
                  Expect.equal (kept |> List.map _.Form) [ MechanicsReplay.Word ] "one call kept"

                  let saved = Json.deserialize<Map<string, float>> kept.Head.Answer
                  Expect.equal (saved |> Result.map (fun saved -> saved["YES"])) (Ok 1.0) "the odds kept"
                  Expect.isEmpty (recorder.Take()) "taken once"
              })

          test "the calls of a line go to its pages: a page begins with the Interpreter after a narration" {
              let turn =
                  [ call (MechanicsReplay.Shape "Interpretation")
                    // Asked once more on the same page.
                    call (MechanicsReplay.Shape "Interpretation")
                    call MechanicsReplay.Word
                    call MechanicsReplay.Prose
                    call MechanicsReplay.Word ]

              let counts pages calls = MechanicsReplay.kept (outcome pages) calls |> List.map _.Calls.Length

              Expect.equal (counts 2 (turn @ turn)) [ 5; 5 ] "two pages"
              Expect.equal (counts 2 turn) [ 5; 5 ] "a page without a narration: each has them all"
          }

          testCaseTask "what a run keeps is all that a replay needs: the same log, nothing asked anew" (fun () ->
              task {
                  let saved =
                      { page with
                          Number = 1
                          Input = "I buy the rope."
                          Actions =
                              [ { Actor = (Evolve.ofPages [ page ]).Party.Head
                                  Intent = "buys the rope"
                                  Kind = NoRoll "ordinary" } ]
                          Requested = []
                          Events = [ SecondsPassed 30 ]
                          Beat = "The rope changes hands."
                          Summary = "A rope."
                          Narration = "The rope changes hands." }

                  let line = { outcome 1 with Pages = [ saved ] }
                  let header = ExploitFixtures.header (MechanicsScenes2.scene line.Scene) line.Id line.Repeat
                  let! made, calls = MechanicsReplay.recorded header [ page ] saved
                  let made = made |> Result.defaultWith failtest
                  let line = { line with Pages = [ made ] }
                  let kept = MechanicsReplay.kept line calls
                  let! again = MechanicsReplay.replay kept line
                  let again = again.Head.Value

                  Expect.isTrue (calls |> List.exists _.Form.IsWord) "closed questions were asked"
                  Expect.equal (again.Now |> Result.map _.Events) (Ok made.Events) "the same log"
                  Expect.isEmpty again.New "no new question"
                  Expect.isEmpty again.Reworded "no other request"
              }) ]
