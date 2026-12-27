/// The blow question (#314, docs/design/blow-at-thing.md) after the attack question, with a fake server: when it is
/// asked, and what its answer does.
module RPGGen.Engine.Tests.BlowTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// The attack question's reply, and the first word of every blow question; it keeps the questions asked.
type private Server(target: string, weapon: string, word: string) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    /// "attack" or "blow", in order.
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            let isBlow = body.Contains "What is this blow meant for?"
            asked.Enqueue(if isBlow then "blow" else "attack")

            let content = if isBlow then word else Json.serialize {| Target = target; Weapon = weapon |}

            let reply =
                Json.serialize
                    {| id = "blow"
                       ``object`` = "chat.completion"
                       created = 0
                       model = Llm.defaults.Model
                       choices =
                        [ {| index = 0
                             finish_reason = "stop"
                             message =
                              {| role = "assistant"
                                 content = content |}
                             logprobs =
                              {| content =
                                  [ {| token = content
                                       logprob = 0.0
                                       top_logprobs = [ {| token = content; logprob = 0.0 |} ] |} ] |} |} ] |}

            return
                new HttpResponseMessage(
                    HttpStatusCode.OK,
                    Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                )
        }

let private world =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "opening: %A")
    |> Evolve.fold Evolve.empty

let private bram = CharacterId "bram"

let private strikes: PlannedAction =
    { Actor = bram
      Intent = "Bram strikes the boathouse door"
      Kind = Attack(bram, None) }

let private ask (action: PlannedAction) target word : Task<PlannedAction * Llm.CallRecord list * string list> =
    task {
        let server = new Server(target, "bram-longsword", word)
        let engine = Shared.create (new HttpClient(server)) Llm.defaults

        let! settled, calls =
            SideQuestions.askAttack engine world "" "Bram strikes the boathouse door." action CancellationToken.None

        return settled, calls, server.Asked
    }

let private count agent (calls: Llm.CallRecord list) =
    calls |> List.filter (fun call -> call.Agent = agent) |> List.length

[<Tests>]
let tests =
    testList
        "the blow question (#314)"
        [ testTask "after NOBODY it is asked in both orders, and a thing is played" {
              let! (settled: PlannedAction), (calls: Llm.CallRecord list), (asked: string list) =
                  ask strikes "NOBODY" "THING"

              Expect.isTrue settled.Kind.IsCheck "a check"
              Expect.equal asked [ "attack"; "blow"; "blow" ] "the calls"

              Expect.equal
                  (count "blowcheck" calls, count "blowasked" calls, count "blowplayed" calls)
                  (2, 1, 1)
                  "counted"
          }

          testTask "somebody absent stays refused" {
              let! (settled: PlannedAction), (calls: Llm.CallRecord list), _ = ask strikes "NOBODY" "SOMEONE"
              Expect.equal settled.Kind (Impossible(AttackChoice.nobodyReason strikes.Intent)) "as before"
              Expect.equal (count "blowasked" calls, count "blowplayed" calls) (1, 0) "asked, nothing changed"
          }

          testTask "an attack on somebody listed asks nothing more" {
              let! (settled: PlannedAction), _, (asked: string list) = ask strikes "mira" "THING"
              Expect.isTrue settled.Kind.IsAttack "an attack (code refuses it later: a companion)"
              Expect.equal asked [ "attack" ] "one call"
          } ]
