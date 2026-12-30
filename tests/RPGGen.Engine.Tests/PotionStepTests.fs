/// A potion nobody asked for is asked about (#585, docs/design/potion-kept.md), with a fake server.
module RPGGen.Engine.Tests.PotionStepTests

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
        let other = "YES"

        let odds =
            if isSure then
                [ {| token = word; logprob = 0.0 |} ]
            else
                [ {| token = word; logprob = -0.6 |}; {| token = other; logprob = -0.8 |} ]

        let reply =
            Json.serialize
                {| id = "potion"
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

let private mira, bram = CharacterId "mira", CharacterId "bram"

/// Bram holds a potion.
let private world =
    let start =
        Setup.opening Samples.compass
        |> Result.defaultWith (failwithf "opening: %A")
        |> Evolve.fold Evolve.empty

    let own = start.Items.Values |> Seq.find (fun item -> item.Holder = HeldBy bram)

    let bottle =
        { own with
            Id = ItemId "bottle"
            Name = "Potion of Healing"
            Quantity = 1 }

    { start with
        Items = start.Items.Add(bottle.Id, bottle) }

let private poured who = Heal(who, "Bram uses a healing potion", Light)

let private unwanted word isSure ops : Task<string option * Llm.CallRecord list> =
    let engine = Shared.create (new HttpClient(new Server(word, isSure))) Llm.defaults
    PotionStep.unwanted engine world [] "Mira is fine." ops CancellationToken.None

let private count agent (calls: Llm.CallRecord list) =
    calls |> List.filter (fun call -> call.Agent = agent) |> List.length

[<Tests>]
let tests =
    testList
        "a potion nobody asked for (#585)"
        [ testTask "a clear NO gives the reason that the rules refuse it with" {
              let! (why: string option), (calls: Llm.CallRecord list) = unwanted "NO" true [ poured mira ]
              Expect.equal why (Some(PotionKept.reason world.Characters[mira].Name)) "why"

              Expect.equal
                  (count "potioncheck" calls, count "potionasked" calls, count "potionkept" calls)
                  (2, 1, 1)
                  "both orders, counted"
          }

          testTask "YES and a doubt let it be used" {
              for word, isSure in [ "YES", true; "NO", false ] do
                  let! (why: string option), (calls: Llm.CallRecord list) = unwanted word isSure [ poured mira ]
                  Expect.equal (why, count "potionasked" calls) (None, 1) $"{word}, sure: {isSure}"
          }

          testTask "an answer that uses no potion is not asked about" {
              let! (why: string option), (calls: Llm.CallRecord list) =
                  unwanted "NO" true [ Heal(mira, "Cure Wounds", Light); SetFact("tide", "rising") ]

              Expect.equal (why, calls) (None, []) "nothing asked"
          } ]
