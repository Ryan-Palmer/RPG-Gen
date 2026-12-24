/// Turn and tear-out requests at the edge (#80): a bad body is a 400, a missing story a 404 with no scribe started,
/// and /story-files serves only pictures and sound.
module RPGGen.Server.Tests.TurnTests

open System
open System.Collections.Concurrent
open System.IO
open System.Text
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

/// A backend whose Turn writes the next page (the last canned page renumbered, with the player's words) and
/// records each input it was given.
let private recording (inputs: ConcurrentQueue<string>) : Backend.Backend =
    { Fixture.unused with
        Turn =
            fun _ pages { Input = input } _ _ ->
                inputs.Enqueue input
                let last = List.last pages

                Task.FromResult(
                    Ok(
                        Shared.Written
                            { last with
                                Number = pages.Length
                                Input = input }
                    )
                ) }

/// Run `test` with a stories folder holding `pages` under `id`, removed afterwards.
let private withPages
    (id: string)
    (pages: Page list)
    (test: Program.Services -> ConcurrentQueue<string> -> Task<unit>)
    =
    task {
        use folder = new Fixture.Stories()
        let stories = folder.Root
        let inputs = ConcurrentQueue<string>()

        Fixture.store stories { Fixture.story.Header with Id = id } pages

        do! test (Fixture.services stories (recording inputs)) inputs
    }

/// Run `test` with a stories folder holding the canned story under `id`, removed afterwards.
let private withStory (id: string) = withPages id Fixture.story.Pages

/// The canned story with an avalanche page after it: every party member is dead (#126).
let private buried: Page list =
    let pages = Fixture.story.Pages

    match FakeFight.next (Evolve.ofPages pages) pages.Length "The avalanche comes down" with
    | Some(Ok page) -> pages @ [ page ]
    | other -> failwith $"no avalanche page: {other}"

/// A response body that runs `heard` as soon as an event of this name has gone out, before anything after it.
type private Listening(event: string, heard: unit -> Task<unit>) =
    inherit MemoryStream()
    let pending = ref true

    override this.WriteAsync(bytes: ReadOnlyMemory<byte>, ct: CancellationToken) =
        this.Write bytes.Span

        if pending.Value && Encoding.UTF8.GetString(this.ToArray()).Contains $"event: {event}\n" then
            pending.Value <- false
            ValueTask(heard ())
        else
            ValueTask.CompletedTask

[<Tests>]
let tests =
    testList
        "turns"
        [ testTask "a turn sent the moment a page is shown is taken, though nothing is drawn (#361)" {
              do!
                  withStory "at-once" (fun services inputs ->
                      task {
                          let next = Http.request "POST" """{"Input":"walk on"}"""
                          let first = Http.request "POST" """{"Input":"look around"}"""

                          first.Response.Body <-
                              new Listening(
                                  "PageReady",
                                  fun () ->
                                      task {
                                          let! _ = Program.takeTurn services "at-once" Http.finish next
                                          ()
                                      }
                              )

                          let! _ = Program.takeTurn services "at-once" Http.finish first
                          Expect.equal next.Response.StatusCode 200 "the second is taken"
                          Expect.equal (List.ofSeq inputs) [ "look around"; "walk on" ] "both were written"
                      })
          }

          testTask "what is asked for while the DM answers waits for the answer (#361)" {
              do!
                  withStory "while-asking" (fun services inputs ->
                      task {
                          let asked = TaskCompletionSource()
                          let answer = TaskCompletionSource()

                          let ask _ prompt _ =
                              task {
                                  asked.SetResult()
                                  do! answer.Task
                                  return Ok(FakeEngine.answer prompt)
                              }

                          let services =
                              { services with
                                  Backend = { services.Backend with Ask = ask } }

                          let question = Http.request "POST" """{"Question":"how far is the tower?"}"""

                          let asking =
                              Questions.ask
                                  services.Stories
                                  services.Backend
                                  services.Pictures
                                  "while-asking"
                                  Http.finish
                                  question

                          do! asked.Task
                          let fork = Http.request "POST" """{"Page":1}"""
                          let forking = Program.fork services "while-asking" Http.finish fork
                          let turn = Http.request "POST" """{"Input":"walk on"}"""
                          Expect.isFalse forking.IsCompleted "the fork waits"
                          answer.SetResult()
                          let! _ = asking
                          let! _ = forking
                          Expect.equal question.Response.StatusCode 200 "answered"
                          Expect.equal fork.Response.StatusCode 201 "and then forked"
                          let! _ = Program.takeTurn services "while-asking" Http.finish turn
                          Expect.equal turn.Response.StatusCode 200 "and play goes on"
                          Expect.equal (List.ofSeq inputs) [ "walk on" ] "one turn"
                      })
          }

          testTask "a turn body that is not JSON with words in Input is a 400, and no turn runs" {
              do!
                  withStory "bad-bodies" (fun services inputs ->
                      task {
                          for body in
                              [ "{}"
                                "not json"
                                """{"Input":null}"""
                                ""
                                "null"
                                """{"Input":"   "}"""
                                """{"Input":5}""" ] do
                              let context = Http.request "POST" body
                              let! _ = Program.takeTurn services "bad-bodies" Http.finish context
                              Expect.equal context.Response.StatusCode 400 $"body {body}"

                          Expect.isEmpty inputs "no turn was written"
                          let story = Expect.wantOk (Store.load services.Stories "bad-bodies") "loads"
                          Expect.equal story.Pages.Length Fixture.story.Pages.Length "no page added"
                      })
          }

          testTask "a turn with words runs and stores its page (the 400s are not every body)" {
              do!
                  withStory "good-body" (fun services inputs ->
                      task {
                          let context = Http.request "POST" """{"Input":"  Mira looks around  "}"""
                          let! _ = Program.takeTurn services "good-body" Http.finish context
                          Expect.equal context.Response.StatusCode 200 "streamed"
                          Expect.equal (List.ofSeq inputs) [ "Mira looks around" ] "the turn got the trimmed words"
                          let story = Expect.wantOk (Store.load services.Stories "good-body") "loads"
                          Expect.equal story.Pages.Length (Fixture.story.Pages.Length + 1) "one page added"
                      })
          }

          testTask "the DM's question is streamed; nothing is stored, and the pen is free for the answer (#224)" {
              do!
                  withStory "questioned" (fun services inputs ->
                      task {
                          let backend: Backend.Backend =
                              { services.Backend with
                                  Turn =
                                      fun header pages sent emit ct ->
                                          if sent.Answering then
                                              Expect.equal sent.Invites (Some(CharacterId "tam")) "the choice"
                                              services.Backend.Turn header pages sent emit ct
                                          else
                                              Task.FromResult(
                                                  Ok(
                                                      Shared.DmAsks(
                                                          "Ask Tam to join the party?",
                                                          Some(CharacterId "tam")
                                                      )
                                                  )
                                              ) }

                          let asking = { services with Backend = backend }

                          let first = Http.request "POST" """{"Input":"Come with us, Tam"}"""
                          let! _ = Program.takeTurn asking "questioned" Http.finish first
                          first.Response.Body.Position <- 0L
                          let stream = (new StreamReader(first.Response.Body)).ReadToEnd()

                          Expect.equal
                              (stream.Trim())
                              "event: Questioned\ndata: {\"Questioned\":{\"question\":\"Ask Tam to join the party?\",\"invites\":\"tam\"}}"
                              "the question, and no failure"

                          let pages () =
                              (Expect.wantOk (Store.load services.Stories "questioned") "loads").Pages.Length

                          Expect.equal (pages ()) Fixture.story.Pages.Length "no page stored"

                          let answer =
                              Http.request "POST" """{"Input":"Come with us, Tam","Answering":true,"Invites":"tam"}"""

                          let! _ = Program.takeTurn asking "questioned" Http.finish answer
                          Expect.equal (List.ofSeq inputs) [ "Come with us, Tam" ] "played once answered"
                          Expect.equal (pages ()) (Fixture.story.Pages.Length + 1) "its page stored"
                      })
          }

          testTask "a turn longer than 2,000 characters is a 400 with its reason, and no turn runs (#153)" {
              do!
                  withStory "long-words" (fun services inputs ->
                      task {
                          let long = Http.request "POST" (Json.serialize {| Input = String('x', 2001) |})
                          let! _ = Program.takeTurn services "long-words" Http.finish long
                          Expect.equal long.Response.StatusCode 400 "too long"
                          long.Response.Body.Position <- 0L
                          let reply = (new StreamReader(long.Response.Body)).ReadToEnd()
                          Expect.stringContains reply "2000 characters" "says how long words may be"
                          Expect.isEmpty inputs "no turn was written"
                          let story = Expect.wantOk (Store.load services.Stories "long-words") "loads"
                          Expect.equal story.Pages.Length Fixture.story.Pages.Length "no page added"

                          // Padding is trimmed first: 2,000 characters of words is still a turn.
                          let longest =
                              Http.request "POST" (Json.serialize {| Input = "  " + String('x', 2000) + "  " |})

                          let! _ = Program.takeTurn services "long-words" Http.finish longest
                          Expect.equal longest.Response.StatusCode 200 "at the limit"
                      })
          }

          testTask "a turn is refused once the whole party is dead; tear-out and fork still work (#126)" {
              do!
                  withPages "ended" buried (fun services inputs ->
                      task {
                          Expect.isTrue (World.partyDead (Evolve.ofPages buried)) "the whole party is dead"

                          let ended = StoryView.ofStory { Fixture.story with Pages = buried }
                          Expect.isTrue ended.Ended "the book says so"
                          Expect.isFalse (StoryView.ofStory Fixture.story).Ended "a living party's book goes on"

                          let turn = Http.request "POST" """{"Input":"Mira looks around"}"""
                          let! _ = Program.takeTurn services "ended" Http.finish turn
                          Expect.equal turn.Response.StatusCode 409 "refused"
                          turn.Response.Body.Position <- 0L
                          let reply = (new StreamReader(turn.Response.Body)).ReadToEnd()
                          Expect.stringContains reply "the tale has ended" "with a clear message"
                          Expect.isEmpty inputs "no turn was written, no model call"
                          let stored = Expect.wantOk (Store.load services.Stories "ended") "loads"
                          Expect.equal stored.Pages.Length buried.Length "no page added"

                          let fork = Http.request "POST" $"""{{"Page":{buried.Length - 2}}}"""
                          let! _ = Program.fork services "ended" Http.finish fork
                          Expect.equal fork.Response.StatusCode 201 "fork"

                          let tearOut = Http.request "POST" ""
                          let! _ = Program.undo services "ended" Http.finish tearOut
                          Expect.equal tearOut.Response.StatusCode 200 "tear-out"
                          let torn = Expect.wantOk (Store.load services.Stories "ended") "loads"
                          Expect.isFalse (World.partyDead torn.World) "the party lives again"

                          let again = Http.request "POST" """{"Input":"Mira looks around"}"""
                          let! _ = Program.takeTurn services "ended" Http.finish again
                          Expect.equal again.Response.StatusCode 200 "play goes on"
                      })
          }

          testTask "a tab behind the story neither writes nor tears out a page (#324)" {
              do!
                  withStory "stale-tab" (fun services inputs ->
                      task {
                          let last = List.last Fixture.story.Pages
                          let earlier = Fixture.story.Pages[last.Number - 1]

                          let stored () =
                              (Expect.wantOk (Store.load services.Stories "stale-tab") "loads").Pages.Length

                          let sent (number: int) (narration: string) =
                              Json.serialize
                                  {| Input = "look around"
                                     LastPage =
                                      {| Number = number
                                         Narration = narration |} |}

                          for behind in
                              [ sent earlier.Number earlier.Narration
                                // The last page torn out and written again in another tab: the same number, other words.
                                sent last.Number "Another telling of the page." ] do
                              let turn = Http.request "POST" behind
                              let! _ = Program.takeTurn services "stale-tab" Http.finish turn
                              Expect.equal turn.Response.StatusCode 409 "the turn is refused"
                              let tearOut = Http.request "POST" behind
                              let! _ = Program.undo services "stale-tab" Http.finish tearOut
                              Expect.equal tearOut.Response.StatusCode 409 "the tear-out is refused"

                          Expect.isEmpty inputs "no turn ran"
                          Expect.equal (stored ()) Fixture.story.Pages.Length "every page is still there"

                          let upToDate = Http.request "POST" (sent last.Number last.Narration)
                          let! _ = Program.undo services "stale-tab" Http.finish upToDate
                          Expect.equal upToDate.Response.StatusCode 200 "a tab that shows the last page tears it out"
                          Expect.equal (stored ()) (Fixture.story.Pages.Length - 1) "one page fewer"
                          let turn = Http.request "POST" (sent earlier.Number earlier.Narration)
                          let! _ = Program.takeTurn services "stale-tab" Http.finish turn
                          Expect.equal turn.Response.StatusCode 200 "and then the tab writes the next page"
                          Expect.equal (List.ofSeq inputs) [ "look around" ] "one turn"
                      })
          }

          testTask "a turn or tear-out on a missing story is a 404 and starts no scribe" {
              do!
                  withStory "present" (fun services inputs ->
                      task {
                          let missing = $"missing-{Guid.NewGuid():N}"

                          let turn = Http.request "POST" """{"Input":"Mira looks around"}"""
                          let! _ = Program.takeTurn services missing Http.finish turn
                          Expect.equal turn.Response.StatusCode 404 "turn"

                          let tearOut = Http.request "POST" ""
                          let! _ = Program.undo services missing Http.finish tearOut
                          Expect.equal tearOut.Response.StatusCode 404 "tear-out"

                          Expect.isFalse (Scribe.isStarted missing) "no scribe for a missing story"
                          Expect.isEmpty inputs "no turn was written"
                      })
          }

          test "/story-files serves pictures and sound only" {
              for file in
                  [ "pages/0.png"
                    "portraits/mira.PNG"
                    "a.jpg"
                    "a.jpeg"
                    "a.webp"
                    "audio/0.wav"
                    "a.ogg"
                    "a.mp3" ] do
                  Expect.isTrue (fst (Program.storyFileTypes.TryGetContentType file)) file

              for file in
                  [ "story.json"
                    "pages.jsonl"
                    "pages.jsonl.tmp"
                    "notes.html"
                    "a.txt"
                    "a.svg"
                    "a.js"
                    "noextension" ] do
                  Expect.isFalse (fst (Program.storyFileTypes.TryGetContentType file)) file
          } ]
