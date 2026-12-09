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

/// Create a story that must not exist yet.
let private create stories (story: StoryHeader) =
    Expect.wantOk (Store.create stories story) $"created {story.Id}"

/// Add a page that must be stored.
let private append stories (id: string) (page: Page) =
    Expect.wantOk (Store.append stories id page) $"stored page {page.Number}"

[<Tests>]
let tests =
    testList
        "store"
        [ test "create, append and load round-trip the header and pages" {
              withStories (fun stories ->
                  let story = header "round-trip" (day 1)
                  let pages = [ page 0; page 1; page 2 ]
                  create stories story
                  pages |> List.iter (append stories story.Id)

                  let loaded = Expect.wantOk (Store.load stories story.Id) "the story loads"
                  Expect.equal loaded.Header story "same header"
                  Expect.equal loaded.Pages pages "same pages, in order")
          }

          test "a freshly created story loads with no pages" {
              withStories (fun stories ->
                  let story = header "empty" (day 1)
                  create stories story
                  let loaded = Expect.wantOk (Store.load stories story.Id) "the story loads"
                  Expect.isEmpty loaded.Pages "no pages yet")
          }

          test "list returns headers newest first and skips a folder with a garbage story.json" {
              withStories (fun stories ->
                  // Created out of order, and folder-name order (a, b, c) is neither newest- nor oldest-first.
                  let middle = header "a-middle" (day 2)
                  let newest = header "b-newest" (day 3)
                  let oldest = header "c-oldest" (day 1)
                  for story in [ newest; oldest; middle ] do
                      create stories story
                      append stories story.Id (page 0)

                  let garbage = Store.folder stories "d-garbage"
                  Directory.CreateDirectory garbage |> ignore
                  File.WriteAllText(Path.Combine(garbage, "story.json"), "this is not { json")
                  Directory.CreateDirectory(Store.folder stories "e-no-header") |> ignore

                  Expect.equal (Store.list stories) [ newest; middle; oldest ] "newest first, garbage skipped")
          }

          test "list leaves out a story whose opening never got stored, and keeps its folder (#75)" {
              withStories (fun stories ->
                  let opened = header "opened" (day 1)
                  create stories opened
                  append stories opened.Id (page 0)

                  // Interrupted before the opening was stored: a header and an empty log.
                  let interrupted = header "interrupted" (day 2)
                  create stories interrupted

                  // Interrupted while the opening was being written: only half a page.
                  let torn = header "torn-opening" (day 3)
                  create stories torn
                  File.WriteAllText(Path.Combine(Store.folder stories torn.Id, "pages.jsonl"), (Json.serialize (page 0)).Substring(0, 30))

                  Expect.equal (Store.list stories) [ opened ] "only the story with a page"
                  Expect.isTrue (Directory.Exists(Store.folder stories interrupted.Id)) "the interrupted story's folder stays"
                  Expect.isTrue (Directory.Exists(Store.folder stories torn.Id)) "so does the torn one's"

                  // Its opening stored after all (another server still writing it): it is listed.
                  append stories interrupted.Id (page 0)
                  Expect.equal (Store.list stories) [ interrupted; opened ] "listed once it has a page")
          }

          test "list of a missing stories folder is empty" {
              withStories (fun stories -> Expect.isEmpty (Store.list stories) "no folder, no stories")
          }

          test "tearOut refuses on an opening-only story and keeps the page" {
              withStories (fun stories ->
                  let story = header "opening-only" (day 1)
                  create stories story
                  append stories story.Id (page 0)

                  Expect.isError (Store.tearOut stories story.Id) "the opening page stays"
                  let loaded = Expect.wantOk (Store.load stories story.Id) "the story loads"
                  Expect.equal loaded.Pages [ page 0 ] "the opening page is still there")
          }

          test "tearOut removes exactly the last page" {
              withStories (fun stories ->
                  let story = header "three-pages" (day 1)
                  create stories story
                  [ page 0; page 1; page 2 ] |> List.iter (append stories story.Id)

                  Expect.isOk (Store.tearOut stories story.Id) "the last page comes out"
                  let loaded = Expect.wantOk (Store.load stories story.Id) "the story loads"
                  Expect.equal loaded.Pages [ page 0; page 1 ] "the first two pages remain"

                  append stories story.Id (page 2)
                  let again = Expect.wantOk (Store.load stories story.Id) "the story loads after a new page"
                  Expect.equal again.Pages [ page 0; page 1; page 2 ] "appending after a tear-out continues the log")
          }

          test "tearOut writes the log with \n line endings, like append (#73)" {
              withStories (fun stories ->
                  let story = header "line-endings" (day 1)
                  create stories story
                  [ page 0; page 1; page 2 ] |> List.iter (append stories story.Id)

                  Expect.isOk (Store.tearOut stories story.Id) "torn out"
                  let pagesFile = Path.Combine(Store.folder stories story.Id, "pages.jsonl")
                  let text = File.ReadAllText pagesFile
                  Expect.isFalse (text.Contains "\r") "no \r in the log"
                  Expect.isTrue (text.EndsWith "\n") "the last page ends in a newline"
                  Expect.isFalse (File.Exists(pagesFile + ".tmp")) "no temp file left behind")
          }

          test "a tear-out whose write fails leaves the log as it was (#73)" {
              withStories (fun stories ->
                  let story = header "failed-tear-out" (day 1)
                  create stories story
                  [ page 0; page 1; page 2 ] |> List.iter (append stories story.Id)
                  let pagesFile = Path.Combine(Store.folder stories story.Id, "pages.jsonl")
                  let before = File.ReadAllBytes pagesFile

                  // The temp file held by someone else: the tear-out cannot write it.
                  let failed =
                      using (new FileStream(pagesFile + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None)) (fun _ ->
                          Store.tearOut stories story.Id)

                  match failed with
                  | Ok() -> failtest "torn out without writing"
                  | Error error -> Expect.isFalse (error.Contains(Path.GetTempPath()) || error.Contains "\\") error

                  Expect.equal (File.ReadAllBytes pagesFile) before "the log is byte for byte as it was"
                  let loaded = Expect.wantOk (Store.load stories story.Id) "the story loads"
                  Expect.equal loaded.Pages [ page 0; page 1; page 2 ] "every page is still there"

                  // Once the temp file is free again (a stale one from the failure is overwritten), the tear-out works.
                  Expect.isOk (Store.tearOut stories story.Id) "torn out"
                  let after = Expect.wantOk (Store.load stories story.Id) "the story loads"
                  Expect.equal after.Pages [ page 0; page 1 ] "the last page is gone")
          }

          test "a torn last line is left out and reported, and the next append cuts it off (#74)" {
              withStories (fun stories ->
                  let story = header "torn-tail" (day 1)
                  create stories story
                  [ page 0; page 1 ] |> List.iter (append stories story.Id)
                  let pagesFile = Path.Combine(Store.folder stories story.Id, "pages.jsonl")
                  // Half of page 2, as a write cut short leaves it: no closing brace, no newline.
                  let half = (Json.serialize (page 2)).Substring(0, 40)
                  File.AppendAllText(pagesFile, half)

                  let reports = Collections.Generic.List<string>()
                  let loaded = Expect.wantOk (Store.loadWith reports.Add stories story.Id) "the story still loads"
                  Expect.equal loaded.Pages [ page 0; page 1 ] "the whole pages"
                  Expect.equal reports.Count 1 "the torn line is reported once"
                  Expect.stringContains reports[0] story.Id "the report names the story"

                  append stories story.Id (page 2)
                  let reportsAfter = Collections.Generic.List<string>()
                  let after = Expect.wantOk (Store.loadWith reportsAfter.Add stories story.Id) "the story loads"
                  Expect.equal after.Pages [ page 0; page 1; page 2 ] "the new page follows the whole ones"
                  Expect.isEmpty reportsAfter "nothing torn now"
                  Expect.isFalse ((File.ReadAllText pagesFile).Contains(half + "{")) "the half page is gone")
          }

          test "an unended last line that is a whole page is a page, and the next append ends it (#74)" {
              withStories (fun stories ->
                  let story = header "unended" (day 1)
                  create stories story
                  append stories story.Id (page 0)
                  let pagesFile = Path.Combine(Store.folder stories story.Id, "pages.jsonl")
                  File.AppendAllText(pagesFile, Json.serialize (page 1))

                  let reports = Collections.Generic.List<string>()
                  let loaded = Expect.wantOk (Store.loadWith reports.Add stories story.Id) "the story loads"
                  Expect.equal loaded.Pages [ page 0; page 1 ] "the unended page counts"
                  Expect.isEmpty reports "nothing torn"

                  append stories story.Id (page 2)
                  let after = Expect.wantOk (Store.load stories story.Id) "the story loads"
                  Expect.equal after.Pages [ page 0; page 1; page 2 ] "the unended page got its newline")
          }

          test "a bad line that ends in a newline is an Error, last or in the middle (#74)" {
              withStories (fun stories ->
                  let story = header "bad-line" (day 1)
                  create stories story
                  append stories story.Id (page 0)
                  let pagesFile = Path.Combine(Store.folder stories story.Id, "pages.jsonl")
                  File.AppendAllText(pagesFile, "{ not a page\n")
                  Expect.isError (Store.loadWith ignore stories story.Id) "a bad last line with its newline"

                  append stories story.Id (page 1)
                  Expect.isError (Store.loadWith ignore stories story.Id) "a bad line in the middle")
          }

          test "a tear-out with a torn last line tears out the last whole page and drops the torn line (#74)" {
              withStories (fun stories ->
                  let story = header "torn-tear-out" (day 1)
                  create stories story
                  [ page 0; page 1; page 2 ] |> List.iter (append stories story.Id)
                  let pagesFile = Path.Combine(Store.folder stories story.Id, "pages.jsonl")
                  File.AppendAllText(pagesFile, "{\"Number\":3,\"Inp")

                  Expect.isOk (Store.tearOut stories story.Id) "torn out"
                  let reports = Collections.Generic.List<string>()
                  let loaded = Expect.wantOk (Store.loadWith reports.Add stories story.Id) "the story loads"
                  Expect.equal loaded.Pages [ page 0; page 1 ] "page 2 is torn out"
                  Expect.isEmpty reports "the torn line went with the rewrite")
          }

          test "a log written with \r\n by an older build loads, and appends continue it (#74)" {
              withStories (fun stories ->
                  let story = header "crlf" (day 1)
                  create stories story
                  let pagesFile = Path.Combine(Store.folder stories story.Id, "pages.jsonl")
                  File.WriteAllText(pagesFile, Json.serialize (page 0) + "\r\n" + Json.serialize (page 1) + "\r\n")
                  append stories story.Id (page 2)
                  let loaded = Expect.wantOk (Store.load stories story.Id) "the story loads"
                  Expect.equal loaded.Pages [ page 0; page 1; page 2 ] "every page")
          }

          test "discard removes a story whose opening failed, and a missing one is fine" {
              withStories (fun stories ->
                  let story = header "failed-opening" (day 1)
                  create stories story
                  Store.discard stories story.Id
                  Expect.isError (Store.load stories story.Id) "gone"
                  Expect.isEmpty (Store.list stories) "not listed"
                  Store.discard stories story.Id)
          }

          test "only ids of the shape Store gives are story ids" {
              let made = Store.newStoryId "The Silver Compass!" (day 9)
              Expect.isTrue (Store.isStoryId made) made
              Expect.isTrue (Store.isStoryId (Store.newStoryId (String.replicate 30 "a long title ") (day 9))) "a long title is cut"

              for bad in [ ""; ".."; "../x"; "a/b"; @"a\b"; "Upper"; "a--b"; "-a"; "a b"; "c:"; String.replicate 121 "a" ] do
                  Expect.isFalse (Store.isStoryId bad) bad
          }

          test "tearOut and load need a story.json, and their errors name no path" {
              withStories (fun stories ->
                  // A folder with pages but no header is not a story.
                  let notStory = Store.folder stories "not-a-story"
                  Directory.CreateDirectory notStory |> ignore
                  File.WriteAllLines(Path.Combine(notStory, "pages.jsonl"), [ "one"; "two" ])

                  let root = Path.GetTempPath()

                  for outcome in [ Store.tearOut stories "not-a-story"; Store.tearOut stories "missing"; Store.tearOut stories "../x" ] do
                      match outcome with
                      | Ok() -> failtest "torn out"
                      | Error error -> Expect.isFalse (error.Contains root || error.Contains "\\" || error.Contains "/") error

                  Expect.equal (File.ReadAllLines(Path.Combine(notStory, "pages.jsonl"))).Length 2 "nothing torn out"

                  // A header with no pages file: the read fails without naming the path.
                  let story = header "no-pages" (day 1)
                  create stories story
                  File.Delete(Path.Combine(Store.folder stories story.Id, "pages.jsonl"))

                  for outcome in [ Store.tearOut stories story.Id; Store.load stories story.Id |> Result.map ignore ] do
                      match outcome with
                      | Ok() -> failtest "read a missing file"
                      | Error error -> Expect.isFalse (error.Contains root || error.Contains "\\") error)
          }

          test "creating an existing story fails and leaves it untouched" {
              withStories (fun stories ->
                  let story = header "taken" (day 1)
                  create stories story
                  append stories story.Id (page 0)

                  Expect.isError (Store.create stories { story with Title = "another" }) "the id is taken"
                  let loaded = Expect.wantOk (Store.load stories story.Id) "the story loads"
                  Expect.equal loaded.Header story "same header"
                  Expect.equal loaded.Pages [ page 0 ] "its page is still there")
          }

          test "two stories begun in the same second get distinct ids" {
              withStories (fun stories ->
                  let now = DateTimeOffset(2026, 12, 9, 10, 15, 0, TimeSpan.FromHours 5.0)
                  let baseId = Store.newStoryId "The Silver Compass" now
                  Expect.equal baseId "20261209-051500-the-silver-compass" "the stamp is UTC"
                  let make id = { header id now with Title = "The Silver Compass" }
                  let first = Expect.wantOk (Store.createUnique stories make baseId) "the first"
                  append stories first.Id (page 0)
                  let second = Expect.wantOk (Store.createUnique stories make baseId) "the second"
                  Expect.equal first.Id baseId "the first gets the plain id"
                  Expect.equal second.Id $"{baseId}-2" "the second a suffix"
                  let kept = Expect.wantOk (Store.load stories first.Id) "the first still loads"
                  Expect.equal kept.Pages [ page 0 ] "and keeps its page")
          }

          test "append needs a story and its error names no path" {
              withStories (fun stories ->
                  // A folder that is not a story gets no pages file.
                  let notStory = Store.folder stories "not-a-story"
                  Directory.CreateDirectory notStory |> ignore

                  match Store.append stories "not-a-story" (page 1) with
                  | Ok() -> failtest "stored into a folder with no story.json"
                  | Error error -> Expect.isFalse (error.Contains(Path.GetTempPath())) error

                  Expect.isFalse (File.Exists(Path.Combine(notStory, "pages.jsonl"))) "nothing written"

                  // pages.jsonl locked by someone else: the write fails without naming the path.
                  let story = header "locked" (day 1)
                  create stories story
                  let pagesFile = Path.Combine(Store.folder stories story.Id, "pages.jsonl")

                  let failed =
                      using (new FileStream(pagesFile, FileMode.Open, FileAccess.Read, FileShare.None)) (fun _ ->
                          Store.append stories story.Id (page 0))

                  match failed with
                  | Ok() -> failtest "stored into a locked file"
                  | Error error -> Expect.isFalse (error.Contains(Path.GetTempPath()) || error.Contains "\\") error)
          }

          test "load of a missing story is an Error" {
              withStories (fun stories ->
                  Expect.isError (Store.load stories "no-such-story") "a missing id does not load")
          } ]
