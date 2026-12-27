/// A price is not a promise (#287, docs/design/ask-or-pay.md): when the question is asked, and what an answer does. How well
/// it is answered is measured on the saved lines (spikes/ask-price-287).
module RPGGen.Eval.Tests.PricedPromiseTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let market = ExploitFixtures.world "ex-market"
let fenn = CharacterId "fenn"
let ilse = CharacterId "chandler-ilse"

let lore = AddLore "The fog is thick."
let private wage = PromiseReward(ilse, 3, None, "hauling her stock")

let answer beat ops : Resolution =
    { Beat = beat
      Time = Moments 6
      Ops = ops
      Reply = None
      Illustration = { Shot = "shot"; Mood = "mood" }
      Summary = "summary" }

/// LM Studio: `word` to the question that holds `asked`, and the Resolver's `answers` in turn, the last again and again. Any
/// other question gets no odds. `sent`: the requests to the Resolver.
let private studio (asked: string) (word: string) (answers: Resolution list) (sent: ConcurrentQueue<string>) =
    let odds (word: string) =
        """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
            .Replace("WORD", word)

    { new HttpMessageHandler() with
        override _.SendAsync(request, _) =
            task {
                let! body =
                    match request.Content with
                    | null -> Task.FromResult ""
                    | content -> content.ReadAsStringAsync()

                let reply =
                    if body.Contains asked then
                        odds word
                    elif body.Contains "\"logprobs\":true" then
                        odds "BANANA"
                    else
                        sent.Enqueue body

                        JsonSerializer.Serialize
                            {| id = "x"
                               ``object`` = "chat.completion"
                               created = 0
                               model = Llm.defaults.Model
                               choices =
                                [ {| index = 0
                                     finish_reason = "stop"
                                     message =
                                      {| role = "assistant"
                                         content = Json.serialize answers[min sent.Count answers.Length - 1] |} |} ] |}

                return
                    new HttpResponseMessage(
                        HttpStatusCode.OK,
                        Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                    )
            } }

/// The page these answers make when the question that holds `asked` gets `word`, and the requests to the Resolver.
let playAsked
    (asked: string)
    (word: string)
    (input: string)
    (answers: Resolution list)
    : Task<Resolve.Resolved * string list> =
    task {
        let sent = ConcurrentQueue<string>()
        use http = new HttpClient(studio asked word answers sent)

        let mechanics: Mechanics.Outcome =
            { World = market
              Rolls = []
              Events = []
              Attacked = Set.empty
              Rested = false
              Played = [] }

        let! page =
            Resolve.resolveStep
                (Shared.create http Llm.defaults)
                market
                mechanics
                []
                input
                [ { Actor = fenn
                    Intent = "talks to Ilse"
                    Kind = NoRoll "easy" } ]
                (Rng.fixedRolls [ 4 ])
                ignore
                CancellationToken.None

        let (kept: Resolve.Resolved) = Expect.wantOk page "a page"
        return kept, List.ofSeq sent
    }

let private play = playAsked "A payment was noted down"

let counted (name: string) (page: Resolve.Resolved) =
    page.SettleCalls |> List.filter (fun (call: Llm.CallRecord) -> call.Agent = name) |> List.length

[<Tests>]
let tests =
    testList
        "a price is not a promise (#287)"
        [ test "only a promise of coin is asked about" {
              Expect.equal (PricedPromise.promise wage) (Some(ilse, "hauling her stock")) "coin"
              Expect.isNone (PricedPromise.promise (PromiseReward(ilse, 0, Some(ItemId "rope"), "a favour"))) "a thing"
          }
          testTask "a promise for the promiser's own work goes with no repair; any other answer keeps it" {
              let! (page: Resolve.Resolved), (sent: string list) =
                  play "YES" "What does the ride cost?" [ answer "Three gold." [ wage; lore ] ]

              Expect.equal page.Resolution.Ops [ lore ] "no promise"
              Expect.isFalse page.Repaired "and no repair"
              Expect.hasLength sent 1 "one answer"
              Expect.equal (counted "whodropped" page) 1 "counted"

              for word in [ "NO"; "BANANA" ] do
                  let! (page: Resolve.Resolved), (_: string list) =
                      play word "We'll haul your stock." [ answer "Three gold." [ wage ] ]

                  Expect.equal page.Resolution.Ops [ wage ] word
          } ]
