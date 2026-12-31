/// The server stopped after a page was stored and before its last steps (its picture, its plot step) were done: they
/// are done before the next turn, and never twice (#324).
module RPGGen.Server.Tests.LastPageTests

open System
open System.Collections.Concurrent
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

/// The canned page as it was stored: its last steps leave their lines in the side files, not here.
let private stored (page: Page) =
    { page with
        Image = None
        ImagePrompt = None
        Asides = None
        Counter = None
        Chronicle = None
        Arced = None
        Plotted = None }

/// Run `test` on a story whose two pages are stored and nothing more, as a server that stopped leaves it. `plotted`
/// is what records a plot step. The order of what runs is told in the queue.
let private withStopped
    (plotted: Store.StoriesRoot -> Plots.Plotter)
    (test: Program.Services -> string -> ConcurrentQueue<string> -> Task<unit>)
    =
    task {
        use folder = new Fixture.Stories()
        let stories = folder.Root
        let id = $"stopped-{Guid.NewGuid():N}"
        let order = ConcurrentQueue<string>()
        let canned = FakeEngine.create "The Silver Compass" Fixture.story.Pages 0.0
        let drawn = Pictures.fake stories TimeSpan.Zero

        let illustrator: Pictures.Illustrator =
            fun story number ct ->
                order.Enqueue $"picture {number}"
                drawn story number ct

        let plotter: Plots.Plotter =
            fun header pages writing ->
                order.Enqueue $"plot {(List.last pages).Number}"
                plotted stories header pages writing

        let backend =
            { canned with
                Turn =
                    fun header pages input emit ct ->
                        order.Enqueue $"turn {pages.Length}"
                        canned.Turn header pages input emit ct }

        Fixture.store
            stories
            { Fixture.story.Header with Id = id }
            (Fixture.story.Pages |> List.truncate 2 |> List.map stored)

        do!
            test
                { Fixture.services stories backend with
                    Pictures = Pictures.engraver illustrator ignore |> Pictures.withPlotter plotter }
                id
                order
    }

/// Take a turn, and what the browser is sent.
let private turn (services: Program.Services) (id: string) =
    task {
        let context = Http.request "POST" """{"Input":"look around"}"""
        let! _ = Program.takeTurn services id Http.finish context
        return Http.answer context
    }

let private load (services: Program.Services) id = Expect.wantOk (Store.load services.Stories id) "loads"

[<Tests>]
let tests =
    testList
        "the last page's work"
        [ test "a picture is still to come only for a last page whose last steps have not run, with pictures on" {
              let pages = Fixture.story.Pages |> List.truncate 2 |> List.map stored
              let drawing = Pictures.engraver (Pictures.fake (Store.StoriesRoot "none") TimeSpan.Zero) ignore

              let plotted =
                  { List.last pages with
                      Plotted = Some(Fixture.hiddenNotebook "a secret" |> fst) }

              Expect.isTrue (Pictures.plateToCome drawing pages) "the server stopped before it was drawn"
              Expect.isFalse (Pictures.plateToCome (Pictures.none ()) pages) "pictures are off"
              Expect.isFalse (Pictures.plateToCome drawing [ pages.Head; plotted ]) "it was missed for good"

              let drawn =
                  { List.last pages with
                      Image = Some "pages/1.png" }

              Expect.isFalse (Pictures.plateToCome drawing [ pages.Head; drawn ]) "it has its picture"
          }

          testTask "a story is unfinished while a page's last steps go on, and no other story is" {
              let begun, release = TaskCompletionSource(), TaskCompletionSource()

              do!
                  withStopped
                      (fun _ _ _ _ ->
                          task {
                              begun.TrySetResult() |> ignore
                              do! release.Task
                          })
                      (fun services id _ ->
                          task {
                              Expect.isFalse (Pictures.isUnfinished services.Pictures id) "nothing goes on"
                              let turning = turn services id
                              do! begun.Task
                              Expect.isTrue (Pictures.isUnfinished services.Pictures id) "it is being noted"
                              Expect.isFalse (Pictures.isUnfinished services.Pictures "another") "not another story"
                              release.SetResult()
                              let! _ = turning
                              Expect.isFalse (Pictures.isUnfinished services.Pictures id) "all is done"
                          })
          }

          testTask "a page the server stopped after gets its picture and its plot step before the next turn, once" {
              do!
                  withStopped
                      (fun stories -> Plots.recorder FakeEngine.plotter stories ignore)
                      (fun services id order ->
                          task {
                              let! told = turn services id
                              Expect.stringContains told "event: PageReady" "the turn is taken"

                              Expect.equal
                                  (List.ofSeq order)
                                  [ "picture 1"; "plot 1"; "turn 2"; "picture 2"; "plot 2" ]
                                  "page 1 is finished first"

                              Expect.stringContains told "waiting" "the reader is told what they wait for"

                              let! _ = turn services id

                              Expect.equal
                                  (List.ofSeq order |> List.skip 5)
                                  [ "turn 3"; "picture 3"; "plot 3" ]
                                  "never twice"

                              let pages = (load services id).Pages

                              Expect.equal
                                  (pages |> List.map _.Image)
                                  [ None; Some "pages/1.png"; Some "pages/2.png"; Some "pages/3.png" ]
                                  "each picture"

                              Expect.equal
                                  (pages |> List.map _.Plotted.IsSome)
                                  [ false; true; true; true ]
                                  "each plot step"
                          })
          }

          testTask "a plot step that changed nothing has run all the same: it is not run again" {
              let idle: PlotStep.Plotter =
                  { FakeEngine.plotter with
                      Plan = fun _ _ _ -> Task.FromResult(Error "the model is away")
                      Scene = fun _ _ -> Task.FromResult(Error "the model is away") }

              do!
                  withStopped (fun stories -> Plots.recorder idle stories ignore) (fun services id order ->
                      task {
                          let! _ = turn services id
                          let! _ = turn services id

                          Expect.equal
                              (order |> Seq.filter _.StartsWith("plot") |> List.ofSeq)
                              [ "plot 1"; "plot 2"; "plot 3" ]
                              "once a page"

                          Expect.equal (load services id).World.Notebook DmNotebook.Empty "and nothing is written"
                      })
          }

          test "an act about to be written is told, and nothing else of the plot step is" {
              let told = ConcurrentQueue<int>()

              // A writer with no model behind it (`byCodeAlone`): the fake plotter has none.
              let engine = Shared.create (new Net.Http.HttpClient()) Llm.defaults

              let calls =
                  PlotStep.byCodeAlone
                      { FakeEngine.plotter with
                          Arc = Some(ArcStep.writer engine) }

              let writer = (Plots.telling (fun () -> told.Enqueue 1) calls).Arc |> Option.get

              let ct = Threading.CancellationToken.None
              writer.Routes [] [] "" ct |> ignore
              writer.Nights [] [] "" ct |> ignore
              Expect.equal told.Count 0 "the ways in and the events in the night are short"
              writer.Detail 1 "" ct |> ignore
              writer.Act 2 [] "" ct |> ignore
              Expect.equal told.Count 2 "both ways an act is written"
          }

          testTask "the reader is told when the next turn waits for an act being written" {
              do!
                  withStopped (fun _ _ _ writing -> task { writing () }) (fun services id _ ->
                      task {
                          let! told = turn services id
                          let _, afterPage = told.Split("event: PageReady") |> Array.splitAt 1
                          let before = told.Split("event: PageReady")[0]
                          Expect.stringContains before "planning" "while the page the server stopped after is noted"
                          Expect.stringContains (String.concat "" afterPage) "planning" "and after a new page"
                      })
          }

          testTask "a plot step that fails again does not stop the turn" {
              do!
                  withStopped (fun _ _ _ -> failwith "no plot step") (fun services id order ->
                      task {
                          let! told = turn services id
                          Expect.stringContains told "event: PageReady" "the turn is taken"
                          Expect.contains order "turn 2" "after the failed step"
                      })
          }

          testTask "a plot step that fails twice is done by code alone, so what the page did is kept (story-read.md)" {
              do!
                  withStopped (fun _ _ _ -> failwith "out of time") (fun services id order ->
                      task {
                          let alone = Plots.lastResort FakeEngine.plotter services.Stories ignore

                          let services =
                              { services with
                                  Pictures = services.Pictures |> Pictures.withLastResort alone }

                          let! told = turn services id
                          Expect.stringContains told "event: PageReady" "the turn is taken"

                          Expect.equal
                              (List.ofSeq order)
                              [ "picture 1"; "plot 1"; "turn 2"; "picture 2"; "plot 2" ]
                              "tried with the model first"

                          Expect.equal
                              ((load services id).Pages |> List.map _.Plotted.IsSome)
                              [ false; true; false ]
                              "page 1 is recorded; page 2 has its second try to come"
                      })
          }

          testTask "a last page that closes the book closes it before the next turn, which is refused" {
              let closes (stories: Store.StoriesRoot) : Plots.Plotter =
                  fun header pages _ ->
                      task {
                          let number = (List.last pages).Number

                          Expect.isOk
                              (Store.appendPlot
                                  stories
                                  header.Id
                                  number
                                  DmNotebook.Empty
                                  [ ArcDrafted FakeEngine.finishedArc; BookClosed number ])
                              "closed"
                      }

              do!
                  withStopped closes (fun services id order ->
                      task {
                          let! told = turn services id
                          Expect.stringContains told "the book is closed" "refused, and why"
                          Expect.equal (List.ofSeq order) [ "picture 1"; "plot 1" ] "no turn is written"
                          Expect.equal (load services id).Pages.Length 2 "no page after the last"
                      })
          }

          for times, image in [ 1, Some "pages/2.png"; 99, None ] do
              testTask $"a page FLUX.3 had no room for is tried once more before the next turn: {times} without (#34)" {
                  do!
                      withStopped
                          (fun stories -> Plots.recorder FakeEngine.plotter stories ignore)
                          (fun services id order ->
                              task {
                                  let tries = ConcurrentQueue<int>()

                                  let illustrator: Pictures.Illustrator =
                                      fun story number ct ->
                                          tries.Enqueue number
                                          let sofar = tries |> Seq.filter ((=) 2) |> Seq.length

                                          if number = 2 && sofar <= times then
                                              Task.FromResult(Error $"{Illustrate.noRoom}: 27300 MiB")
                                          else
                                              Pictures.fake services.Stories TimeSpan.Zero story number ct

                                  let plotter: Plots.Plotter =
                                      fun header pages writing ->
                                          order.Enqueue $"plot {(List.last pages).Number}"

                                          Plots.recorder
                                              FakeEngine.plotter
                                              services.Stories
                                              ignore
                                              header
                                              pages
                                              writing

                                  let services =
                                      { services with
                                          Pictures =
                                              Pictures.engraver illustrator ignore |> Pictures.withPlotter plotter }

                                  let! _ = turn services id
                                  Expect.equal (load services id).Pages[2].Image None "no room yet"
                                  let! told = turn services id
                                  Expect.stringContains told "event: PageReady" "the turn is taken"
                                  Expect.equal (load services id).Pages[2].Image image "page 2's picture"
                                  let! _ = turn services id
                                  Expect.equal (List.ofSeq tries) [ 1; 2; 2; 3; 4 ] "once more, then never again"

                                  Expect.equal
                                      (order |> Seq.filter _.StartsWith("plot") |> List.ofSeq)
                                      [ "plot 1"; "plot 2"; "plot 3"; "plot 4" ]
                                      "and no plot step twice"
                              })
              } ]
