/// The story store on disk: story.json + pages.jsonl per story folder.
module RPGGen.Server.Tests.StoreTests

open System
open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// A story header; `created` orders the stories in `list`.
let private header (id: string) (created: DateTimeOffset) : StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = id
      Title = $"title of {id}"
      Seed = 7UL
      Created = created }

/// The least a page needs: a number and some narration to tell pages apart.
let private page (number: int) : Page =
    { Number = number
      Input = (if number = 0 then "" else $"input {number}")
      Actions = []
      Rolls = []
      Requested = []
      Rejected = []
      Repaired = false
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
      Timings = Map.ofList [ "narrate", float number ] }

/// Run `test` against a fresh stories folder in the temp directory, removed afterwards.
let private withStories (test: Store.StoriesRoot -> unit) =
    let root = Path.Combine(Path.GetTempPath(), "rpggen-server-store-" + Guid.NewGuid().ToString("N"))

    try
        test (Store.StoriesRoot root)
    finally
        if Directory.Exists root then
            Directory.Delete(root, true)

let private day (number: int) = DateTimeOffset(2026, 12, number, 0, 0, 0, TimeSpan.Zero)

[<Tests>]
let tests =
    testList
        "store"
        [ test "create, append and load round-trip the header and pages" {
              withStories (fun stories ->
                  let story = header "round-trip" (day 1)
                  let pages = [ page 0; page 1; page 2 ]
                  Store.create stories story
                  pages |> List.iter (Store.append stories story.Id)

                  let loaded = Expect.wantOk (Store.load stories story.Id) "the story loads"
                  Expect.equal loaded.Header story "same header"
                  Expect.equal loaded.Pages pages "same pages, in order")
          }

          test "a freshly created story loads with no pages" {
              withStories (fun stories ->
                  let story = header "empty" (day 1)
                  Store.create stories story
                  let loaded = Expect.wantOk (Store.load stories story.Id) "the story loads"
                  Expect.isEmpty loaded.Pages "no pages yet")
          }

          test "list returns headers newest first and skips a folder with a garbage story.json" {
              withStories (fun stories ->
                  // Created out of order, and folder-name order (a, b, c) is neither newest- nor oldest-first.
                  let middle = header "a-middle" (day 2)
                  let newest = header "b-newest" (day 3)
                  let oldest = header "c-oldest" (day 1)
                  [ newest; oldest; middle ] |> List.iter (Store.create stories)

                  let garbage = Store.folder stories "d-garbage"
                  Directory.CreateDirectory garbage |> ignore
                  File.WriteAllText(Path.Combine(garbage, "story.json"), "this is not { json")
                  Directory.CreateDirectory(Store.folder stories "e-no-header") |> ignore

                  Expect.equal (Store.list stories) [ newest; middle; oldest ] "newest first, garbage skipped")
          }

          test "list of a missing stories folder is empty" {
              withStories (fun stories -> Expect.isEmpty (Store.list stories) "no folder, no stories")
          }

          test "tearOut refuses on an opening-only story and keeps the page" {
              withStories (fun stories ->
                  let story = header "opening-only" (day 1)
                  Store.create stories story
                  Store.append stories story.Id (page 0)

                  Expect.isError (Store.tearOut stories story.Id) "the opening page stays"
                  let loaded = Expect.wantOk (Store.load stories story.Id) "the story loads"
                  Expect.equal loaded.Pages [ page 0 ] "the opening page is still there")
          }

          test "tearOut removes exactly the last page" {
              withStories (fun stories ->
                  let story = header "three-pages" (day 1)
                  Store.create stories story
                  [ page 0; page 1; page 2 ] |> List.iter (Store.append stories story.Id)

                  Expect.isOk (Store.tearOut stories story.Id) "the last page comes out"
                  let loaded = Expect.wantOk (Store.load stories story.Id) "the story loads"
                  Expect.equal loaded.Pages [ page 0; page 1 ] "the first two pages remain"

                  Store.append stories story.Id (page 2)
                  let again = Expect.wantOk (Store.load stories story.Id) "the story loads after a new page"
                  Expect.equal again.Pages [ page 0; page 1; page 2 ] "appending after a tear-out continues the log")
          }

          test "discard removes a story whose opening failed, and a missing one is fine" {
              withStories (fun stories ->
                  let story = header "failed-opening" (day 1)
                  Store.create stories story
                  Store.discard stories story.Id
                  Expect.isError (Store.load stories story.Id) "gone"
                  Expect.isEmpty (Store.list stories) "not listed"
                  Store.discard stories story.Id)
          }

          test "load of a missing story is an Error" {
              withStories (fun stories ->
                  Expect.isError (Store.load stories "no-such-story") "a missing id does not load")
          } ]
