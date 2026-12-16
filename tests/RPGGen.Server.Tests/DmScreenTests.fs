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

let private screens = DmScreen.ofStory false Fixture.story []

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
      Failed = None }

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

                                      return 42
                                  })

                          Expect.equal answer 42 "the work's result"
                          let lines = Store.recordedCalls stories "spans"
                          Expect.equal (lines |> List.map _.Stage) [ "cluecheck"; "rulingcheck" ] "as they stopped"
                          Expect.all lines (fun line -> line.Number = 9) "against the page"
                          let ruling = lines |> List.find (fun line -> line.Stage = "rulingcheck")
                          Expect.equal ruling.Odds (Some "YES 0.20, NO 0.80") "its odds"
                          Expect.equal ruling.Failed (Some "no odds") "its failure"
                          Expect.equal ruling.Trace ruling.Run "one trace"

                          let live = List.ofSeq heard
                          Expect.equal (live |> List.map _.Stage) [ "cluecheck"; "rulingcheck" ] "heard live"
                          Expect.equal live[0].Question None "a spoiler is never sent live"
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
                              Expect.wantOk (Json.deserialize<DmScreen.PageScreen list>(responseText screen)) "reads"

                          let latest = List.last shown
                          Expect.equal latest.Number (number + 1) "the latest page"

                          Expect.equal
                              (latest.Calls |> List.filter (fun call -> call.Stage = "rulingcheck")).Length
                              2
                              "both orders"
                      })
          } ]
