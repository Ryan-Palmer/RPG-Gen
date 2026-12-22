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

let private settled engine (before: World) (input: string) (resolved: Resolve.Resolved) =
    (CompanionStep.settleCompanions engine before input (Rng.fixedRolls [ 4 ]) resolved CancellationToken.None).Result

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
            CompanionHeld = first.CompanionHeld }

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

              let party = CompanionCheck.partyBeside world tam |> String.concat ", "

              Expect.isTrue
                  (asked |> Seq.take 2 |> Seq.forall _.Contains($"The party: {party}."))
                  "told who the party is"

              let timings = Resolve.pageTimings (ResolveTests.call "interpret" false) [] settled None 1.0

              Expect.equal timings["companionasked"] 1.0 "counted"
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
          }

          test "a refused joining is on the page, and nobody is moved by it" {
              // Tam and Hob both say yes, with room for one.
              let hob = CharacterId "hob"

              let crowded =
                  let copy name =
                      { world.Characters[world.Party.Head] with
                          Id = CharacterId name
                          Name = name
                          Equipped = Set.empty }

                  let full =
                      Evolve.fold
                          world
                          [ for index in world.Party.Length + 1 .. Companions.maxLiving - 1 do
                                CharacterCreated(copy $"extra-{index}")
                            CharacterCreated
                                { world.Characters[tam] with
                                    Id = hob
                                    Name = "Hob" } ]

                  { full with
                      Arc =
                          full.Arc
                          |> Option.map (fun arc ->
                              { arc with
                                  Cast =
                                      arc.Cast
                                      @ [ { arc.Cast.Head with
                                              Key = CastKey "k2"
                                              Name = "Hob"
                                              Bound = Some(EntityRef.Character hob, 0) } ] }) }

              let moved =
                  let road =
                      { crowded.Locations[crowded.PartyLocation] with
                          Id = LocationId "road"
                          Name = "The Road" }

                  Evolve.fold crowded [ LocationCreated road; PartyMoved(road.Id, crowded.Party) ]

              let engine, _ = fake "YES" 0.95 """{"Class":"Ranger"}"""

              let page =
                  settled
                      engine
                      crowded
                      ""
                      { ResolveTests.resolved None with
                          World = moved
                          Resolution =
                              { ResolveTests.resolution with
                                  Beat = "Tam and Hob walk with them." } }

              let joined, left = [ tam; hob ] |> List.partition (fun who -> List.contains who page.World.Party)
              Expect.equal (joined.Length, left.Length) (1, 1) "room for one"

              Expect.equal page.World.Characters[left.Head].Location crowded.PartyLocation "the other is where he was"

              Expect.hasLength page.Rejected 2 "the move and the joining, both on the page"
              Expect.isTrue (page.Rejected |> List.exists _.Op.IsJoinParty) "the joining"
              Expect.isTrue (page.Rejected |> List.forall (_.Errors >> List.isEmpty >> not)) "with reasons"

              Expect.equal
                  (page.Rejected |> List.forall (fun rejection -> List.contains rejection.Op page.Resolution.Ops))
                  true
                  "requested, as any rejected op is"

              Expect.equal (Evolve.fold moved page.Events) page.World "the events make the world"
          } ]
