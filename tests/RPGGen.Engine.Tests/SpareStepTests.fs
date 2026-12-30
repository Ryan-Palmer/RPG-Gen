/// The question whether the player wants a foe left alive whom a blow would kill (#546).
module RPGGen.Engine.Tests.SpareStepTests

open System.Net
open System.Net.Http
open System.Text
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Answers each question in turn with the next word, and keeps what was asked.
type private Answers(words: string list) =
    inherit HttpMessageHandler()
    let asked = System.Collections.Concurrent.ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> System.Threading.Tasks.Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            let word = words |> List.tryItem asked.Count |> Option.defaultValue "HMM"
            asked.Enqueue body

            let reply =
                """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
                    .Replace("WORD", word)

            return
                new HttpResponseMessage(
                    HttpStatusCode.OK,
                    Content = new StringContent(reply, Encoding.UTF8, "application/json")
                )
        }

let private mira, private wolf = CharacterId "mira", CharacterId "wolf"

let private blow: PlannedAction =
    { Actor = mira
      Intent = "Mira strikes"
      Kind = Attack(wolf, None) }

let private ask words felled =
    let odds = new Answers(words)
    let engine = Shared.create (new HttpClient(odds)) Llm.defaults

    let kept, calls =
        (SideQuestions.askSpared
            engine
            Evolve.empty
            [ "Knock it out!" ]
            "Mira strikes again."
            RulingAnswers.none
            felled
            CancellationToken.None)
            .Result

    RulingAnswers.tryFind kept blow, odds.Asked, calls |> List.filter (fun call -> call.Agent = "spared") |> List.length

[<Tests>]
let tests =
    testList
        "the spare question (#546)"
        [ test "asked in both orders, with the fight's earlier lines; two clear answers spare" {
              let kept, asked, count = ask [ "YES"; "YES" ] [ blow, wolf ]
              Expect.equal (kept, asked.Length, count) (Some(SpareAnswer [ wolf ]), 2, 1) "spared"
              Expect.stringContains asked.Head "Knock it out!" "what was written before"
          }

          test "a foe whom two heroes strike down together is asked about once" {
              let other = { blow with Actor = CharacterId "bram" }
              let kept, asked, count = ask [ "YES"; "YES" ] [ blow, wolf; other, wolf ]
              Expect.equal (kept, asked.Length, count) (Some(SpareAnswer [ wolf ]), 2, 1) "once, in both orders"
          }

          test "a yes about a second foe keeps the first who was spared by the same order" {
              let odds = new Answers([ "YES"; "YES" ])
              let engine = Shared.create (new HttpClient(odds)) Llm.defaults
              let grey = CharacterId "grey"
              let typed = RulingAnswers.none.Add((mira, blow.Intent), SpareAnswer [ wolf ])

              let kept, _ =
                  (SideQuestions.askSpared
                      engine
                      Evolve.empty
                      []
                      "/spare wolf"
                      typed
                      [ blow, grey ]
                      CancellationToken.None)
                      .Result

              Expect.equal (Spare.wanted kept) (Set [ wolf; grey ]) "both"
          }

          test "one doubt, or nobody killed, changes nothing" {
              Expect.equal
                  (ask [ "YES"; "NO" ] [ blow, wolf ])
                  (None, (ask [ "YES"; "NO" ] [ blow, wolf ] |> fun (_, asked, _) -> asked), 0)
                  "no"

              Expect.equal (ask [] []) (None, [], 0) "no call"
          } ]
