/// The hero question (#297): when its answer counts as clear, and how many calls that takes. A stand-in for the model
/// gives the odds.
module RPGGen.Engine.Tests.HeroQuestionTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"

let private world =
    match Setup.opening Samples.compass with
    | Ok events -> Evolve.fold Evolve.empty events
    | Error errors -> failwithf "%A" errors

let private fight =
    let combatant id =
        { Id = id
          Side = PartySide
          Initiative = 10
          Zone = None }

    { Round = 1
      Order = [ combatant mira; combatant bram ]
      Timers = []
      StartedOnPage = 1
      Fled = None }

/// Says YES with the odds `yes` gives a question's text, NO with the rest.
type private Odds(yes: string -> float) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Tasks.Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            asked.Enqueue body
            let odds = yes body

            let token (word: string) (share: float) = $"""{{"token":"{word}","logprob":{log share}}}"""

            let reply =
                $"""{{"choices":[{{"index":0,"message":{{"role":"assistant","content":"YES"}},"logprobs":{{"content":[{{"token":"YES","logprob":{log odds},"top_logprobs":[{token "YES" odds},{token "NO" (1.0 - odds)}]}}]}}}}]}}"""

            return new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(reply))
        }

/// Who is given something, and the number of calls.
let private ask heroes yes =
    task {
        let odds = new Odds(yes)
        let engine = Shared.create (new HttpClient(odds)) Llm.defaults
        let! given, _ = Interpret.whoIsGiven engine world fight "Mira strikes." heroes CancellationToken.None
        return given, odds.Asked.Length
    }

[<Tests>]
let tests =
    testList
        "the hero question (#297)"
        [ testTask "a clear YES takes one call, a clear NO two" {
              let! answer =
                  ask [ mira; bram ] (fun body -> if body.Contains "words give Mira something" then 0.99 else 0.01)

              Expect.equal answer (Map [ mira, true; bram, false ], 3) "Mira has something, Bram has not"
          }

          testTask "the orders disagree: in doubt, so the names decide" {
              let! answer = ask [ mira ] (fun body -> if body.Contains "one word: YES or NO" then 0.01 else 0.5)
              Expect.equal answer (Map.empty, 2) "NO at first, then no clear answer"
          }

          testTask "no clear answer at first: the second order is not asked" {
              let! answer = ask [ mira ] (fun _ -> 0.6)
              Expect.equal answer (Map.empty, 1) "in doubt after one call"
          } ]
