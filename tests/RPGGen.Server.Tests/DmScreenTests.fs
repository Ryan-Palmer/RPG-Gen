/// The DM screen (#212, docs/design/dm-screen.md): events in plain words, the page's dice, ops, rejections, repairs and
/// refusals from the log, each run's spans recorded in calls.jsonl and sent live, and the spoilers kept back.
module RPGGen.Server.Tests.DmScreenTests

open System
open System.IO
open System.Text
open System.Threading.Tasks
open Expecto
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection
open Giraffe
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private screens = (DmScreen.ofStory false Fixture.story []).Pages

let private line (number: int) (run: string) (stage: string) (started: int) : Store.CallLine =
    { Number = number
      Run = run
      Stage = stage
      Started = DateTimeOffset(2026, 12, 16, 12, 0, started, TimeSpan.Zero)
      Seconds = 0.5
      Trace = run
      Span = $"{stage}-{started}"
      Question = Some $"the {stage} question"
      Odds = Some "YES 0.90, NO 0.10"
      Failed = None
      Spoiler = None }

/// A fresh stories folder holding the canned story under `id`, removed after `test`.
let private withStory (id: string) (test: Store.StoriesRoot -> Task<unit>) =
    task {
        let root = Path.Combine(Path.GetTempPath(), $"rpggen-screen-{Guid.NewGuid():N}")
        let stories = Store.StoriesRoot root

        try
            Expect.isOk (Store.create stories { Fixture.story.Header with Id = id }) "created"

            for page in Fixture.story.Pages do
                Expect.isOk (Store.append stories id page) $"page {page.Number}"

            do! test stories
        finally
            if Directory.Exists root then
                Directory.Delete(root, true)
    }

let private requestServices =
    ServiceCollection()
        .AddGiraffe()
        .AddSingleton<Giraffe.Json.ISerializer>(Giraffe.Json.Serializer(Json.options))
        .BuildServiceProvider()

let private finish: HttpFunc = fun ctx -> Task.FromResult(Some ctx)

let private request (method: string) (query: string) (body: string) =
    let context = DefaultHttpContext()
    context.RequestServices <- requestServices
    context.Request.Method <- method
    context.Request.QueryString <- QueryString query
    context.Request.ContentType <- "application/json"
    context.Request.Body <- new MemoryStream(Encoding.UTF8.GetBytes body)
    context.Response.Body <- new MemoryStream()
    context

let private responseText (context: HttpContext) =
    Encoding.UTF8.GetString((context.Response.Body :?> MemoryStream).ToArray())

let private services (stories: Store.StoriesRoot) : Program.Services =
    { Stories = stories
      Characters = Fixture.noCharacters
      Backend = FakeEngine.create "canned" Fixture.story.Pages 0.0
      Pictures = Pictures.none ()
      Voice = Voice.silent () }

[<Tests>]
let words =
    testList
        "dm screen words"
        [ test "every event of the canned story has words, and damage keeps its numbers" {
              let events = screens |> List.collect _.Events
              Expect.isNonEmpty events "events"
              Expect.all events (String.IsNullOrWhiteSpace >> not) "no blank words"

              let world = Evolve.ofPages Fixture.story.Pages
              let who = world.Party.Head
              let name = world.Characters[who].Name

              let words =
                  DmScreen.words world (Damaged(who, 7, Piercing, "a wolf's bite", { Current = 3; Max = 10; Temp = 0 }))

              Expect.equal words $"{name} takes 7 Piercing damage from a wolf's bite: HP 3/10" "numbers kept"
          }

          test "the notebook's change is named, never shown" {
              let notebook, hidden = Fixture.hiddenNotebook "secret-mark"
              let words = DmScreen.words Evolve.empty (NotebookUpdated notebook)
              Expect.equal words "the DM's notebook changes" "named only"
              Expect.isFalse (hidden |> List.exists words.Contains) "no secret in the words"
          } ]

[<Tests>]
let pages =
    testList
        "dm screen pages"
        [ test "rejections, repairs and refused orders come from the log" {
              let page (where: DmScreen.PageScreen -> bool) =
                  screens |> List.tryFind where |> Option.defaultWith (fun () -> failwith "no such page")

              let repaired = page _.Repaired
              Expect.isNonEmpty repaired.FirstOps "the first attempt's ops"
              let rejected = page (fun screen -> not screen.Rejected.IsEmpty || not screen.FirstRejected.IsEmpty)

              Expect.all
                  (rejected.Rejected @ rejected.FirstRejected)
                  (fun rejection -> not rejection.Reasons.IsEmpty)
                  "every rejection has its reasons"

              let refused = page (fun screen -> not screen.Refused.IsEmpty)
              Expect.all refused.Refused (fun text -> text.Contains ": ") "who, then why"
              Expect.equal (screens |> List.map _.Number) (Fixture.story.Pages |> List.map _.Number) "every page"
          }

          test "a page shows its latest run's calls in start order; the plot step's questions only with spoilers" {
              let lines =
                  [ line 3 "old" "interpret" 1
                    line 3 "new" "resolve" 20
                    line 3 "new" "interpret" 10
                    line 3 "new" "cluecheck" 30
                    line 4 "other" "interpret" 40 ]

              let calls = DmScreen.callsOf false lines 3
              Expect.equal (calls |> List.map _.Stage) [ "interpret"; "resolve"; "cluecheck" ] "latest run, by start"
              Expect.equal calls[0].Question (Some "the interpret question") "a question"
              Expect.equal calls[2].Question None "a spoiler's question is kept back"
              Expect.equal calls[2].Odds None "and its odds"
              let withSpoilers = DmScreen.callsOf true lines 3
              Expect.equal withSpoilers[2].Odds (Some "YES 0.90, NO 0.10") "shown with spoilers"

              Expect.equal
                  calls[0].Trace
                  "http://127.0.0.1:18888/traces/detail/new?spanId=interpret-10"
                  "the dashboard's span"

              Expect.isEmpty (DmScreen.callsOf false lines 9) "no calls, none shown"
          }

          test "that a companion question was asked is a spoiler: no call and no timing of it (#224)" {
              let lines =
                  [ line 3 "new" "interpret" 10; line 3 "new" "companioncheck" 20; line 3 "new" "companionclass" 30 ]

              let page =
                  { Fixture.story.Pages.Head with
                      Timings =
                          Map [ "resolve", 2.0; "companioncheck", 0.4; "companionasked", 1.0; "companionheld", 0.0 ] }

              let shown spoilers =
                  let screen = DmScreen.ofPage spoilers Evolve.empty page (DmScreen.callsOf spoilers lines 3)
                  screen.Calls |> List.map _.Stage, screen.Timings |> Map.keys |> List.ofSeq

              let tam = CharacterId "old-tam"
              let turn, fact = SetAttitude(tam, Hostile), SetFact("tide", "out")

              let refusing =
                  { page with
                      Requested = [ fact; turn; LeaveParty(tam, Friendly) ]
                      Rejected =
                          [ { Op = turn
                              Errors = [ CompanionCheck.stayed ] }
                            { Op = LeaveParty(tam, Friendly)
                              Errors = [ "nobody else could act" ] } ] }

              let hidden = DmScreen.ofPage false Evolve.empty refusing []
              Expect.equal (hidden.Ops.Length, hidden.Rejected) (1, []) "nor a refusal that says so, nor its op"
              let all = DmScreen.ofPage true Evolve.empty refusing []
              Expect.equal (all.Ops.Length, all.Rejected.Length) (3, 2) "with spoilers, both"

              Expect.equal (shown false) ([ "interpret" ], [ "resolve" ]) "left out whole"
              let calls, timings = shown true
              Expect.equal (calls.Length, timings.Length) (3, 4) "with spoilers, all of it"
          } ]

/// The listener is process-wide: these run one at a time.
[<Tests>]
let recording =
    testSequenced
    <| testList
        "dm screen recording"
        [ testTask "a run's spans are recorded against its page and sent to its watcher; others are not" {
              do!
                  withStory "spans" (fun stories ->
                      task {
                          use _listening = DmScreen.listen stories ignore
                          let heard = Collections.Concurrent.ConcurrentQueue<DmScreen.Call>()

                          // Outside any run: not recorded.
                          do
                              use _ = Telemetry.span "interpret"
                              ()

                          let! answer =
                              DmScreen.underPage "spans" 9 (Some heard.Enqueue) (fun () ->
                                  task {
                                      use question = Telemetry.span "rulingcheck"
                                      question.Tag("rpggen.question", "Does it drink? YES or NO")
                                      question.Tag("rpggen.odds", "YES 0.20, NO 0.80")
                                      question.Fail "no odds"

                                      do
                                          use clue = Telemetry.span "cluecheck"
                                          clue.Tag("rpggen.question", "Did they find the lamp oil receipt?")

                                      do
                                          use _ = Telemetry.span "companioncheck"
                                          ()

                                      return 42
                                  })

                          Expect.equal answer 42 "the work's result"
                          let lines = Store.recordedCalls stories "spans"

                          Expect.equal
                              (lines |> List.map _.Stage)
                              [ "cluecheck"; "companioncheck"; "rulingcheck" ]
                              "as they stopped"

                          Expect.all lines (fun line -> line.Number = 9) "against the page"
                          let ruling = lines |> List.find (fun line -> line.Stage = "rulingcheck")
                          Expect.equal ruling.Odds (Some "YES 0.20, NO 0.80") "its odds"
                          Expect.equal ruling.Failed (Some "no odds") "its failure"
                          Expect.equal ruling.Trace ruling.Run "one trace"

                          let live = List.ofSeq heard

                          Expect.equal
                              (live |> List.map _.Stage)
                              [ "cluecheck"; "rulingcheck" ]
                              "heard live, but for the companion question (#224)"

                          Expect.equal live[0].Question None "a spoiler is never sent live"
                      })
          }

          testTask
              "calls reach calls.jsonl in the order the spans stopped, off the span's thread, and disposing loses none" {
              do!
                  withStory "ordered" (fun stories ->
                      task {
                          let listening = DmScreen.listen stories ignore

                          // underPage does not wait here: the run ends inside the listener's lifetime, then dispose drains.
                          let! _ =
                              DmScreen.underPage "ordered" 3 None (fun () ->
                                  task {
                                      for number in 1..200 do
                                          use span = Telemetry.span $"step{number}"
                                          ()

                                      return 0
                                  })

                          listening.Dispose()
                          let stages = Store.recordedCalls stories "ordered" |> List.map _.Stage
                          Expect.equal stages [ for number in 1..200 -> $"step{number}" ] "all, in order"
                      })
          }

          testTask "a throwing log and a failing write never hang a turn, and a throwing turn's lines are on disk" {
              do!
                  withStory "hardy" (fun stories ->
                      task {
                          // Lines for a story that does not exist fail in appendCall; the log throws about it.
                          use _listening = DmScreen.listen stories (fun _ -> failwith "log is broken")

                          let! answer =
                              DmScreen.underPage "no-such-story" 1 None (fun () ->
                                  task {
                                      use _ = Telemetry.span "lost"
                                      return 7
                                  })

                          Expect.equal answer 7 "the turn returns"

                          let! thrown =
                              DmScreen.underPage "hardy" 2 None (fun () ->
                                  task {
                                      do
                                          use _ = Telemetry.span "before-failure"
                                          ()

                                      failwith "the turn failed"
                                      return 0
                                  })
                              |> Task.map Ok
                              |> fun work ->
                                  task {
                                      try
                                          return! work
                                      with error ->
                                          return Error error.Message
                                  }

                          Expect.equal thrown (Error "the turn failed") "the failure goes on"

                          Expect.equal
                              (Store.recordedCalls stories "hardy" |> List.map _.Stage)
                              [ "before-failure" ]
                              "its lines are on disk"
                      })
          }

          testTask "two listeners at once each record the run, and disposing one leaves the other's turns whole" {
              do!
                  withStory "pair" (fun stories ->
                      task {
                          let first = DmScreen.listen stories ignore
                          use _second = DmScreen.listen stories ignore

                          let! _ =
                              DmScreen.underPage "pair" 1 None (fun () ->
                                  task {
                                      use _ = Telemetry.span "one"
                                      return 0
                                  })

                          first.Dispose()

                          let! _ =
                              DmScreen.underPage "pair" 2 None (fun () ->
                                  task {
                                      use _ = Telemetry.span "two"
                                      return 0
                                  })

                          let stages = Store.recordedCalls stories "pair" |> List.map _.Stage
                          Expect.contains stages "one" "recorded"
                          Expect.contains stages "two" "recorded after the other listener went"
                      })
          }

          testTask "the person asked (#263): their question holds the DM's secrets, so it is a spoiler" {
              do!
                  withStory "asked" (fun stories ->
                      task {
                          use _listening = DmScreen.listen stories ignore

                          let offline =
                              { new Net.Http.HttpMessageHandler() with
                                  member _.SendAsync(_, _) =
                                      Task.FromResult(new Net.Http.HttpResponseMessage(Net.HttpStatusCode.NotFound)) }

                          let engine = Shared.create (new Net.Http.HttpClient(offline)) Llm.defaults
                          let asker = AskPerson.asker engine

                          let! _ =
                              DmScreen.underPage "asked" 9 None (fun () ->
                                  asker.Answer
                                      "rule"
                                      "What you want: to hide the murder"
                                      Threading.CancellationToken.None)

                          let lines = Store.recordedCalls stories "asked"
                          let recorded = lines |> List.find (fun line -> line.Stage = "personcheck")
                          Expect.equal recorded.Spoiler (Some true) "recorded as a spoiler"

                          let shown spoilers =
                              DmScreen.callsOf spoilers lines 9 |> List.find (fun call -> call.Stage = "personcheck")

                          Expect.isNone (shown false).Question "kept back"
                          Expect.isSome (shown true).Question "shown behind the toggle"
                      })
          }

          testTask "every call under the DM's plans is a spoiler, whatever its stage, and so is its failure (#238)" {
              do!
                  withStory "plans" (fun stories ->
                      task {
                          use _listening = DmScreen.listen stories ignore
                          let heard = Collections.Concurrent.ConcurrentQueue<DmScreen.Call>()

                          let! _ =
                              DmScreen.underPage "plans" 9 (Some heard.Enqueue) (fun () ->
                                  task {
                                      use _plans = Telemetry.spoilerSpan "plotstep"
                                      // A question no list names yet: blanked by where it runs.
                                      use question = Telemetry.span "newcheck-238"
                                      question.Tag("rpggen.question", "Is the customs official corrupt?")
                                      question.Tag("rpggen.odds", "YES 0.90, NO 0.10")
                                      question.Fail "the customs official was not found"
                                      return 0
                                  })

                          let lines = Store.recordedCalls stories "plans"
                          let asked = lines |> List.find (fun line -> line.Stage = "newcheck-238")
                          Expect.equal asked.Spoiler (Some true) "recorded as a spoiler"

                          for shown in (heard |> List.ofSeq) @ DmScreen.callsOf false lines 9 do
                              Expect.equal shown.Question None $"{shown.Stage}: no question"
                              Expect.equal shown.Odds None $"{shown.Stage}: no odds"

                              Expect.isFalse
                                  (shown.Failed |> Option.exists _.Contains("customs"))
                                  $"{shown.Stage}: no failure words"

                          let withSpoilers =
                              DmScreen.callsOf true lines 9 |> List.find (fun call -> call.Stage = "newcheck-238")

                          Expect.equal
                              withSpoilers.Question
                              (Some "Is the customs official corrupt?")
                              "behind the toggle"

                          // Lines recorded before #238 carry no mark: the arc's questions are blanked by name.
                          for stage in [ "beatcheck"; "arccheck"; "safecheck" ] do
                              Expect.equal (DmScreen.call false (line 1 "old" stage 0)).Question None stage
                      })
          }

          testTask "a watched turn streams its calls and its page as Screen events; an unwatched one does not" {
              do!
                  withStory "watched" (fun stories ->
                      task {
                          use _listening = DmScreen.listen stories ignore
                          let services = services stories

                          let watched = request "POST" "?screen=1" """{"Input":"We look around."}"""
                          let! _ = Program.takeTurn services "watched" finish watched
                          let text = responseText watched

                          Expect.stringContains
                              text
                              "event: Screen\ndata: {\"Called\":{\"Stage\":\"interpret\""
                              "a call"

                          Expect.stringContains text "\"Odds\":\"NO 0.88, YES 0.12\"" "the other order's odds"
                          Expect.stringContains text "event: Screen\ndata: {\"PageShown\":" "the page"

                          let plain = request "POST" "" """{"Input":"We look around again."}"""
                          let! _ = Program.takeTurn services "watched" finish plain
                          Expect.isFalse ((responseText plain).Contains "event: Screen") "nothing for the screen"

                          // Both runs were recorded, each against its own page.
                          let number = Fixture.story.Pages.Length

                          let calls =
                              Store.recordedCalls stories "watched"
                              |> List.groupBy _.Number
                              |> List.map (fun (page, lines) ->
                                  page, lines |> List.map _.Stage |> List.distinct |> List.sort)

                          Expect.equal (calls |> List.map fst) [ number; number + 1 ] "two pages' calls"

                          Expect.containsAll
                              (snd calls[0])
                              [ "interpret"; "rulingcheck"; "mechanics"; "resolve"; "narrate"; "turn" ]
                              "the fake engine's stages"

                          // The screen route reads them back with the page.
                          let screen = request "GET" "" ""
                          let! _ = Program.screen services "watched" finish screen
                          Expect.equal screen.Response.StatusCode 200 "served"

                          let shown =
                              Expect.wantOk (Json.deserialize<DmScreen.StoryScreen>(responseText screen)) "reads"

                          let latest = List.last shown.Pages
                          Expect.equal latest.Number (number + 1) "the latest page"

                          Expect.equal
                              (latest.Calls |> List.filter (fun call -> call.Stage = "rulingcheck")).Length
                              2
                              "both orders"
                      })
          } ]

[<Tests>]
let spoilers =
    testList
        "dm screen spoilers"
        [ testTask "the notebook and the plot step's questions reach the screen only when asked for" {
              do!
                  withStory "spoilers" (fun stories ->
                      task {
                          let mark = "spoiler-mark-212"
                          let notebook, _ = Fixture.hiddenNotebook mark
                          let last = Fixture.story.Pages.Length - 1
                          Expect.isOk (Store.appendNotebook stories "spoilers" last notebook) "a notebook"

                          for stage in DmScreen.spoilerStages do
                              let plotted =
                                  { line last "run" stage 5 with
                                      Question = Some $"{mark} question"
                                      Odds = Some $"{mark} odds" }

                              Expect.isOk (Store.appendCall stories "spoilers" plotted) stage

                          let services = services stories

                          let read (query: string) =
                              task {
                                  let context = request "GET" query ""
                                  let! _ = Program.screen services "spoilers" finish context
                                  return responseText context
                              }

                          let! hidden = read ""
                          Expect.isFalse (hidden.Contains mark) "nothing of the notebook without asking"
                          Expect.stringContains hidden "\"Stage\":\"cluecheck\"" "the plot step's calls are listed"
                          let! asked = read "?notebook=1"
                          Expect.stringContains asked $"{mark} question" "their questions when asked"

                          let notebooks = request "GET" "" ""
                          let! _ = Program.screenNotebook services "spoilers" finish notebooks

                          Expect.stringContains
                              (responseText notebooks)
                              $"{mark}-truth"
                              "the notebook on its own route"

                          // The players' view never carries the calls.
                          let view = request "GET" "" ""
                          let! _ = Program.getStory services "spoilers" finish view
                          Expect.isFalse ((responseText view).Contains mark) "not in the story view"
                      })
          }

          testTask "the story arc reaches the screen only on its own route" {
              do!
                  withStory "arc" (fun stories ->
                      task {
                          use _listening = DmScreen.listen stories ignore
                          let services = services stories
                          let mark = "Fake arc:"

                          let readArc () =
                              task {
                                  let context = request "GET" "" ""
                                  let! _ = Program.screenArc services "arc" finish context
                                  return responseText context
                              }

                          let! none = readArc ()
                          Expect.equal none "{}" "a story with no arc"

                          let turn = request "POST" "?screen=1" """{"Input":"We ask about the prophecy."}"""
                          let! _ = Program.takeTurn services "arc" finish turn
                          let streamed = responseText turn
                          Expect.stringContains streamed "\"PageShown\"" "the page was shown"
                          Expect.stringContains streamed "arc changes" "its arc events in the neutral words"
                          Expect.isFalse (streamed.Contains mark) "nothing of the arc on the turn's stream"

                          for query in [ ""; "?notebook=1" ] do
                              let context = request "GET" query ""
                              let! _ = Program.screen services "arc" finish context
                              Expect.isFalse ((responseText context).Contains mark) $"nor on the screen{query}"

                          let view = request "GET" "" ""
                          let! _ = Program.getStory services "arc" finish view
                          Expect.isFalse ((responseText view).Contains mark) "nor in the story view"

                          let! asked = readArc ()
                          Expect.stringContains asked mark "the mark as the raw reply writes it"

                          let arc =
                              Expect.wantSome
                                  (Expect.wantOk (Json.deserialize<{| Arc: DmScreen.ArcScreen option |}> asked) "reads")
                                      .Arc
                                  "an arc"

                          Expect.stringContains arc.Ending mark "the ending question"
                          Expect.equal arc.Act (Some 1) "where the story is"
                          Expect.isTrue arc.Safe "the party's place was judged safe"
                          Expect.equal (arc.Acts |> List.map _.State) [ "in play"; "to come" ] "acts"
                          Expect.equal (arc.Acts |> List.map _.Sketch) [ false; true ] "the second is a sketch"

                          Expect.equal
                              (arc.Acts.Head.Beats |> List.map (fun beat -> beat.State, beat.Aim))
                              [ "reached", false; "open", true; "not reached", false; "not reached", false ]
                              "beats, and the one it leans toward"

                          Expect.equal
                              (arc.Cast |> List.map (fun cast -> cast.Kind, cast.Wants.IsSome, cast.Bound.IsSome))
                              [ "person", true, false; "place", false, true; "place", false, true ]
                              "the cast"

                          // The last is the believed place, which the players' journal names (#337).
                          Expect.all
                              (List.truncate 2 arc.Cast)
                              (fun cast -> cast.Name.StartsWith(mark, StringComparison.Ordinal))
                              "names marked"

                          Expect.equal arc.Acts.Head.Front.Owner (Some $"{mark} Old Keeper") "the owner by name"
                      })
          }

          testTask "an arc recorded by the plot step (Arced) stays behind its route" {
              do!
                  withStory "arc-recorded" (fun stories ->
                      task {
                          let mark = "Fake arc:"
                          let last = Fixture.story.Pages.Length - 1
                          let here = (Evolve.ofPages Fixture.story.Pages).PartyLocation
                          let drafted = FakeEngine.arc last here

                          // As Plots.recorder writes it: the arc's events and the notebook on one notebook.jsonl line.
                          Expect.isOk
                              (Store.appendPlot
                                  stories
                                  "arc-recorded"
                                  last
                                  Evolve.empty.Notebook
                                  [ ArcDrafted drafted; BeatGone(BeatKey "a3", last) ])
                              "the plot step's line"

                          let stored = Expect.wantOk (Store.load stories "arc-recorded") "loads"
                          Expect.isSome (List.last stored.Pages).Arced "merged onto the page as Arced"
                          Expect.isSome (List.last stored.Pages).Plotted "and its notebook"

                          let services = services stories

                          for query in [ ""; "?notebook=1" ] do
                              let context = request "GET" query ""
                              let! _ = Program.screen services "arc-recorded" finish context
                              Expect.isFalse ((responseText context).Contains mark) $"not on the screen{query}"

                          let view = request "GET" "" ""
                          let! _ = Program.getStory services "arc-recorded" finish view
                          Expect.isFalse ((responseText view).Contains mark) "nor in the story view"

                          let asked = request "GET" "" ""
                          let! _ = Program.screenArc services "arc-recorded" finish asked
                          Expect.stringContains (responseText asked) $"{mark} will the light burn again?" "the arc"
                          Expect.stringContains (responseText asked) "\"State\":\"lost\"" "with the later step"
                      })
          }

          test "a lost beat, a front's clock and a closed book show on the arc" {
              let drafted = FakeEngine.arc 3 (LocationId "cliff-foot")
              let front = drafted.Acts.Head.Front

              let clock =
                  { Name = front.Name
                    Owner = None
                    Steps = front.Steps
                    Filled = 1
                    Every = 4
                    Waited = 0
                    Stopped = false }

              let world =
                  Evolve.fold
                      Evolve.empty
                      [ ArcDrafted drafted
                        BeatGone(BeatKey "a3", 4)
                        BookClosed 5
                        NotebookUpdated
                            { Evolve.empty.Notebook with
                                Clocks = [ clock ] } ]

              let arc = Expect.wantSome (DmScreen.arc world) "an arc"
              Expect.equal arc.Closed (Some 5) "closed"
              Expect.equal arc.Acts.Head.Front.Filled (Some 1) "the front's step"
              Expect.equal (arc.Acts.Head.Beats[2].State, arc.Acts.Head.Beats[2].Page) ("lost", Some 4) "lost"
          }

          test
              "what the party believes is shown the same whether it is right or wrong, and the truth only on the DM screen (#337)" {
              let last = Fixture.story.Pages.Length

              let storyWith soundness truth lead : Store.Story =
                  let formed =
                      FakeEngine.belief last
                      |> List.map (fun event ->
                          match event with
                          | BeliefFormed(plan, first, cast) ->
                              BeliefFormed(
                                  { plan with
                                      Soundness = soundness
                                      Truth = truth
                                      Lead = lead },
                                  first,
                                  cast
                              )
                          | other -> other)

                  let page =
                      { List.last Fixture.story.Pages with
                          Number = last
                          Events = ArcDrafted(FakeEngine.arc last Fixture.story.World.PartyLocation) :: formed }

                  { Fixture.story with
                      Pages = Fixture.story.Pages @ [ page ] }

              let sent (story: Store.Story) =
                  System.Text.Json.JsonSerializer.Serialize(StoryView.ofStory story, Json.options)

              let mistaken = storyWith Mistaken "find the hidden-truth" (Some "a hidden-lead")
              let view = StoryView.ofStory mistaken

              Expect.equal
                  view.Beliefs.Head.Words
                  "We think we must get the lamp oil back from the ferrymen, at The Ferry House."
                  "the journal"

              let ferry = view.Map.Places |> List.find (fun place -> place.Name = "The Ferry House")
              Expect.equal (ferry.State, ferry.Chalk, ferry.Description) ("heard", Some "believed", "") "the map"

              Expect.equal
                  (sent mistaken)
                  (sent (storyWith Sound "get the lamp oil back from the ferrymen" None))
                  "the same either way"

              Expect.isFalse ((sent mistaken).Contains "hidden-") "nothing of the plan"
              let screen = (DmScreen.arc mistaken.World).Value.Acts.Head.Belief.Value
              Expect.equal (screen.Roll, screen.Lead) ("mistaken", Some "a hidden-lead") "the DM's side"
              Expect.equal screen.Believed.Length 1 "one belief"
          }

          test "a run that wrote no page is shown after the pages, until a later run writes it" {
              let next = Fixture.story.Pages.Length
              let failed = [ line next "failed" "interpret" 1; line next "failed" "resolve" 2 ]
              let screen = DmScreen.ofStory false Fixture.story failed
              let unwritten = Expect.wantSome screen.Unwritten "the failed run"
              Expect.equal unwritten.Number next "after the last page"
              Expect.equal (unwritten.Calls |> List.map _.Stage) [ "interpret"; "resolve" ] "its calls"
              Expect.isNone (DmScreen.ofStory false Fixture.story []).Unwritten "none without one"
          } ]

/// The real pipeline's spans (the compass cassette, no GPU): stage names and a side question's odds in each order.
[<Tests>]
let replayed =
    testSequenced
    <| testList
        "dm screen replayed"
        [ testTask "the real pipeline's spans are recorded with their questions and odds" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-screen-{Guid.NewGuid():N}")
              let stories = Store.StoriesRoot root

              let header: StoryHeader =
                  { LogVersion = Store.currentLogVersion
                    Id = "replay"
                    Title = "replay"
                    Seed = 42UL
                    Created = DateTimeOffset.UnixEpoch
                    Parent = None
                    Style = None
                    Difficulty = None
                    Follows = None }

              try
                  do!
                      task {
                          Expect.isOk (Store.create stories header) "created"
                          use _listening = DmScreen.listen stories ignore

                          let cassette =
                              Path.Combine(Program.repoRoot, "tests", "RPGGen.Engine.Tests", "cassettes", "compass")

                          use http = Cassette.httpClient (Cassette.Replay cassette)
                          let engine = Shared.create http Llm.defaults
                          let ct = Threading.CancellationToken.None

                          let! opening =
                              DmScreen.underPage "replay" 0 None (fun () ->
                                  Pipeline.opening engine Samples.compass ignore ct)

                          let first = Expect.wantOk opening "the opening replays"

                          let! turn =
                              DmScreen.underPage "replay" 1 None (fun () ->
                                  Pipeline.turn engine header [ first ] Samples.smokeScript.Head ignore ct)

                          Expect.isOk turn "the turn replays"
                          let lines = Store.recordedCalls stories "replay"
                          let stages = lines |> List.filter (fun line -> line.Number = 1) |> List.map _.Stage

                          Expect.containsAll stages [ "turn"; "interpret"; "resolve"; "narrate" ] "the stages"
                          Expect.contains (lines |> List.map _.Stage) "opening" "the opening's"

                          // The yes/no side questions the recorded turn asked (which ones depends on the recording:
                          // the cast question only when someone outside the party is present).
                          let asked =
                              lines
                              |> List.filter (fun line ->
                                  line.Number = 1
                                  && List.contains line.Stage [ "castcheck"; "magiccheck"; "movecheck" ])

                          Expect.isGreaterThanOrEqual asked.Length 2 "a side question in both orders"

                          Expect.all
                              asked
                              (fun line -> line.Question.IsSome && line.Odds.IsSome)
                              "each with its question and odds"
                      }

              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          } ]
