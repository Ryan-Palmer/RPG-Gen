/// Through the API: a page is shown before its picture, and nothing runs beside the picture. A turn or a tear-out sent
/// while the last page's picture is drawn waits for it (it is not refused), and the turn's model calls begin only once
/// the picture is done (DECISIONS, 9 Dec).
module RPGGen.Server.Tests.TurnWaitsTests

open System
open System.Collections.Concurrent
open System.IO
open System.Threading
open System.Threading.Tasks
open Expecto
open Giraffe
open Microsoft.AspNetCore.Http
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

/// Whether the Http.answer so far holds `text`, waiting up to 5 s for the stream's writer to catch up.
let rec private eventuallyHolds (context: HttpContext) (text: string) (tries: int) =
    task {
        if (Http.answer context).Contains text then
            return true
        elif tries <= 0 then
            return false
        else
            do! Task.Delay 25
            return! eventuallyHolds context text (tries - 1)
    }

/// What happened, in order: turns beginning (by the pages they build on) and pictures beginning and ending.
type private Scene =
    {
        Services: Program.Services
        Order: ConcurrentQueue<string>
        /// Set when the first picture starts to be drawn.
        Drawing: Task
        /// Lets every picture finish.
        Release: unit -> unit
    }

/// The fake engine at pace 0, with pictures that wait until released and then write the fake plate.
let private scene (stories: Store.StoriesRoot) (fails: bool) =
    let order = ConcurrentQueue<string>()
    let drawing = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
    let release = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)
    let fake = Pictures.fake stories TimeSpan.Zero

    let illustrator: Pictures.Illustrator =
        fun story number ct ->
            task {
                order.Enqueue $"picture {number} begins"
                drawing.TrySetResult() |> ignore
                do! release.Task
                let! made = fake story number ct
                order.Enqueue $"picture {number} ends"
                return if fails then Error "ComfyUI is not answering" else made
            }

    let canned = FakeEngine.create "The Silver Compass" Fixture.story.Pages 0.0

    let backend =
        { canned with
            Opening =
                fun tale told header emit ct ->
                    order.Enqueue "opening begins"
                    canned.Opening tale told header emit ct
            Turn =
                fun header pages input emit ct ->
                    order.Enqueue $"turn {pages.Length} begins"
                    canned.Turn header pages input emit ct }

    { Services =
        { Fixture.services stories backend with
            Pictures = Pictures.engraver illustrator ignore }
      Order = order
      Drawing = drawing.Task
      Release = fun () -> release.TrySetResult() |> ignore }

/// A fresh stories folder holding the fixture's opening page under `id`, removed after `test`.
let private withOpening (test: Store.StoriesRoot -> string -> Task<unit>) =
    task {
        use folder = new Fixture.Stories()
        let stories = folder.Root
        // Its own id: scribes are server-wide by story id, and the tests run side by side.
        let header =
            { Fixture.story.Header with
                Id = $"waits-{Guid.NewGuid():N}" }

        Fixture.store stories header [ Fixture.story.Pages.Head ]
        do! test stories header.Id
    }

/// `work`, or a failed test if it has not finished in 10 s (never a hung run).
let private within (what: string) (work: Task) =
    task {
        let! first = Task.WhenAny(work, Task.Delay(TimeSpan.FromSeconds 10.0))

        if not (obj.ReferenceEquals(first, work)) then
            failtest $"{what}: not done after 10 s"

        do! work
    }

/// Whether `work` is still running after a moment.
let private stillWaiting (work: Task) =
    task {
        let! first = Task.WhenAny(work, Task.Delay 200)
        return not (obj.ReferenceEquals(first, work))
    }

/// A request whose reader may leave.
let private leaving (left: CancellationToken) (handler: HttpHandler) (body: string) : Task =
    let context = Http.request "POST" body
    context.RequestAborted <- left
    handler Http.finish context

[<Tests>]
let tests =
    testList
        "turn waits"
        [ testTask "a turn sent while the last page's picture is drawn waits for it, then is written" {
              do!
                  withOpening (fun stories id ->
                      task {
                          let scene = scene stories false
                          let first = Http.request "POST" """{"Input":"look around"}"""
                          let firstTurn = Program.takeTurn scene.Services id Http.finish first
                          do! within "the first picture to start" scene.Drawing
                          let! shown = eventuallyHolds first "event: PageReady" 200
                          Expect.isTrue shown "the page is shown while its picture is drawn"

                          Expect.isFalse
                              ((Http.answer first).Contains "event: PictureReady")
                              "its picture is not there yet"

                          let second = Http.request "POST" """{"Input":"follow the needle"}"""
                          let secondTurn = Program.takeTurn scene.Services id Http.finish second
                          let! waiting = stillWaiting secondTurn
                          Expect.isTrue waiting "the second turn waits"

                          Expect.equal
                              (List.ofSeq scene.Order)
                              [ "turn 1 begins"; "picture 1 begins" ]
                              "no model calls beside the picture"

                          scene.Release()
                          do! within "the first turn" firstTurn
                          do! within "the second turn" secondTurn
                          Expect.equal second.Response.StatusCode 200 "written, not refused"

                          Expect.equal
                              (List.ofSeq scene.Order)
                              [ "turn 1 begins"
                                "picture 1 begins"
                                "picture 1 ends"
                                "turn 2 begins"
                                "picture 2 begins"
                                "picture 2 ends" ]
                              "each turn after the picture before it"

                          let text = Http.answer first

                          Expect.isLessThan
                              (text.IndexOf "event: PageReady")
                              (text.IndexOf "event: PictureReady")
                              "page, then picture"

                          let loaded = Expect.wantOk (Store.load stories id) "loads"

                          Expect.equal
                              (loaded.Pages |> List.map _.Image)
                              [ None; Some "pages/1.png"; Some "pages/2.png" ]
                              "each page's picture on reload"
                      })
          }

          testTask
              "a tear-out sent while the page's picture is drawn waits, then takes the page, its picture and its line" {
              do!
                  withOpening (fun stories id ->
                      task {
                          let scene = scene stories false

                          let turning =
                              Program.takeTurn
                                  scene.Services
                                  id
                                  Http.finish
                                  (Http.request "POST" """{"Input":"look around"}""")

                          do! within "the first picture to start" scene.Drawing
                          let tearing = Http.request "POST" ""
                          let tearOut = Program.undo scene.Services id Http.finish tearing
                          let! waiting = stillWaiting tearOut
                          Expect.isTrue waiting "the tear-out waits for the picture"

                          scene.Release()
                          do! within "the turn" turning
                          do! within "the tear-out" tearOut
                          Expect.equal tearing.Response.StatusCode 200 "torn out, not refused"
                          let loaded = Expect.wantOk (Store.load stories id) "loads"
                          Expect.equal loaded.Pages.Length 1 "back to the opening"
                          let folder = Store.folder stories id

                          Expect.isFalse
                              (File.Exists(Path.Combine(folder, "pages", "1.png")))
                              "the torn page's picture is gone"

                          Expect.equal
                              (File.ReadAllText(Path.Combine(folder, "pictures.jsonl")))
                              ""
                              "and so is its line"
                      })
          }

          testTask
              "a turn and a fork whose reader left while the picture was drawn do nothing, and the words sent again are written" {
              do!
                  withOpening (fun stories id ->
                      task {
                          let scene = scene stories false
                          let words = """{"Input":"look around"}"""

                          let first = Program.takeTurn scene.Services id Http.finish (Http.request "POST" words)

                          do! within "the first picture to start" scene.Drawing
                          use left = new CancellationTokenSource()

                          let turn =
                              leaving
                                  left.Token
                                  (Program.takeTurn scene.Services id)
                                  """{"Input":"follow the needle"}"""

                          let fork = leaving left.Token (Program.fork scene.Services id) """{"Page":0}"""
                          let! waiting = stillWaiting (Task.WhenAny(turn, fork))
                          Expect.isTrue waiting "both wait for the picture"
                          left.Cancel()

                          let again = Http.request "POST" """{"Input":"follow the needle"}"""
                          let sentAgain = Program.takeTurn scene.Services id Http.finish again
                          scene.Release()
                          do! within "all of them" (Task.WhenAll(first :> Task, turn, fork, sentAgain))
                          Expect.equal again.Response.StatusCode 200 "written, not refused"
                          let loaded = Expect.wantOk (Store.load stories id) "loads"

                          Expect.equal
                              (loaded.Pages |> List.map _.Input)
                              [ ""; "look around"; "follow the needle" ]
                              "one page for the words sent twice"

                          Expect.equal (Store.list stories).Length 1 "no second telling"
                      })
          }

          testTask "a picture that fails after the opening is stored keeps the story, and a turn waits for it" {
              use folder = new Fixture.Stories()
              let stories = folder.Root

              let scene = scene stories true
              let opening = Http.request "POST" """{"Tale":"canned"}"""
              let opened = Program.createStory scene.Services Http.finish opening
              do! within "the first picture to start" scene.Drawing
              let id = string opening.Response.Headers["X-Story-Id"]
              let turning = Http.request "POST" """{"Input":"look around"}"""
              let turn = Program.takeTurn scene.Services id Http.finish turning
              let! waiting = stillWaiting turn
              Expect.isTrue waiting "the first turn waits for the opening's picture"

              scene.Release()
              do! within "the opening" opened
              do! within "the turn" turn
              Expect.isFalse ((Http.answer opening).Contains "event: Failed") "a missing picture is no failure"

              Expect.equal
                  (List.ofSeq scene.Order |> List.take 3)
                  [ "opening begins"; "picture 0 begins"; "picture 0 ends" ]
                  "the opening's picture first"

              Expect.equal turning.Response.StatusCode 200 "the turn is written"
              let loaded = Expect.wantOk (Store.load stories id) "the story stays"
              Expect.equal (loaded.Pages |> List.map _.Image) [ None; None ] "two pages, no pictures"
          } ]
