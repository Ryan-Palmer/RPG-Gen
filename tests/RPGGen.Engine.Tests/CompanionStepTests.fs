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
          Pronouns = None
          Kind = CastPerson
          Name = "Old Tam"
          Role = "a wrecker"
          Wants = None
          Bound = Some(EntityRef.Character tam, 0)
          Safe = false
          Hub = None }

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
                  Closed = None
                  Truth = None } }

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

let private settled engine (before: World) (input: string) (resolved: Resolve.Resolved) =
    (CompanionStep.settleCompanions
        engine
        before.PartyLocation
        before
        None
        []
        input
        (Rng.fixedRolls [ 4 ])
        resolved
        CancellationToken.None)
        .Result

let private settle engine (start: World) (input: string) (beat: string) =
    settled
        engine
        start
        input
        { ResolveTests.resolved None with
            World = start
            Resolution =
                { ResolveTests.resolution with
                    Beat = beat } }

/// The page of a Resolver's own answer, applied as play applies it, then the companion step.
let private answered engine (start: World) (beat: string) (ops: Op list) =
    let first =
        ResolveTests.attempt
            (ResolveTests.context ())
            start
            false
            { ResolveTests.resolution with
                Beat = beat
                Ops = ops }

    Expect.isEmpty first.Rejected "no repair is asked for"

    first,
    settled
        engine
        start
        ""
        { ResolveTests.resolved None with
            World = first.World
            Resolution = first.Resolution
            Dropped = first.Dropped }

let private joinedWorld =
    (ResolveTests.attempt
        (ResolveTests.context ())
        world
        false
        { ResolveTests.resolution with
            Ops = [ JoinParty(tam, "ranger") ] })
        .World

[<Tests>]
let tests =
    testList
        "companion step (#224)"
        [ test "the class someone takes up is the model's pick of the twelve, or none" {
              for json, pick in [ """{"Class":"Ranger"}""", Some "ranger"; """{"Class":"Potter"}""", None ] do
                  let engine, _ = fake "" 1.0 json
                  let picked, _ = (CompanionStep.calling engine "Old Tam, a fisherman." CancellationToken.None).Result
                  Expect.equal picked pick json
          }

          test "nobody joins by the page's words, whatever the model would say" {
              let engine, asked = fake "YES" 0.95 """{"Class":"Ranger"}"""
              let settled = settle engine world "Tam joins us." "Tam takes up his staff and walks with them."
              Expect.equal settled.World world "as it was"
              Expect.equal asked.Count 0 "not even asked"
          }

          test "nobody named, nobody asked; the question knows the party, and never the player's line" {
              let engine, asked = fake "NO" 0.95 ""
              Expect.equal (settle engine joinedWorld "We go on." "The rain stops.").World joinedWorld "nothing"
              Expect.equal asked.Count 0 "no call"
              let settled = settle engine joinedWorld "Tam is a sworn traitor." "The old man looks away."
              let party = CompanionCheck.partyBeside joinedWorld tam |> String.concat ", "
              Expect.isTrue (asked |> Seq.forall _.Contains($"The party: {party}.")) "told who the party is"
              Expect.isFalse (asked |> Seq.exists _.Contains("sworn traitor")) "the claim is no evidence"

              let timings = Resolve.pageTimings (ResolveTests.call "interpret" false) [] settled None 1.0
              Expect.equal timings["companionasked"] 1.0 "counted"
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
              Expect.equal asked.Count 1 "one order settles a NO"
          }

          test "the answer's own move of a parting companion moves them alone" {
              let ops =
                  [ CreateLocation
                        { Name = "The Village"
                          Description = "Low houses."
                          Visual = "low houses"
                          ConnectTo = Some(Place "here")
                          WayThere = ""
                          WayBack = ""
                          PartyEntersNow = false }
                    MoveCharacter(tam, Place "the-village") ]

              for word, gone in [ "YES", true; "NO", false ] do
                  let engine, _ = fake word 0.95 ""
                  let first, page = answered engine joinedWorld "Tam turns for home." ops
                  Expect.equal first.World.PartyLocation joinedWorld.PartyLocation "the party is not dragged along"
                  Expect.equal page.World.PartyLocation joinedWorld.PartyLocation "nor after the question"

                  let place = if gone then LocationId "the-village" else joinedWorld.PartyLocation

                  Expect.equal page.World.Characters[tam].Location place $"{word}: where Tam is"
                  Expect.equal (List.contains tam page.World.Party) (not gone) $"{word}: a member"

                  Expect.equal
                      (page.Rejected |> List.map _.Op)
                      (if gone then [] else [ List.last ops ])
                      $"{word}: a move nobody parted by is on the page as refused"

                  Expect.contains
                      (page.Resolution.Ops)
                      (if gone then LeaveParty(tam, Indifferent) else List.last ops)
                      $"{word}: with its op"

                  let timings = Resolve.pageTimings (ResolveTests.call "interpret" false) [] page None 1.0
                  Expect.equal timings["companionheld"] 1.0 "counted as held"
                  Expect.equal timings["companionstayed"] (if gone then 0.0 else 1.0) $"{word}: and as not carried out"
                  Expect.equal timings["shapedropped"] 0.0 "not as a shape fix"
          }

          test "a betrayal the answer writes costs no repair, and the question settles it, named or not" {
              let engine, asked = fake "YES" 0.95 ""
              let turn = SetAttitude(tam, Hostile)
              let _, page = answered engine joinedWorld "The old man draws a knife on them." [ turn ]
              Expect.isGreaterThan asked.Count 0 "asked about"
              Expect.isFalse (List.contains tam page.World.Party) "gone"

              let refusing, _ = fake "NO" 0.95 ""
              let _, page = answered refusing joinedWorld "Tam scowls." [ turn ]
              Expect.equal page.World.Characters[tam].Attitude Friendly "a NO keeps him as he was"

              Expect.equal
                  page.Rejected
                  [ { Op = turn
                      Errors = [ CompanionCheck.stayed ] } ]
                  "and the page says so"
          } ]
