/// Paid care is asked about (#585, docs/design/unasked.md), with a fake server: when it is asked, and what the answer does.
module RPGGen.Engine.Tests.CareStepTests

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
        let other = if word = "YES" then "NO" else "YES"

        let odds =
            if isSure then
                [ {| token = word; logprob = 0.0 |} ]
            else
                [ {| token = word; logprob = -0.6 |}; {| token = other; logprob = -0.8 |} ]

        let reply =
            Json.serialize
                {| id = "care"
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

let private world =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "opening: %A")
    |> Evolve.fold Evolve.empty

let private bram = CharacterId "bram"
let private care = TendWound(HealerId "old-tam", bram, bram, 1)
let private fact = SetFact("tide", "rising")

let private judge world word isSure ops : Task<Op list * Llm.CallRecord list> =
    let engine = Shared.create (new HttpClient(new Server(word, isSure))) Llm.defaults

    CareStep.judge engine world [] "Bram sits down by the fire." ops CancellationToken.None

let private count agent (calls: Llm.CallRecord list) =
    calls |> List.filter (fun call -> call.Agent = agent) |> List.length

[<Tests>]
let tests =
    testList
        "paid care is asked about (#585)"
        [ testTask "a clear NO drops the care, and its price written a second time" {
              let! (kept: Op list), (calls: Llm.CallRecord list) =
                  judge world "NO" true [ fact; care; ChangeGold(bram, -1) ]

              Expect.equal kept [ fact ] "nobody pays"
              Expect.equal (count "careasked" calls, count "careunasked" calls) (1, 1) "counted"
          }

          testTask "a YES keeps it, and so does a doubt" {
              for word, isSure in [ "YES", true; "NO", false ] do
                  let! (kept: Op list), (calls: Llm.CallRecord list) = judge world word isSure [ fact; care ]
                  Expect.equal kept [ fact; care ] $"{word}, sure: {isSure}"
                  Expect.equal (count "careunasked" calls) 0 "nothing dropped"
          }

          testTask "nothing is asked with no care in the answer, nor of care for a dying hero" {
              let hero = world.Characters[bram]

              let dying =
                  { world with
                      Characters = world.Characters.Add(bram, { hero with Life = Down }) }

              let! (kept: Op list), (calls: Llm.CallRecord list) = judge world "NO" true [ fact ]
              Expect.equal (kept, calls) ([ fact ], []) "no care"
              let! (kept: Op list), (calls: Llm.CallRecord list) = judge dying "NO" true [ care ]
              Expect.equal (kept, calls) ([ care ], []) "a gold is little for a life"
          } ]
