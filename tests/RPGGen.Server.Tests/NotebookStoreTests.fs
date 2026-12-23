/// notebook.jsonl beside the page log (#30): the DM's notebook after a page is merged on load and folded into the
/// world; a torn-out page takes its line with it; a fork keeps the lines up to its page; a torn line is skipped.
module RPGGen.Server.Tests.NotebookStoreTests

open System
open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private header: StoryHeader =
    { Fixture.story.Header with
        Id = "plotted"
        Parent = None }

let private page (number: int) : Page =
    { Fixture.story.Pages.Head with
        Number = number
        Events = (if number = 0 then Fixture.story.Pages.Head.Events else [])
        Asides = None
        Counter = None
        Chronicle = None
        Plotted = None }

/// A notebook that can be told apart by `mark`.
let private notebook (mark: string) = Fixture.hiddenNotebook mark |> fst

/// A fresh stories folder holding a story with `count` pages, removed after `test`.
let private withStory (count: int) (test: Store.StoriesRoot -> unit) =
    let root = Path.Combine(Path.GetTempPath(), $"rpggen-notebook-{Guid.NewGuid():N}")
    let stories = Store.StoriesRoot root

    try
        Expect.isOk (Store.create stories header) "created"

        for number in 0 .. count - 1 do
            Expect.isOk (Store.append stories header.Id (page number)) $"page {number}"

        test stories
    finally
        if Directory.Exists root then
            Directory.Delete(root, true)

let private load stories id = Expect.wantOk (Store.load stories id) "loads"

[<Tests>]
let tests =
    testList
        "notebook store"
        [ test "the arc's events recorded with a plot step are on its page, folded before the notebook (#211)" {
              withStory 3 (fun stories ->
                  let place = (load stories header.Id).World.PartyLocation
                  let arc = [ PlaceJudged(place, true) ]
                  Expect.isOk (Store.appendPlot stories header.Id 1 (notebook "after-1") arc) "recorded"
                  let story = load stories header.Id
                  Expect.equal (story.Pages |> List.map _.Arced) [ None; Some arc; None ] "on page 1"
                  Expect.equal (story.World.Judged.TryFind place) (Some true) "in the world"
                  Expect.isOk (Store.appendNotebook stories header.Id 1 (notebook "again")) "a later line"
                  Expect.equal (load stories header.Id).Pages[1].Arced None "the latest line for a page wins")
          }

          test "a recorded notebook is on its page and in the world; the latest line for a page wins" {
              withStory 3 (fun stories ->
                  Expect.equal (load stories header.Id).World.Notebook DmNotebook.Empty "empty before any plot step"
                  Expect.isOk (Store.appendNotebook stories header.Id 0 (notebook "after-0")) "recorded"
                  Expect.isOk (Store.appendNotebook stories header.Id 2 (notebook "first-try")) "recorded"
                  Expect.isOk (Store.appendNotebook stories header.Id 2 (notebook "after-2")) "recorded again"
                  let story = load stories header.Id

                  Expect.equal
                      (story.Pages |> List.map _.Plotted)
                      [ Some(notebook "after-0"); None; Some(notebook "after-2") ]
                      "each line on its page"

                  Expect.equal story.World.Notebook (notebook "after-2") "the world holds the latest"

                  Expect.equal
                      (Evolve.ofPages (List.take 2 story.Pages)).Notebook
                      (notebook "after-0")
                      "paging back shows the notebook as it stood then"

                  let log = File.ReadAllText(Path.Combine(Store.folder stories header.Id, "pages.jsonl"))
                  Expect.isFalse (log.Contains "after-0") "never written in pages.jsonl")
          }

          test "a torn-out page takes its notebook with it" {
              withStory 3 (fun stories ->
                  Expect.isOk (Store.appendNotebook stories header.Id 1 (notebook "after-1")) "recorded"
                  Expect.isOk (Store.appendNotebook stories header.Id 2 (notebook "after-2")) "recorded"
                  Expect.isOk (Store.tearOut stories header.Id) "torn out"
                  let story = load stories header.Id
                  Expect.equal story.World.Notebook (notebook "after-1") "back to the plan before the page"
                  // A page written again under the torn number starts with no notebook of its own.
                  Expect.isOk (Store.append stories header.Id (page 2)) "written again"
                  Expect.isNone (load stories header.Id).Pages[2].Plotted "the torn page's notebook is gone")
          }

          test "a fork keeps the notebook up to its page" {
              withStory 3 (fun stories ->
                  Expect.isOk (Store.appendNotebook stories header.Id 1 (notebook "after-1")) "recorded"
                  Expect.isOk (Store.appendNotebook stories header.Id 2 (notebook "after-2")) "recorded"

                  let fork = Expect.wantOk (Store.fork stories header.Id 1 7UL DateTimeOffset.UnixEpoch) "forked"

                  let forked = load stories fork.Id
                  Expect.equal forked.Pages.Length 2 "pages 0 and 1"
                  Expect.equal forked.World.Notebook (notebook "after-1") "the same plan at the fork"
                  Expect.equal (load stories header.Id).World.Notebook (notebook "after-2") "the parent is untouched")
          }

          test "a torn last line is skipped, and the next record cuts it off" {
              withStory 2 (fun stories ->
                  Expect.isOk (Store.appendNotebook stories header.Id 0 (notebook "after-0")) "recorded"
                  let path = Path.Combine(Store.folder stories header.Id, "notebook.jsonl")
                  File.AppendAllText(path, """{"Number":1,"Notebook":{"Secrets":[{"Tru""")
                  Expect.equal (load stories header.Id).World.Notebook (notebook "after-0") "the torn line is not read"
                  Expect.isOk (Store.appendNotebook stories header.Id 1 (notebook "after-1")) "recorded over it"
                  Expect.equal (load stories header.Id).World.Notebook (notebook "after-1") "the new line is read"
                  Expect.equal (File.ReadAllLines path).Length 2 "two whole lines")
          }

          test "a tear-out that dies after pages.jsonl leaves the next page none of the torn page's lines (#240)" {
              withStory 3 (fun stories ->
                  let folder = Store.folder stories header.Id
                  let place = (load stories header.Id).World.PartyLocation

                  Expect.isOk
                      (Store.appendPlot stories header.Id 1 (notebook "after-1") [ PlaceJudged(place, true) ])
                      "1"

                  Expect.isOk
                      (Store.appendPlot stories header.Id 2 (notebook "after-2") [ PlaceJudged(place, false) ])
                      "2"

                  Expect.isOk
                      (Store.appendPicture
                          stories
                          header.Id
                          { Number = 2
                            Image = "pages/2.png"
                            ImagePrompt = "torn"
                            Timings = Map.empty })
                      "a picture of page 2"

                  // The crash, built by hand: pages.jsonl rewritten without page 2, every side file not yet.
                  let pagesFile = Path.Combine(folder, "pages.jsonl")
                  File.WriteAllLines(pagesFile, File.ReadAllLines pagesFile |> Array.take 2)
                  let crashed = load stories header.Id
                  Expect.equal crashed.Pages.Length 2 "page 2 is gone"
                  Expect.equal crashed.World.Notebook (notebook "after-1") "the plan as it stood after page 1"
                  Expect.equal (crashed.World.Judged.TryFind place) (Some true) "page 1 keeps its arc's events"

                  // Page 2 written again takes nothing of the torn page.
                  Expect.isOk (Store.append stories header.Id (page 2)) "written again"
                  let story = load stories header.Id
                  Expect.isNone story.Pages[2].Plotted "no notebook of the torn page"
                  Expect.isNone story.Pages[2].Arced "no arc events of the torn page"
                  Expect.isNone story.Pages[2].Image "no picture of the torn page"
                  Expect.equal (story.World.Judged.TryFind place) (Some true) "the world as page 1 left it"

                  Expect.isFalse
                      (File.ReadAllText(Path.Combine(folder, "notebook.jsonl")).Contains "after-2")
                      "forgotten")
          }

          test "a tear-out whose side files cannot be rewritten still tears the page out, and logs why (#240)" {
              withStory 3 (fun stories ->
                  let folder = Store.folder stories header.Id
                  Expect.isOk (Store.appendNotebook stories header.Id 2 (notebook "after-2")) "recorded"
                  // The notebook's temp file cannot be written.
                  Directory.CreateDirectory(Path.Combine(folder, "notebook.jsonl.tmp")) |> ignore
                  let logged = Collections.Concurrent.ConcurrentQueue<string>()
                  Expect.isOk (Store.tearOutWith logged.Enqueue stories header.Id) "torn out"
                  Expect.exists logged (fun line -> line.Contains "notebook.jsonl") "the file is named in the log"
                  Expect.equal (load stories header.Id).Pages.Length 2 "the page is gone"
                  Expect.equal (load stories header.Id).World.Notebook DmNotebook.Empty "and its notebook is not read"
                  // While the line cannot be forgotten, no page is stored under its number.
                  Expect.isError (Store.append stories header.Id (page 2)) "refused, never paired with the torn line"
                  Directory.Delete(Path.Combine(folder, "notebook.jsonl.tmp"))
                  Expect.isOk (Store.append stories header.Id (page 2)) "written once it can be"
                  Expect.isNone (load stories header.Id).Pages[2].Plotted "without the torn page's notebook")
          }

          test
              "a notebook line that no longer reads is told loudly, the story still opens, and no page follows it (#240)" {
              withStory 3 (fun stories ->
                  let path = Path.Combine(Store.folder stories header.Id, "notebook.jsonl")
                  // An older or newer shape of the line: its number reads, its notebook does not.
                  let unreadable = """{"Number":1,"Notebook":"a shape this build does not know"}"""
                  Expect.isOk (Store.appendNotebook stories header.Id 0 (notebook "after-0")) "recorded"
                  File.AppendAllText(path, unreadable + "\n")
                  Expect.isOk (Store.appendNotebook stories header.Id 2 (notebook "after-2")) "recorded"

                  let reported = Collections.Concurrent.ConcurrentQueue<string>()
                  let story = Expect.wantOk (Store.loadWith reported.Enqueue stories header.Id) "the story opens"
                  Expect.equal story.Pages.Length 3 "every page, to read"
                  Expect.isNone story.Pages[1].Plotted "read without the line"

                  Expect.exists
                      reported
                      (fun line -> line.Contains "notebook.jsonl line 2" && line.Contains "no new page")
                      "told loudly, by file and line"

                  match Store.append stories header.Id (page 3) with
                  | Ok() -> failtest "no page is written on a world read without one of its lines"
                  | Error error ->
                      Expect.stringContains error "notebook.jsonl line 2" "the line is named"
                      Expect.stringContains error "before page 1" "and the way on"

                  // A line with no page number stays through every fork and tear-out: only mending the file helps (#341).
                  let intact = File.ReadAllText path
                  File.WriteAllText(path, "{}\n")

                  Expect.stringContains
                      (Expect.wantError (Store.append stories header.Id (page 3)) "refused")
                      "mend or delete that line"
                      "no fork is offered"

                  File.WriteAllText(path, intact)

                  // The way on: a fork from before the line's page leaves it behind, and plays on.
                  let fork = Expect.wantOk (Store.fork stories header.Id 0 7UL DateTimeOffset.UnixEpoch) "forked"
                  Expect.isOk (Store.append stories fork.Id (page 1)) "the fork goes on"

                  // A tear-out keeps the line exactly as written.
                  Expect.isOk (Store.tearOut stories header.Id) "torn out"
                  let lines = File.ReadAllLines path
                  Expect.equal lines[1] unreadable "the unreadable line is kept as written"
                  Expect.equal lines.Length 2 "only page 2's line went")
          }

          test "a story that is not there records nothing" {
              withStory 1 (fun stories ->
                  Expect.isError (Store.appendNotebook stories "no-such-story" 0 DmNotebook.Empty) "refused")
          } ]

/// Write `next` after `before` through the server's page step, with `calls` as the plot step's model.
let private written
    (stories: Store.StoriesRoot)
    (calls: PlotStep.Plotter)
    (log: string -> unit)
    (before: Page list)
    (next: Page)
    (emit: Shared.TurnEvent -> unit)
    =
    let engraver =
        RPGGen.Server.Pictures.none ()
        |> RPGGen.Server.Pictures.withPlotter (RPGGen.Server.Plots.recorder calls stories log)

    let writer (send: RPGGen.Server.Backend.Emit) (_: System.Threading.CancellationToken) =
        send (Shared.PageReady next)
        System.Threading.Tasks.Task.FromResult(Ok next)

    RPGGen.Server.Pictures.pageThenPicture
        engraver
        stories
        header
        before
        writer
        ignore
        emit
        System.Threading.CancellationToken.None

[<Tests>]
let stepTests =
    testList
        "notebook on the server"
        [ testTask "the plot step runs after a stored page, records the notebook and tells the page nothing" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-plots-{Guid.NewGuid():N}")
              let stories = Store.StoriesRoot root

              try
                  Expect.isOk (Store.create stories header) "created"
                  let events = Collections.Concurrent.ConcurrentQueue<Shared.TurnEvent>()
                  let logged = Collections.Concurrent.ConcurrentQueue<string>()
                  let fake = RPGGen.Server.FakeEngine.plotter

                  // The opening: the plotter writes the first plan.
                  let! opened = written stories fake logged.Enqueue [] (page 0) events.Enqueue
                  Expect.isOk opened "the opening"
                  let afterOpening = (load stories header.Id).World.Notebook

                  Expect.equal
                      (afterOpening.Scene |> Option.map _.Question)
                      (Some RPGGen.Server.FakeEngine.plan.Scene.Question)
                      "the first scene is recorded after the opening"

                  Expect.equal afterOpening.Clocks.Length 1 "and the clock"

                  // A turn page: the clock waits one page, by code.
                  let before = (load stories header.Id).Pages
                  let! turned = written stories fake logged.Enqueue before (page 1) events.Enqueue
                  Expect.isOk turned "the turn"
                  let story = load stories header.Id
                  Expect.equal story.World.Notebook.Clocks[0].Waited 1 "the clock waited a page"
                  Expect.equal (story.Pages |> List.map _.Plotted.IsSome) [ true; true ] "a line for each page"
                  Expect.isEmpty logged "nothing went wrong"

                  // Nothing of the notebook is in what the players are sent.
                  let sent =
                      events
                      |> Seq.map (RPGGen.Server.StoryView.eventForPlayers >> Json.serialize)
                      |> String.concat "\n"

                  Expect.isFalse (sent.Contains "fake engine's") "no notebook text in the stream"
                  Expect.isFalse (sent.Contains "Plotted\":{") "no notebook on a page"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          }

          testTask "a plot step that fails never costs the page" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-plots-{Guid.NewGuid():N}")
              let stories = Store.StoriesRoot root

              try
                  Expect.isOk (Store.create stories header) "created"
                  let logged = Collections.Concurrent.ConcurrentQueue<string>()

                  let broken: PlotStep.Plotter =
                      { Odds = fun _ _ _ _ -> failwith "the model is away"
                        Choose = fun _ _ _ _ _ -> failwith "the model is away"
                        Plan = fun _ _ _ -> System.Threading.Tasks.Task.FromResult(Error "the model is away")
                        Scene = fun _ _ -> System.Threading.Tasks.Task.FromResult(Error "the model is away")
                        Arc = None
                        Looks = None }

                  let! opened = written stories broken logged.Enqueue [] (page 0) ignore
                  Expect.isOk opened "the page is written all the same"
                  Expect.equal (load stories header.Id).Pages.Length 1 "and stored"
                  Expect.equal (load stories header.Id).World.Notebook DmNotebook.Empty "with no notebook yet"
                  Expect.stringContains (Seq.exactlyOne logged) "the plotter wrote nothing (the model is away)" "logged"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          }

          testTask
              "on a chronicle page the plot step reads the page with its new entry, as the eval runner's does (#164)" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-plots-{Guid.NewGuid():N}")
              let stories = Store.StoriesRoot root

              try
                  Expect.isOk (Store.create stories header) "created"
                  Expect.isOk (Store.append stories header.Id (page 0)) "the opening"

                  let entry: Chronicle =
                      { From = 0
                        ThesePages = "The party came to the cliff foot."
                        WholeStory = "The party came to the cliff foot." }

                  let chronicler: RPGGen.Server.Chronicles.Chronicler =
                      fun _ pages ->
                          let number = (List.last pages).Number

                          System.Threading.Tasks.Task.FromResult(
                              if number = 1 then
                                  Some({ Number = number; Chronicle = entry }: Store.ChronicleLine)
                              else
                                  None
                          )

                  let plotted = Collections.Concurrent.ConcurrentQueue<Page list>()

                  let plotter: RPGGen.Server.Plots.Plotter =
                      fun _ pages ->
                          plotted.Enqueue pages
                          task { return () }

                  let engraver =
                      RPGGen.Server.Pictures.none ()
                      |> RPGGen.Server.Pictures.withChronicler chronicler
                      |> RPGGen.Server.Pictures.withPlotter plotter

                  let write (next: Page) (before: Page list) =
                      let writer (send: RPGGen.Server.Backend.Emit) (_: System.Threading.CancellationToken) =
                          send (Shared.PageReady next)
                          System.Threading.Tasks.Task.FromResult(Ok next)

                      RPGGen.Server.Pictures.pageThenPicture
                          engraver
                          stories
                          header
                          before
                          writer
                          ignore
                          ignore
                          System.Threading.CancellationToken.None

                  let! first = write (page 1) [ page 0 ]
                  Expect.isOk first "a chronicle page"
                  let! second = write (page 2) [ page 0; page 1 ]
                  Expect.isOk second "a page with no entry"

                  match List.ofSeq plotted with
                  | [ onEntry; after ] ->
                      Expect.equal (onEntry |> List.map _.Chronicle) [ None; Some entry ] "the new entry is on its page"
                      Expect.equal (after |> List.map _.Chronicle) [ None; None; None ] "no entry, the pages as given"
                  | other -> failtest $"two plot steps expected, got {other.Length}"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          } ]
