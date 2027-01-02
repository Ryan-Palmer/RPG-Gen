/// Pictures on new pages: the page is stored and shown first (PageReady), then its picture is drawn, recorded in
/// pictures.jsonl and shown (PictureReady); a picture that cannot be made never costs the page, and nothing waiting
/// on `settled` runs beside a picture.
module RPGGen.Server.Tests.PicturesTests

open System
open System.Collections.Concurrent
open System.IO
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private before = Fixture.story.Pages |> List.take 1

/// A handler that fails every request: no test here reaches ComfyUI (#260).
type private Offline() =
    inherit Net.Http.HttpMessageHandler()

    override _.SendAsync(request, _) =
        raise (Net.Http.HttpRequestException $"no live calls in tests: {request.RequestUri}")

let private written =
    { (List.item 1 Fixture.story.Pages) with
        Image = None
        ImagePrompt = None }

/// `page` as it is stored after `before`: with where its new places stand on the map (#340).
let private mapped before (page: Page) =
    { page with
        Events = page.Events @ (Chart.drawn (before @ [ page ]) |> Option.toList) }

let private asStored = mapped before written

/// A page writer that streams a stage and then the page (or fails), as the real pipeline does.
let private writer (outcome: Result<Page, string>) (emit: Backend.Emit) (_: CancellationToken) =
    emit (Shared.Stage "narrating")
    outcome |> Result.iter (fun page -> emit (Shared.PageReady page))
    Task.FromResult outcome

let private drawing: Illustrate.Illustration =
    { Image = "pages/1.png"
      Prompt = "A wide shot."
      Seed = 7UL
      Cast = []
      Portraits = [ "portraits/mira.png" ]
      Timings = Map [ "page", 15.0; "free", 1.5; "portrait-mira", 11.0 ]
      WordsOnCpu = None
      GpuBefore = 16000
      Freed = Ok 16500 }

/// A fresh stories folder holding the fixture's story up to `pages`, removed after `test`.
let private withStory (pages: Page list) (test: Store.StoriesRoot -> StoryHeader -> Task<'result>) : Task<'result> =
    task {
        use folder = new Fixture.Stories()
        let stories = folder.Root

        let header =
            { Fixture.story.Header with
                Id = "pictured" }

        Fixture.store stories header pages

        return! test stories header
    }

type private Outcome =
    {
        Result: Result<Page, string>
        Events: Shared.TurnEvent list
        Asked: (Store.Story * int) list
        Logged: string list
        /// The story as a reload sees it afterwards.
        Loaded: Store.Story
    }

/// Run one turn after `before` through pageThenPicture.
let private turn (illustrator: Pictures.Illustrator) (outcome: Result<Page, string>) : Task<Outcome> =
    withStory before (fun stories header ->
        task {
            let events = ConcurrentQueue<Shared.TurnEvent>()
            let asked = ConcurrentQueue<Store.Story * int>()
            let logged = ConcurrentQueue<string>()

            let watched: Pictures.Illustrator =
                fun story number ct ->
                    asked.Enqueue(story, number)
                    illustrator story number ct

            let engraver = Pictures.engraver watched (RPGGen.Engine.Log.text >> logged.Enqueue)

            let! written =
                Pictures.pageThenPicture
                    engraver
                    stories
                    header
                    before
                    (writer outcome)
                    ignore
                    events.Enqueue
                    CancellationToken.None

            return
                { Result = written
                  Events = List.ofSeq events
                  Asked = List.ofSeq asked
                  Logged = List.ofSeq logged
                  Loaded = Expect.wantOk (Store.load stories header.Id) "loads" }
        })

/// The events' shapes: the stage names, and the page and picture events by name.
let private shapes (events: Shared.TurnEvent list) =
    events
    |> List.choose (function
        | Shared.Stage name -> Some name
        | Shared.PageReady _ -> Some "PageReady"
        | Shared.PictureReady _ -> Some "PictureReady"
        | Shared.Failed _ -> Some "Failed"
        | _ -> None)

let private ready (events: Shared.TurnEvent list) =
    events
    |> List.choose (function
        | Shared.PageReady page -> Some page
        | _ -> None)

let private pictures (events: Shared.TurnEvent list) =
    events
    |> List.choose (function
        | Shared.PictureReady picture -> Some picture
        | _ -> None)

let private succeeds: Pictures.Illustrator = fun _ _ _ -> Task.FromResult(Ok drawing)

[<Tests>]
let tests =
    testList
        "pictures"
        [ testTask "the page is shown first, without waiting for its picture; the picture follows" {
              let! outcome = turn succeeds (Ok written)
              let page = Expect.wantOk outcome.Result "the page"
              Expect.equal page asStored "the page as written: no picture yet"

              Expect.equal
                  (shapes outcome.Events)
                  [ "narrating"; "PageReady"; "illustrating"; "PictureReady" ]
                  "page, then picture"

              Expect.equal (ready outcome.Events) [ asStored ] "one PageReady, the page alone"

              Expect.equal
                  (pictures outcome.Events)
                  [ { Number = written.Number
                      Image = "pages/1.png"
                      ImagePrompt = "A wide shot."
                      Timings = Map [ "picture", 15.0; "picture-free", 1.5; "portrait-mira", 11.0 ] } ]
                  "one PictureReady: number, path, prompt and timings"

              Expect.isEmpty outcome.Logged "nothing to report"

              match outcome.Asked with
              | [ (story: Store.Story), number ] ->
                  Expect.equal number written.Number "the new page's number"
                  Expect.equal story.Pages (before @ [ asStored ]) "the story so far with the new page last"
              | other -> failtest $"the illustrator should be asked once, was asked {other.Length} times"
          }

          testTask "a ComfyUI that listens and never answers is given up in seconds, not minutes (cold start)" {
              let listener = new Net.Sockets.TcpListener(Net.IPAddress.Loopback, 0)
              listener.Start()

              try
                  let port = (listener.LocalEndpoint :?> Net.IPEndPoint).Port

                  let! drawn =
                      withStory before (fun stories header ->
                          task {
                              let page, _, portrait, _ =
                                  Pictures.comfy Illustrate.asWritten stories (Uri $"http://127.0.0.1:{port}")

                              let story = Store.load stories header.Id |> Result.defaultWith failwith

                              // A trader's portrait too (#328).
                              let! both =
                                  Task
                                      .WhenAll(
                                          page story 0 CancellationToken.None,
                                          portrait story (CharacterId "mira") CancellationToken.None
                                      )
                                      .WaitAsync(TimeSpan.FromSeconds 45.0)

                              return List.ofArray both
                          })

                  Expect.equal
                      (drawn |> List.map (Result.map ignore))
                      (List.replicate 2 (Error $"ComfyUI at http://127.0.0.1:{port}/ did not answer within 10 s"))
                      "why"
              finally
                  listener.Stop()
          }

          testTask "PageReady comes only once the page is stored" {
              do!
                  withStory before (fun stories header ->
                      task {
                          let storedAtPageReady = ConcurrentQueue<int>()

                          let emit (event: Shared.TurnEvent) =
                              match event with
                              | Shared.PageReady _ ->
                                  storedAtPageReady.Enqueue(
                                      (Expect.wantOk (Store.load stories header.Id) "loads").Pages.Length
                                  )
                              | _ -> ()

                          let engraver = Pictures.engraver succeeds ignore

                          let! _ =
                              Pictures.pageThenPicture
                                  engraver
                                  stories
                                  header
                                  before
                                  (writer (Ok written))
                                  ignore
                                  emit
                                  CancellationToken.None

                          Expect.equal (List.ofSeq storedAtPageReady) [ 2 ] "the new page was on disk"
                      })
          }

          testTask "a reload finds the picture on its page, with its timings beside the page's own" {
              let! outcome = turn succeeds (Ok written)
              let page = outcome.Loaded.Pages |> List.last
              Expect.equal page.Image (Some "pages/1.png") "the picture's path"
              Expect.equal page.ImagePrompt (Some "A wide shot.") "the prompt"

              for stage, seconds in [ "picture", 15.0; "picture-free", 1.5; "portrait-mira", 11.0 ] do
                  Expect.equal (page.Timings.TryFind stage) (Some seconds) stage

              for KeyValue(stage, seconds) in written.Timings do
                  Expect.equal (page.Timings.TryFind stage) (Some seconds) $"the page's own {stage}"
          }

          testTask "a picture that fails leaves the page stored, without one, and says why" {
              let! outcome = turn (fun _ _ _ -> Task.FromResult(Error "ComfyUI is not answering")) (Ok written)
              Expect.equal (Expect.wantOk outcome.Result "the page is still written") asStored "unchanged"

              Expect.equal
                  (shapes outcome.Events)
                  [ "narrating"; "PageReady"; "illustrating"; "undrawn" ]
                  "no PictureReady, no Failed; the page hears that none comes (#479)"

              Expect.equal (outcome.Loaded.Pages |> List.last) asStored "stored without a picture"
              Expect.equal (List.length outcome.Logged) 1 "one line in the log"
              Expect.stringContains (List.head outcome.Logged) "ComfyUI is not answering" "the reason"
          }

          testTask "an illustrator that throws is a failed picture, not a failed page" {
              let! outcome = turn (fun _ _ _ -> raise (InvalidOperationException "boom")) (Ok written)
              Expect.equal (Expect.wantOk outcome.Result "the page") asStored "unchanged"
              Expect.equal outcome.Loaded.Pages.Length 2 "stored"
              Expect.stringContains (List.head outcome.Logged) "boom" "the reason"
          }

          testTask "a failed turn is neither stored nor illustrated" {
              let! outcome = turn succeeds (Error "the model did not answer")
              Expect.equal outcome.Result (Error "the model did not answer") "the turn's own error"
              Expect.isEmpty outcome.Asked "no picture asked for"
              Expect.equal (shapes outcome.Events) [ "narrating" ] "no PageReady, no illustrating"
              Expect.equal outcome.Loaded.Pages before "nothing stored"
          }

          testTask "the opening page is drawn too, as page 0 of a story with no pages before it" {
              do!
                  withStory [] (fun stories header ->
                      task {
                          let asked = ConcurrentQueue<Store.Story * int>()

                          let illustrator: Pictures.Illustrator =
                              fun story number _ ->
                                  asked.Enqueue(story, number)
                                  Task.FromResult(Ok { drawing with Image = "pages/0.png" })

                          let opening = Fixture.story.Pages.Head
                          let engraver = Pictures.engraver illustrator ignore

                          let! result =
                              Pictures.pageThenPicture
                                  engraver
                                  stories
                                  header
                                  []
                                  (writer (Ok opening))
                                  ignore
                                  ignore
                                  CancellationToken.None

                          Expect.equal (Expect.wantOk result "the opening") (mapped [] opening) "shown as written"
                          let loaded = Expect.wantOk (Store.load stories header.Id) "loads"
                          Expect.equal loaded.Pages.Head.Image (Some "pages/0.png") "the plate on reload"

                          Expect.equal
                              (List.ofSeq asked |> List.map (fun (story, number) -> story.Pages, number))
                              [ [ mapped [] opening ], 0 ]
                              "page 0 alone"
                      })
          }

          testTask "a picture made while ComfyUI kept its memory is kept, and the log says so" {
              let kept =
                  { drawing with
                      Freed = Error "ComfyUI did not free its memory: GPU memory still 25000 MiB" }

              let! outcome = turn (fun _ _ _ -> Task.FromResult(Ok kept)) (Ok written)
              Expect.equal (pictures outcome.Events |> List.map _.Image) [ "pages/1.png" ] "the picture is shown"
              Expect.equal (outcome.Loaded.Pages |> List.last).Image (Some "pages/1.png") "and recorded"
              Expect.equal (List.length outcome.Logged) 1 "one line in the log"
              Expect.stringContains (List.head outcome.Logged) "25000 MiB" "the reason"
          }

          testTask "the picture is drawn on the server's time: a reader who goes away does not cancel it" {
              do!
                  withStory before (fun stories header ->
                      task {
                          let reader = new CancellationTokenSource()
                          let given = ConcurrentQueue<CancellationToken>()

                          let illustrator: Pictures.Illustrator =
                              fun _ _ ct ->
                                  given.Enqueue ct
                                  Task.FromResult(Ok drawing)

                          // The reader leaves while the text is being written, before the picture.
                          let leaving _ _ =
                              reader.Cancel()
                              Task.FromResult(Ok written)

                          let engraver = Pictures.engraver illustrator ignore

                          let! _ =
                              Pictures.pageThenPicture
                                  engraver
                                  stories
                                  header
                                  before
                                  leaving
                                  ignore
                                  ignore
                                  reader.Token

                          let loaded = Expect.wantOk (Store.load stories header.Id) "loads"
                          Expect.equal (loaded.Pages |> List.last).Image (Some "pages/1.png") "drawn anyway"

                          match List.ofSeq given with
                          | [ token ] -> Expect.isFalse token.IsCancellationRequested "not the reader's token"
                          | other -> failtest $"asked {other.Length} times"
                      })
          }

          testTask "with no pictures the page is stored and shown, and nothing is drawn" {
              do!
                  withStory before (fun stories header ->
                      task {
                          let events = ConcurrentQueue<Shared.TurnEvent>()

                          let! result =
                              Pictures.pageThenPicture
                                  (Pictures.none ())
                                  stories
                                  header
                                  before
                                  (writer (Ok written))
                                  ignore
                                  events.Enqueue
                                  CancellationToken.None

                          Expect.equal (Expect.wantOk result "the page") asStored "written"

                          Expect.equal
                              (shapes (List.ofSeq events))
                              [ "narrating"; "PageReady" ]
                              "no illustrating stage"

                          Expect.isFalse
                              (File.Exists(Path.Combine(Store.folder stories header.Id, "pictures.jsonl")))
                              "no picture line"
                      })
          }

          testTask "settled waits for a picture being drawn; the turn lets go of the story before it is done" {
              do!
                  withStory before (fun stories header ->
                      task {
                          let started = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
                          let release = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
                          let order = ConcurrentQueue<string>()

                          let slow: Pictures.Illustrator =
                              fun _ _ _ ->
                                  task {
                                      started.SetResult()
                                      do! release.Task
                                      return Ok drawing
                                  }

                          let engraver = Pictures.engraver slow ignore
                          Expect.isTrue (Pictures.settled engraver).IsCompleted "nothing drawn yet: settled at once"

                          let turning =
                              Pictures.pageThenPicture
                                  engraver
                                  stories
                                  header
                                  before
                                  (writer (Ok written))
                                  (fun () -> order.Enqueue "let go")
                                  ignore
                                  CancellationToken.None

                          do! started.Task

                          let waiting =
                              (Pictures.settled engraver).ContinueWith(fun (_: Task) -> order.Enqueue "settled")

                          do! Task.Delay 100

                          Expect.isFalse
                              waiting.IsCompleted
                              "a turn waiting on settled does not start while the picture is drawn"

                          release.SetResult()
                          let! _ = turning
                          do! waiting

                          Expect.equal
                              (List.ofSeq order)
                              [ "let go"; "settled" ]
                              "the pen is given back before the waiting turn goes on"

                          Expect.isTrue (Pictures.settled engraver).IsCompleted "nothing left to wait for"
                      })
          }

          testTask "a page that cannot be stored is not shown, not drawn, and leaves nothing to wait for" {
              let missing = Store.StoriesRoot(Path.Combine(Path.GetTempPath(), $"rpggen-nowhere-{Guid.NewGuid():N}"))
              let asked = ConcurrentQueue<int>()
              let events = ConcurrentQueue<Shared.TurnEvent>()

              let engraver =
                  Pictures.engraver
                      (fun _ number _ ->
                          asked.Enqueue number
                          Task.FromResult(Ok drawing))
                      ignore

              let header =
                  { Fixture.story.Header with
                      Id = "nowhere" }

              let! result =
                  Pictures.pageThenPicture
                      engraver
                      missing
                      header
                      before
                      (writer (Ok written))
                      ignore
                      events.Enqueue
                      CancellationToken.None

              Expect.isError result "not stored"
              Expect.equal (shapes (List.ofSeq events)) [ "narrating" ] "no PageReady"
              Expect.isEmpty asked "no picture"
              Expect.isTrue (Pictures.settled engraver).IsCompleted "nothing registered"
          }

          testTask
              "a drawing whose GPU reading never returns is given up at the deadline, and the lock comes back (#68)" {
              let client = Comfy.client (new Net.Http.HttpClient(new Offline())) Comfy.defaults
              // A hung nvidia-smi: never answers, and does not stop for its token either.
              let hung (_: CancellationToken) = TaskCompletionSource<Result<int, string>>().Task
              let calls = ref 0

              let inner: Pictures.Illustrator =
                  fun story number ct ->
                      if Interlocked.Increment &calls.contents = 1 then
                          Illustrate.page client hung (Store.StoriesRoot(Path.GetTempPath())) story number ct
                      else
                          Task.FromResult(Ok drawing)

              let illustrator = Pictures.oneAtATime inner |> Pictures.withDeadline (TimeSpan.FromMilliseconds 300.0)
              let first = illustrator Fixture.story 1 CancellationToken.None
              let! finished = Task.WhenAny(first, Task.Delay(TimeSpan.FromSeconds 10.0))
              Expect.isTrue (obj.ReferenceEquals(finished, first)) "given up, not hung"
              Expect.stringContains (Expect.wantError first.Result "no picture") "given up" "says why"
              let! second = illustrator Fixture.story 2 CancellationToken.None
              Expect.isOk second "the next picture gets the lock"
          }

          testTask "one picture at a time across the server" {
              let inside = ref 0 // how many drawings are running now
              let seen = ConcurrentQueue<int>() // that count as each drawing starts
              let release = TaskCompletionSource()

              let slow: Pictures.Illustrator =
                  fun _ _ _ ->
                      task {
                          seen.Enqueue(Interlocked.Increment &inside.contents)
                          do! release.Task
                          Interlocked.Decrement &inside.contents |> ignore
                          return Ok drawing
                      }

              let shared = Pictures.oneAtATime slow
              let first = shared Fixture.story 1 CancellationToken.None
              let second = shared Fixture.story 1 CancellationToken.None
              do! Task.Delay 100
              Expect.equal (List.ofSeq seen) [ 1 ] "the second waits for the first"
              release.SetResult()
              let! outcomes = Task.WhenAll [| first; second |]
              Expect.all outcomes Result.isOk "both drawn"
              Expect.equal (List.ofSeq seen) [ 1; 1 ] "never two at once"
          }

          testTask "the fake illustrator writes a real PNG as the page's picture, with a prompt of its own" {
              do!
                  withStory Fixture.story.Pages (fun stories header ->
                      task {
                          let story = Expect.wantOk (Store.load stories header.Id) "loads"
                          let fake = Pictures.fake stories TimeSpan.Zero
                          let! first = fake story 1 CancellationToken.None
                          let! second = fake story 2 CancellationToken.None
                          let first = Expect.wantOk first "drawn"
                          let second = Expect.wantOk second "drawn"
                          Expect.equal first.Image "pages/1.png" "the page's picture path"
                          Expect.notEqual first.Prompt second.Prompt "each page its own prompt (its ?v= version)"
                          let bytes = File.ReadAllBytes(Path.Combine(Store.folder stories header.Id, "pages", "1.png"))
                          Expect.isOk (Illustrate.pngSize bytes) "a PNG"
                          Expect.equal (Pictures.picture 1 first).Timings.["fake"] 1.0 "marked fake"
                      })
          }

          testTask "the cover is drawn once, behind a story's page picture, and turns wait for it (#38)" {
              do!
                  withStory before (fun stories header ->
                      task {
                          let order = ConcurrentQueue<string>()
                          let release = TaskCompletionSource()

                          let illustrator: Pictures.Illustrator =
                              fun _ number _ ->
                                  order.Enqueue $"page {number}"
                                  Task.FromResult(Ok drawing)

                          let fakeCover = Pictures.fakeCover stories TimeSpan.Zero

                          let artist: Pictures.CoverArtist =
                              fun story ct ->
                                  task {
                                      order.Enqueue $"cover of {story.Pages.Length} pages"
                                      do! release.Task
                                      return! fakeCover story ct
                                  }

                          let engraver = Pictures.engraver illustrator ignore |> Pictures.withCovers artist
                          let events = ConcurrentQueue<Shared.TurnEvent>()

                          let first =
                              Pictures.pageThenPicture
                                  engraver
                                  stories
                                  header
                                  before
                                  (writer (Ok written))
                                  ignore
                                  events.Enqueue
                                  CancellationToken.None

                          do! Task.Delay 100

                          Expect.isFalse
                              (Pictures.settled engraver).IsCompleted
                              "a turn waits while the cover is drawn"

                          Expect.equal
                              (shapes (List.ofSeq events))
                              [ "narrating"; "PageReady"; "illustrating"; "PictureReady"; "covering" ]
                              "the picture is shown first, and what is drawn next is told"

                          release.SetResult()
                          let! _ = first
                          do! Pictures.settled engraver
                          Expect.isTrue (Pictures.hasCover stories header.Id) "cover.png written"

                          let bytes =
                              File.ReadAllBytes(Path.Combine(Store.folder stories header.Id, Illustrate.coverPath))

                          Expect.isOk (Illustrate.pngSize bytes) "a PNG"

                          // The next page finds the cover drawn: no second cover.
                          let next = { written with Number = 2 }
                          let story = Expect.wantOk (Store.load stories header.Id) "loads"

                          let! _ =
                              Pictures.pageThenPicture
                                  engraver
                                  stories
                                  header
                                  story.Pages
                                  (writer (Ok next))
                                  ignore
                                  ignore
                                  CancellationToken.None

                          Expect.equal
                              (List.ofSeq order)
                              [ "page 1"; "cover of 2 pages"; "page 2" ]
                              "one cover, after the first picture"
                      })
          }

          testTask "no cover without a page picture, and a failed cover is only logged (#38)" {
              do!
                  withStory before (fun stories header ->
                      task {
                          let covers = ConcurrentQueue<string>()
                          let logged = ConcurrentQueue<string>()

                          let artist: Pictures.CoverArtist =
                              fun story _ ->
                                  covers.Enqueue story.Header.Id
                                  Task.FromResult(Error "ComfyUI is busy")

                          let failing: Pictures.Illustrator =
                              fun _ _ _ -> Task.FromResult(Error "ComfyUI is not answering")

                          let noPicture =
                              Pictures.engraver failing (RPGGen.Engine.Log.text >> logged.Enqueue)
                              |> Pictures.withCovers artist

                          let! page =
                              Pictures.pageThenPicture
                                  noPicture
                                  stories
                                  header
                                  before
                                  (writer (Ok written))
                                  ignore
                                  ignore
                                  CancellationToken.None

                          Expect.isOk page "the page"
                          Expect.isEmpty covers "no cover asked for when the page's picture failed"

                          let pictured =
                              Pictures.engraver succeeds (RPGGen.Engine.Log.text >> logged.Enqueue)
                              |> Pictures.withCovers artist

                          let story = Expect.wantOk (Store.load stories header.Id) "loads"
                          let next = { written with Number = 2 }

                          let! page =
                              Pictures.pageThenPicture
                                  pictured
                                  stories
                                  header
                                  story.Pages
                                  (writer (Ok next))
                                  ignore
                                  ignore
                                  CancellationToken.None

                          Expect.isOk page "the page all the same"
                          Expect.equal (List.ofSeq covers) [ header.Id ] "asked once"
                          Expect.isFalse (Pictures.hasCover stories header.Id) "no cover.png"

                          Expect.exists
                              logged
                              (fun line -> line.Contains "no cover (ComfyUI is busy)")
                              "the reason is logged"
                      })
          }

          testTask
              "a page that missed its picture has it drawn when the reader asks, once, and nothing else is done (#594)" {
              do!
                  withStory (before @ [ written; { written with Number = 2 } ]) (fun stories header ->
                      task {
                          let events, asked, released =
                              ConcurrentQueue(), ConcurrentQueue<int>(), ConcurrentQueue<bool>()

                          let engraver =
                              Pictures.engraver
                                  (fun story number ct ->
                                      asked.Enqueue number
                                      succeeds story number ct)
                                  ignore
                              |> Pictures.withPlotter (fun _ _ -> failtest "no plot step for an old page")

                          let make engraver number missed =
                              Pictures.makeMissed
                                  engraver
                                  stories
                                  (Expect.wantOk (Store.load stories header.Id) "loads")
                                  number
                                  missed
                                  (fun () -> released.Enqueue true)
                                  events.Enqueue

                          let! made = make engraver 1 Pictures.Picture
                          Expect.isOk made "drawn"

                          Expect.equal
                              (shapes (List.ofSeq events))
                              [ "illustrating"; "PictureReady" ]
                              "told as any picture"

                          let pages = (Expect.wantOk (Store.load stories header.Id) "loads").Pages

                          Expect.equal
                              (pages |> List.map _.Image.IsSome |> List.tail)
                              [ true; false ]
                              "that page has it, the later one not"

                          let! again = make engraver 1 Pictures.Picture
                          Expect.isOk again "it has one"
                          Expect.equal (List.ofSeq asked) [ 1 ] "and is not drawn twice"

                          for engraver, number, missed, why in
                              [ engraver, 9, Pictures.Picture, "no such page"
                                engraver, 2, Pictures.Reading, "the voice is off"
                                Pictures.none (), 2, Pictures.Picture, "pictures are off" ] do
                              let! refused = make engraver number missed
                              Expect.isError refused why

                          Expect.equal released.Count 5 "the pen is given back each time"
                      })
          }

          testTask "a step that throws after the page is stored never fails it, and the steps after it still run (#241)" {
              do!
                  withStory [] (fun stories header ->
                      task {
                          let events = ConcurrentQueue<Shared.TurnEvent>()
                          let logged = ConcurrentQueue<string>()
                          let plotted = ConcurrentQueue<int>()
                          let opening = { written with Number = 0 }

                          // Showing the page throws (as the DM screen's view of it could), and so does the chronicler.
                          let emit (event: Shared.TurnEvent) =
                              match event with
                              | Shared.PageReady _ -> failwith "the screen broke"
                              | other -> events.Enqueue other

                          let engraver =
                              Pictures.engraver succeeds (RPGGen.Engine.Log.text >> logged.Enqueue)
                              |> Pictures.withChronicler (fun _ _ -> failwith "the chronicler broke")
                              |> Pictures.withPlotter (fun _ pages _ ->
                                  task { plotted.Enqueue (List.last pages).Number })

                          let! result =
                              Pictures.pageThenPicture
                                  engraver
                                  stories
                                  header
                                  []
                                  (writer (Ok opening))
                                  ignore
                                  emit
                                  CancellationToken.None

                          let settled = Pictures.settled engraver
                          Expect.isTrue (settled.Wait(TimeSpan.FromSeconds 10.0)) "nothing is left to wait for"
                          Expect.equal (result |> Result.map _.Number) (Ok 0) "the stored page, not a failure"
                          Expect.equal (pictures (List.ofSeq events) |> List.length) 1 "the picture is drawn"
                          Expect.equal (List.ofSeq plotted) [ 0 ] "the plot step runs"
                          Expect.exists logged (fun line -> line.Contains "the screen broke") "the throw is logged"
                          Expect.exists logged (fun line -> line.Contains "the chronicler broke") "this one too"
                          Expect.isError (Store.discard stories header.Id) "an opening shown is never discarded"
                          let loaded = Expect.wantOk (Store.load stories header.Id) "loads"
                          Expect.equal loaded.Pages.Length 1 "the opening is kept"
                      })
          }

          testTask "with nothing to do after a page, a throw while showing it still never fails it (#241)" {
              do!
                  withStory before (fun stories header ->
                      task {
                          let! result =
                              Pictures.pageThenPicture
                                  (Pictures.none ())
                                  stories
                                  header
                                  before
                                  (writer (Ok written))
                                  ignore
                                  (function
                                  | Shared.PageReady _ -> failwith "the screen broke"
                                  | _ -> ())
                                  CancellationToken.None

                          Expect.isOk result "the stored page"
                      })
          }

          test "a cover counts as drawn only when it is a whole PNG (#240)" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let cover = Path.Combine(Store.folder stories "story", Illustrate.coverPath)

              Expect.isFalse (Pictures.hasCover stories "story") "none"
              Directory.CreateDirectory(Path.GetDirectoryName cover |> nonNull) |> ignore
              File.WriteAllBytes(cover, [||])
              Expect.isFalse (Pictures.hasCover stories "story") "a 0-byte cover is drawn again"

              let story: Store.Story =
                  { Fixture.story with
                      Header =
                          { Fixture.story.Header with
                              Id = "story" } }

              let fake = (Pictures.fakeCover stories TimeSpan.Zero story CancellationToken.None).Result
              Expect.isOk fake "the fake cover is written"
              Expect.isTrue (Pictures.hasCover stories "story") "a whole one is drawn"
              let whole = File.ReadAllBytes cover
              File.WriteAllBytes(cover, whole[.. whole.Length - 5])
              Expect.isFalse (Pictures.hasCover stories "story") "a cut-short cover is drawn again"
              Expect.isFalse (File.Exists(cover + ".part")) "no part file left behind"
          }

          test "a header shows its cover only once drawn (#38)" {
              let header = Fixture.story.Header
              Expect.isNone (StoryView.headerDrawn (fun _ -> false) header).Cover "not drawn"

              Expect.equal
                  (StoryView.headerDrawn (fun path -> path = "cover.png") header).Cover
                  (Some "cover.png")
                  "drawn"

              Expect.isNone (StoryView.ofStoryDrawn (fun _ -> false) Fixture.story).Header.Cover "the story view too"
          }

          test "the players' view keeps the picture" {
              let page = Store.withPicture (Pictures.picture 1 drawing) written

              Expect.equal
                  (StoryView.forPlayers Strangers.none page).Image
                  (Some "pages/1.png")
                  "the path reaches the page"
          } ]
