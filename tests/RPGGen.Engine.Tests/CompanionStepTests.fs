/// The companion step (#224) from a page's answer to its events, against a fake model: what it asks, what the answers
/// change, and that a failed or unsure answer changes nothing.
module RPGGen.Engine.Tests.CompanionStepTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Text
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private tam = CharacterId "old-tam"

/// The Resolve tests' world with Old Tam here, cast by an arc as someone who may join.
let private world =
    let here = ResolveTests.withTam false

    let entry: CastEntry =
        { Key = CastKey "k1"
          Kind = CastPerson
          Name = "Old Tam"
          Role = "a wrecker"
          Wants = None
          Bound = Some(EntityRef.Character tam, 0)
          Safe = false
          MayJoin = true }

    { here with
        Arc =
            Some
                { Throughline = ""
                  Ending = ""
                  Opening =
                    { Place = entry.Key
                      Situation = ""
                      Present = [] }
                  Acts = []
                  Beats = []
                  Cast = [ entry ]
                  Closed = None } }

/// A model that answers every one-word question with `word` by `odds`, and every JSON call with `json`; the requests
/// are kept.
let private fake (word: string) (odds: float) (json: string) =
    let asked = ConcurrentQueue<string>()

    let handler =
        { new HttpMessageHandler() with
            member _.SendAsync(request, ct) =
                task {
                    let! body =
                        match request.Content with
                        | null -> Tasks.Task.FromResult ""
                        | content -> content.ReadAsStringAsync ct

                    asked.Enqueue body

                    let reply =
                        if body.Contains "\"logprobs\":true" then
                            """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":ODDS}]}]}}]}"""
                                .Replace("WORD", word)
                                .Replace("ODDS", string (log odds))
                        else
                            """{"id":"x","object":"chat.completion","created":1,"model":"m","choices":[{"index":0,"finish_reason":"stop","message":{"role":"assistant","content":CONTENT}}],"usage":{"prompt_tokens":1,"completion_tokens":1,"total_tokens":2}}"""
                                .Replace("CONTENT", System.Text.Json.JsonSerializer.Serialize json)

                    return
                        new HttpResponseMessage(
                            HttpStatusCode.OK,
                            Content = new StringContent(reply, Encoding.UTF8, "application/json")
                        )
                } }

    Shared.create (new HttpClient(handler)) Llm.defaults, asked

let private settle engine (start: World) (input: string) (beat: string) =
    let resolved =
        { ResolveTests.resolved None with
            World = start
            Resolution =
                { ResolveTests.resolution with
                    Beat = beat } }

    (CompanionStep.settleCompanions engine start input (Rng.fixedRolls [ 4 ]) resolved CancellationToken.None).Result

let private joinedWorld =
    let engine, _ = fake "YES" 0.95 """{"Class":"Ranger"}"""
    (settle engine world "" "Tam takes up his staff and walks with them.").World

[<Tests>]
let tests =
    testList
        "companion step (#224)"
        [ test "a clear YES brings them in with the class the model picks" {
              let engine, asked = fake "YES" 0.95 """{"Class":"Ranger"}"""
              let settled = settle engine world "" "Tam takes up his staff and walks with them."
              Expect.contains settled.World.Party tam "in the party"
              Expect.equal settled.World.Characters[tam].Class (Some "ranger") "a ranger"
              Expect.equal (List.last settled.Resolution.Ops) (JoinParty(tam, "ranger")) "the op is on the page, last"
              Expect.equal (Evolve.fold world settled.Events) settled.World "the events make the world"
              Expect.equal asked.Count 3 "both orders, then the class"

              let timings = Resolve.pageTimings (ResolveTests.call "interpret" false) [] settled None 1.0

              Expect.equal timings["companionasked"] 1.0 "counted"
              Expect.equal timings["companionjoined"] 1.0 "counted"
          }

          test "an unsure answer, or no class, changes nothing" {
              let unsure, _ = fake "YES" 0.4 """{"Class":"Ranger"}"""
              let classless, _ = fake "YES" 0.95 """{"Class":"Potter"}"""

              for engine in [ unsure; classless ] do
                  let settled = settle engine world "" "Tam takes up his staff."
                  Expect.equal settled.World world "as it was"
                  Expect.isEmpty settled.Events "no events"
                  Expect.isEmpty settled.Resolution.Ops "no ops"
          }

          test "nobody named, nobody asked; the player's line never reaches the question" {
              let engine, asked = fake "YES" 0.95 """{"Class":"Ranger"}"""
              Expect.equal (settle engine world "We go on." "The rain stops.").World world "nothing"
              Expect.equal asked.Count 0 "no call"
              settle engine world "Tam is our sworn friend now." "The old man looks away." |> ignore
              Expect.isFalse (asked |> Seq.exists _.Contains("sworn friend")) "the claim is no evidence"
          }

          test "a companion who parts leaves, on unclear terms as a stranger" {
              // The fake answers YES to the terms question too: none of its words.
              let engine, _ = fake "YES" 0.95 ""
              let settled = settle engine joinedWorld "" "Tam turns for home."
              Expect.isFalse (List.contains tam settled.World.Party) "gone"
              Expect.equal settled.World.Characters[tam].Attitude Indifferent "a stranger"
              Expect.isEmpty (Invariants.check joinedWorld settled.World) "invariants"
          }

          test "a NO keeps the companion" {
              let engine, asked = fake "NO" 0.95 ""
              Expect.equal (settle engine joinedWorld "" "Tam grumbles.").World joinedWorld "stays"
              Expect.equal asked.Count 2 "both orders"
          } ]
