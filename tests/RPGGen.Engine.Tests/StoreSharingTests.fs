/// Store's readers and writers on Windows (#141): a read at the wrong moment never loses a page, fails a tear-out
/// half-way, or makes a story unreadable. On Linux nothing blocks, so these pass there without proving much.
module RPGGen.Engine.Tests.StoreSharingTests

open System
open System.IO
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private header (id: string) : StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = id
      Title = id
      Seed = 1UL
      Created = DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero)
      Parent = None
      Style = None
      Difficulty = None
      Follows = None }

let private page (number: int) : Page =
    { Number = number
      Input = (if number = 0 then "" else $"input {number}")
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = []
      Beat = $"beat {number}"
      Summary = $"summary {number}"
      Narration = $"narration of page {number}"
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private aside (number: int) : Aside =
    { Question = $"question on page {number}"
      Answer = $"answer on page {number}"
      Requested = []
      Rejected = []
      Events = [] }

let private entry (through: int) : Chronicle =
    { From = 0
      ThesePages = $"pages 0 to {through} told"
      WholeStory = $"the story to page {through}" }

/// The DM's notebook after page `number` (#30), told apart by its note.
let private notebook (number: int) : DmNotebook =
    { DmNotebook.Empty with
        Pending = [ Meanwhile $"plan after page {number}" ] }

let private storyId = "shared"

/// A story of `count` pages in a fresh stories folder, each page with an aside and a notebook line (#30) and the last
/// with a chronicle entry,
/// handed to `test` with the story folder; removed afterwards.
let private withStory (count: int) (test: Store.StoriesRoot -> string -> unit) =
    let root = Path.Combine(Path.GetTempPath(), "rpggen-store-sharing-" + Guid.NewGuid().ToString("N"))
    let stories = Store.StoriesRoot root

    try
        Expect.wantOk (Store.create stories (header storyId)) "created"

        for number in 0 .. count - 1 do
            Expect.wantOk (Store.append stories storyId (page number)) $"page {number} stored"
            Expect.wantOk (Store.appendAside stories storyId number (aside number)) $"aside {number} recorded"
            Expect.wantOk (Store.appendPlot stories storyId number (notebook number) []) $"notebook {number} recorded"

        Expect.wantOk (Store.appendChronicle stories storyId (count - 1) (entry (count - 1))) "chronicle recorded"
        test stories (Store.folder stories storyId)
    finally
        if Directory.Exists root then
            Directory.Delete(root, true)

/// Open `path` as File.ReadAllText does (reading, shared only for reading: an editor, a virus scanner, or Store's
/// readers before #141) on another thread, and close it after `milliseconds`. Returns once it is open, with the task
/// that ends when it is closed.
let private holdForAMoment (milliseconds: int) (path: string) =
    use opened = new ManualResetEventSlim()

    let closed =
        Task.Run(fun () ->
            use stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)
            opened.Set()
            Thread.Sleep milliseconds)

    Expect.isTrue (opened.Wait(TimeSpan.FromSeconds 5.0)) $"{Path.GetFileName path} held open"
    closed

/// Open `path` as Store's appendLine does (reading and writing, shared only for reading), held until disposed.
let private openAsAppending (path: string) =
    new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read)

let private loaded stories = Expect.wantOk (Store.load stories storyId) "the story loads"

[<Tests>]
let tests =
    testList
        "store sharing (#141)"
        [ test "a picture or recording is written whole, moved in while a reader holds the old one (#240)" {
              withStory 1 (fun _ folder ->
                  let path = Path.Combine(folder, "pages", "1.png")
                  Store.writeWhole path [| 1uy; 2uy |]
                  let closed = holdForAMoment 150 path
                  Store.writeWhole path [| 3uy; 4uy; 5uy |]
                  closed.Wait()
                  Expect.equal (File.ReadAllBytes path) [| 3uy; 4uy; 5uy |] "the new bytes, the move tried again"
                  Expect.isFalse (File.Exists(path + ".part")) "no part file left"

                  // A write that fails leaves the old file whole.
                  Directory.CreateDirectory(path + ".part") |> ignore
                  Expect.throws (fun () -> Store.writeWhole path [| 6uy |]) "the write fails"
                  Expect.equal (File.ReadAllBytes path) [| 3uy; 4uy; 5uy |] "the old file is untouched")
          }

          test "only a whole PNG counts as drawn: a missing, 0-byte or cut-short one does not (#240)" {
              withStory 1 (fun _ folder ->
                  let start = [| 0x89uy; 0x50uy; 0x4Euy; 0x47uy; 0x0Duy; 0x0Auy; 0x1Auy; 0x0Auy |]

                  let finish = [| 0uy; 0uy; 0uy; 0uy; 0x49uy; 0x45uy; 0x4Euy; 0x44uy; 0xAEuy; 0x42uy; 0x60uy; 0x82uy |]

                  let whole = Array.concat [ start; Array.create 40 7uy; finish ]
                  let path = Path.Combine(folder, "cover.png")
                  Expect.isFalse (Store.isWholePng path) "missing"
                  File.WriteAllBytes(path, [||])
                  Expect.isFalse (Store.isWholePng path) "0 bytes"
                  File.WriteAllBytes(path, whole[.. whole.Length - 4])
                  Expect.isFalse (Store.isWholePng path) "cut short"
                  File.WriteAllBytes(path, whole)
                  Expect.isTrue (Store.isWholePng path) "whole")
          }

          test "a chronicle line that does not read is reported on load and kept by a tear-out (#240)" {
              withStory 3 (fun stories folder ->
                  let path = Path.Combine(folder, "chronicle.jsonl")
                  let unreadable = """{"Number":0,"Chronicle":"a shape this build does not know"}"""
                  File.WriteAllText(path, unreadable + "\n" + File.ReadAllText path)
                  let reported = Collections.Concurrent.ConcurrentQueue<string>()

                  let story =
                      Expect.wantOk (Store.loadWith (Log.text >> reported.Enqueue) stories storyId) "the story loads"

                  Expect.isSome story.Pages[2].Chronicle "the readable entry is on its page"
                  Expect.exists reported (fun line -> line.Contains "chronicle.jsonl line 1") "the bad line is told"
                  Expect.wantOk (Store.tearOut stories storyId) "torn out"
                  Expect.equal (File.ReadAllLines path) [| unreadable |] "kept as written; the torn page's entry went")
          }

          test "a side file locked for longer than a read waits costs no page: it is logged (#240)" {
              withStory 3 (fun stories folder ->
                  // Shut out every reader, as a backup or a virus scanner might, while the page is stored.
                  use held =
                      new FileStream(
                          Path.Combine(folder, "chronicle.jsonl"),
                          FileMode.Open,
                          FileAccess.Read,
                          FileShare.None
                      )

                  let logged = Collections.Concurrent.ConcurrentQueue<string>()

                  Expect.wantOk
                      (Store.appendWith (Log.text >> logged.Enqueue) stories storyId (page 3))
                      "the page is stored"

                  held.Dispose()
                  Expect.equal (loaded stories).Pages.Length 4 "four pages"

                  if OperatingSystem.IsWindows() then
                      Expect.exists logged (fun line -> line.Contains "chronicle.jsonl cannot be read") "logged")
          }

          test "discard keeps a story whose pages.jsonl cannot be read just now (#240)" {
              withStory 1 (fun stories folder ->
                  let bare = header "bare"
                  Expect.wantOk (Store.create stories bare) "a story with no page yet"
                  let pages = Path.Combine(Store.folder stories bare.Id, "pages.jsonl")

                  do
                      use _ = new FileStream(pages, FileMode.Open, FileAccess.Read, FileShare.None)

                      if OperatingSystem.IsWindows() then
                          match Store.discard stories bare.Id with
                          | Ok() -> failtest "a log that cannot be read may hold a page"
                          | Error error -> Expect.stringContains error "cannot be read" "kept, and why"

                  Expect.isTrue
                      (Directory.Exists(Store.folder stories bare.Id) || not (OperatingSystem.IsWindows()))
                      "kept"

                  Expect.wantOk (Store.discard stories bare.Id) "discarded once it reads as empty"
                  Expect.isTrue (Directory.Exists folder) "the other story is untouched")
          }

          test "a page is stored while another reader holds pages.jsonl for a moment" {
              withStory 3 (fun stories folder ->
                  let closed = holdForAMoment 150 (Path.Combine(folder, "pages.jsonl"))
                  Expect.wantOk (Store.append stories storyId (page 3)) "the page is stored, not lost"
                  closed.Wait()
                  Expect.equal (loaded stories).Pages.Length 4 "four pages")
          }

          test "a story loads, with its pictures and asides, while each of its files is being appended to" {
              withStory 3 (fun stories folder ->
                  let picture: Store.Picture =
                      { Number = 2
                        Image = "pages/2.png"
                        ImagePrompt = "a prompt"
                        Timings = Map.empty }

                  Expect.wantOk (Store.appendPicture stories storyId picture) "picture recorded"

                  let held =
                      [ "pages.jsonl"; "pictures.jsonl"; "asides.jsonl"; "chronicle.jsonl"; "notebook.jsonl" ]
                      |> List.map (fun name -> openAsAppending (Path.Combine(folder, name)))

                  try
                      let story = loaded stories
                      Expect.equal story.Pages.Length 3 "every page"
                      Expect.equal story.Pages[2].Image (Some "pages/2.png") "the picture is read, not empty"
                      Expect.isSome story.Pages[1].Asides "the asides are read, not empty"
                      Expect.isSome story.Pages[2].Chronicle "the chronicle is read, not empty"
                      Expect.equal story.World.Notebook (notebook 2) "the notebook is read, not empty"
                      Expect.equal (Store.list stories |> List.map _.Id) [ storyId ] "the library lists it"
                  finally
                      held |> List.iter _.Dispose())
          }

          test "a tear-out goes through while another reader holds each of its files for a moment" {
              withStory 4 (fun stories folder ->
                  let closed =
                      [ "pages.jsonl"; "asides.jsonl"; "chronicle.jsonl"; "notebook.jsonl" ]
                      |> List.map (fun name -> holdForAMoment 150 (Path.Combine(folder, name)))

                  Expect.wantOk (Store.tearOut stories storyId) "torn out"
                  closed |> List.iter _.Wait()
                  let story = loaded stories
                  Expect.equal story.Pages.Length 3 "the last page is gone"
                  Expect.isSome story.Pages[2].Asides "the kept pages keep their asides"
                  Expect.equal story.World.Notebook (notebook 2) "the DM's plan is back where it stood before the page"

                  Expect.isFalse
                      (File.ReadAllText(Path.Combine(folder, "asides.jsonl")).Contains "page 3")
                      "the torn page's aside is gone")
          }

          test "a tear-out that fails part-way leaves every file as it was" {
              withStory 4 (fun stories folder ->
                  let files = [ "pages.jsonl"; "asides.jsonl"; "chronicle.jsonl"; "notebook.jsonl" ]
                  let before = files |> List.map (fun name -> File.ReadAllText(Path.Combine(folder, name)))
                  // The pages' temp file cannot be written: pages.jsonl is rewritten first (#240), so nothing changes.
                  Directory.CreateDirectory(Path.Combine(folder, "pages.jsonl.tmp")) |> ignore
                  Expect.isError (Store.tearOut stories storyId) "the tear-out fails"
                  let after = files |> List.map (fun name -> File.ReadAllText(Path.Combine(folder, name)))
                  Expect.equal after before "pages, answers, chronicle and notebook are as they were"
                  let story = loaded stories
                  Expect.equal story.Pages.Length 4 "the page is kept"
                  Expect.isSome story.Pages[3].Asides "with its answers"
                  Expect.isSome story.Pages[3].Chronicle "and its chronicle entry"
                  Expect.equal story.Pages[3].Plotted (Some(notebook 3)) "and its notebook")
          }

          test "turns and tear-outs on one thread while another loads the story and lists the library" {
              withStory 2 (fun stories _ ->
                  use stop = new CancellationTokenSource()
                  // The writes start only once the reader has loaded once, so the two overlap on any machine (a fast
                  // Linux runner finished all 80 writes before the reader's first load).
                  use reading = new ManualResetEventSlim(false)

                  let reads =
                      Task.Run(fun () ->
                          Seq.initInfinite id
                          |> Seq.takeWhile (fun index -> index = 0 || not stop.IsCancellationRequested)
                          |> Seq.map (fun _ ->
                              Store.list stories |> ignore
                              let read = Store.load stories storyId |> Result.map ignore
                              reading.Set()
                              read)
                          |> Seq.toList)

                  Expect.isTrue (reading.Wait(TimeSpan.FromSeconds 10.0)) "the reader started"

                  let written =
                      [ 0..79 ]
                      |> List.map (fun step ->
                          let pages = (loaded stories).Pages.Length

                          if step % 4 = 3 then
                              Store.tearOut stories storyId
                          else
                              Store.append stories storyId (page pages)
                              |> Result.bind (fun () -> Store.appendAside stories storyId pages (aside pages)))

                  stop.Cancel()
                  let loads = reads.Result
                  Expect.isNonEmpty loads "some loads ran"
                  Expect.equal (written |> List.filter _.IsError) [] "every append and tear-out went through"
                  Expect.equal (loads |> List.filter _.IsError) [] "every load read the story")
          } ]
