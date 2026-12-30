/// A paid reward told again is asked about (#430, docs/design/paid-twice.md), with a fake server.
module RPGGen.Engine.Tests.PaidAgainStepTests

open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Every question gets this word, at even odds with the other one when `isSure` is false.
type private Server(word: string, isSure: bool) =
    inherit HttpMessageHandler()

    override _.SendAsync(_, _) =
        let other = "NEW"

        let odds =
            if isSure then
                [ {| token = word; logprob = 0.0 |} ]
            else
                [ {| token = word; logprob = -0.6 |}; {| token = other; logprob = -0.8 |} ]

        let reply =
            Json.serialize
                {| id = "paid"
                   ``object`` = "chat.completion"
                   created = 0
                   model = Llm.defaults.Model
                   choices =
                    [ {| index = 0
                         finish_reason = "stop"
                         message = {| role = "assistant"; content = word |}
                         logprobs =
                          {| content =
                              [ {| token = word
                                   logprob = odds.Head.logprob
                                   top_logprobs = odds |} ] |} |} ] |}

        Task.FromResult(
            new HttpResponseMessage(
                HttpStatusCode.OK,
                Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
            )
        )

let private bram = CharacterId "bram"

let private start =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "opening: %A")
    |> Evolve.fold Evolve.empty

/// Somebody who is no hero, at the party's side.
let private payer =
    { start.Characters[bram] with
        Id = CharacterId "miller"
        Name = "Miller Hanne"
        Kind = NonPlayer
        Location = start.PartyLocation }

/// They have paid the party 20 gold.
let private world =
    let id = PromiseId "payer-1"

    Evolve.fold
        start
        [ CharacterCreated payer
          PromiseMade
              { Id = id
                From = payer.Id
                Amount = 20
                Item = None
                For = "carrying his nets"
                Made = start.Clock
                Open = true }
          PromiseKept id ]

let private finished word isSure ops : Task<string option * Llm.CallRecord list> =
    let engine = Shared.create (new HttpClient(new Server(word, isSure))) Llm.defaults

    PaidAgainStep.finished engine world "And our twenty gold?" ops CancellationToken.None

let private count agent (calls: Llm.CallRecord list) =
    calls |> List.filter (fun call -> call.Agent = agent) |> List.length

[<Tests>]
let tests =
    testList
        "a paid reward told again (#430)"
        [ testTask "a clear ENDED gives the reason that the rules refuse the coin with" {
              let! (why: string option), (calls: Llm.CallRecord list) = finished "ENDED" true [ ChangeGold(bram, 20) ]
              Expect.equal why (Some(PaidAgain.reason [ payer.Name, 20 ])) "why"

              Expect.equal
                  (count "paidcheck" calls, count "paidasked" calls, count "paidended" calls)
                  (2, 1, 1)
                  "both orders, counted"
          }

          testTask "NEW and a doubt leave the coin" {
              for word, isSure in [ "NEW", true; "ENDED", false ] do
                  let! (why: string option), (calls: Llm.CallRecord list) =
                      finished word isSure [ ChangeGold(bram, 20) ]

                  Expect.equal (why, count "paidasked" calls) (None, 1) $"{word}, sure: {isSure}"
          }

          testTask "an answer that moves no coin is not asked about" {
              let! (why: string option), (calls: Llm.CallRecord list) =
                  finished "ENDED" true [ SetFact("tide", "rising") ]

              Expect.equal (why, calls) (None, []) "nothing asked"
          } ]
