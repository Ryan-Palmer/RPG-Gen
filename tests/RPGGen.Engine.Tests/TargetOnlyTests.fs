/// A hero who is only the target of a cast, and the refused order they were given (#476, docs/design/stray-orders.md).
module RPGGen.Engine.Tests.TargetOnlyTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Text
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

/// Answers the odds questions with these words in turn, the last one ever after; HTTP 400 for an empty one.
type private Answers(first: string, later: string) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let word = if asked.IsEmpty then first else later

            let! body =
                match request.Content with
                | null -> Tasks.Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            asked.Enqueue body

            let reply =
                """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
                    .Replace("WORD", word)

            return
                new HttpResponseMessage(
                    (if word = "" then HttpStatusCode.BadRequest else HttpStatusCode.OK),
                    Content = new StringContent(reply, Encoding.UTF8, "application/json")
                )
        }

let private act actor kind : PlannedAction =
    { Actor = actor
      Intent = "acts"
      Kind = kind }

let private cure = act bram (Cast(SpellId "cure-wounds", [ mira ]))
let private refused = act mira (Impossible "Bram is the caster, not Mira")
let private strike = act mira (Attack(CharacterId "wolf", None))

let private settled (first, later) actions =
    let answers = new Answers(first, later)
    let engine = Shared.create (new HttpClient(answers)) Llm.defaults

    let kept, _ =
        (SideQuestions.dropTargetOrders engine world "Bram casts cure wounds on Mira." actions CancellationToken.None)
            .Result

    kept, answers.Asked

[<Tests>]
let tests =
    testList
        "only the target of a cast (#476)"
        [ test "ONLY in both orders drops the refused order, and nothing else" {
              let kept, asked = settled ("ONLY", "ONLY") [ cure; refused ]
              Expect.equal kept [ cure ] "the cast stays"
              Expect.equal asked.Length 2 "one question, in both orders"
              Expect.notEqual asked[0] asked[1] "the second in the other order"
              Expect.all asked _.Contains("give Mira something to do") "asked about the target"
          }

          test "an act, a doubt or a failed call keeps the order" {
              for answers, calls in [ ("ACT", "ONLY"), 1; ("ONLY", "ACT"), 2; ("HMM", "ONLY"), 1; ("ONLY", "HMM"), 2 ] do
                  let kept, asked = settled answers [ cure; refused ]
                  Expect.equal kept [ cure; refused ] $"%A{answers}"
                  Expect.equal asked.Length calls $"%A{answers}"

              for answers in [ "", "ONLY"; "ONLY", "" ] do
                  Expect.equal (fst (settled answers [ cure; refused ])) [ cure; refused ] $"%A{answers}"
          }

          test "nobody is asked about an order that can be played, a hero on whom nothing is cast, or a caster's own" {
              for actions in
                  [ [ cure; strike ]
                    [ cure; refused; strike ]
                    [ refused ]
                    [ act bram (Cast(SpellId "cure-wounds", [ bram ])); refused ]
                    [ act mira (Cast(SpellId "cure-wounds", [ mira ])); refused ] ] do
                  Expect.equal (settled ("ONLY", "ONLY") actions) (actions, []) $"%A{actions}"
          } ]
