/// The story store on disk: story.json + pages.jsonl per story folder.
module RPGGen.Server.Tests.StoreTests

open System
open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Tests

/// A story header; `created` orders the stories in `list`.
let private header (id: string) (created: DateTimeOffset) : StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = id
      Title = $"title of {id}"
      Seed = 7UL
      Created = created
      Parent = None
      Style = None
      Difficulty = None
      Follows = None }

/// The least a page needs: a number and some narration to tell pages apart.
let private page (number: int) : Page =
    { Blank.page number with
        Input = (if number = 0 then "" else $"input {number}")
        Beat = $"beat {number}"
        Summary = $"summary {number}"
        Narration = $"narration of page {number}"
        Timings = Map.ofList [ "narrate", float number ] }

/// A drawn picture of page `number`.
let private drawn (number: int) (image: string) (prompt: string) : Store.Picture =
    { Number = number
      Image = image
      ImagePrompt = prompt
      Timings = Map [ "picture", 15.0 ] }

/// Run `test` against a fresh stories folder in the temp directory, removed afterwards.
let private withStories (test: Store.StoriesRoot -> unit) =
    use folder = new Fixture.Stories()
    test folder.Root

let private day (number: int) = DateTimeOffset(2026, 12, number, 0, 0, 0, TimeSpan.Zero)

/// Create a story that must not exist yet.
let private create stories (story: StoryHeader) = Expect.wantOk (Store.create stories story) $"created {story.Id}"

/// Add a page that must be stored.
let private append stories (id: string) (page: Page) =
    Expect.wantOk (Store.append stories id page) $"stored page {page.Number}"

[<Tests>]
let tests =
    testList
        "store"
        [ test
              "a header's art style preset: omitted when None, and a story.json from before presets reads as None (#10)" {
              let plain = header "plain" (day 1)
              Expect.isFalse ((Json.serialize plain).Contains "Style") "None is omitted"

              let styled =
                  { plain with
                      Style = Some "watercolour" }

              Expect.equal (Json.deserialize<StoryHeader>(Json.serialize styled)) (Ok styled) "round-trips"

              let old =
                  """{"LogVersion":1,"Id":"old","Title":"An old tale","Seed":7,"Created":"2026-12-08T10:00:00+00:00"}"""

              Expect.equal (Json.deserialize<StoryHeader> old |> Result.map _.Style) (Ok None) "no field: None"
          }

          test
              "a header's difficulty (#154): stored by name, omitted when None, and missing in an old story.json reads None" {
              let plain = header "plain" (day 1)
              Expect.isFalse ((Json.serialize plain).Contains "Difficulty") "None is omitted"

              let gentle =
                  { plain with
                      Difficulty = Some StoryDifficulty.Gentle }

              Expect.stringContains (Json.serialize gentle) "\"Difficulty\":\"Gentle\"" "by name"
              Expect.equal (Json.deserialize<StoryHeader>(Json.serialize gentle)) (Ok gentle) "round-trips"

              let old =
                  """{"LogVersion":1,"Id":"old","Title":"An old tale","Seed":7,"Created":"2026-12-08T10:00:00+00:00"}"""

              let read = Json.deserialize<StoryHeader> old |> Result.map _.Difficulty
              Expect.equal read (Ok None) "no field: None"
              Expect.equal (Encounter.tierFor None) High "which reads as hard"
          }

          test "create, append and load round-trip the header and pages" {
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

          test "a story with pages whose story.json does not read is told of, never only gone (#594)" {
              withStories (fun stories ->
                  let whole, damaged, missing =
                      header "whole" (day 1), header "damaged" (day 2), header "missing" (day 3)

                  for story in [ whole; damaged; missing ] do
                      create stories story
                      append stories story.Id (page 0)

                  let headerOf (story: StoryHeader) = Path.Combine(Store.folder stories story.Id, "story.json")
                  // As a blue screen leaves a file: its length, and nothing in it.
                  File.WriteAllBytes(headerOf damaged, Array.zeroCreate 150)
                  File.Delete(headerOf missing)
                  Directory.CreateDirectory(Store.folder stories "not-a-story") |> ignore

                  Expect.equal (Store.list stories) [ whole ] "the shelves"

                  Expect.equal
                      (Store.unlisted stories |> List.sortBy _.Folder)
                      [ { Folder = "damaged"
                          Reason = "its story.json is damaged (its pages are still in its folder)" }
                        { Folder = "missing"
                          Reason = "its story.json is missing or cannot be read (its pages are still in its folder)" } ]
                      "the two others, and why"

                  let why = Expect.wantError (Store.load stories damaged.Id) "it does not open"
                  Expect.stringContains (why.Split('\n')[0]) "its story.json is damaged" "in plain words first")
          }

          test "a story whose pages are gone is told of; one whose opening was interrupted is not (#594)" {
              withStories (fun stories ->
                  let pagesOf (id: string) = Path.Combine(Store.folder stories id, "pages.jsonl")

                  for id in [ "nuls"; "emptied"; "interrupted"; "half-an-opening" ] do
                      create stories (header id (day 1))

                  // As a blue screen leaves it.
                  File.WriteAllBytes(pagesOf "nuls", Array.zeroCreate 400)
                  File.WriteAllText(pagesOf "emptied", "")
                  File.WriteAllText(Path.Combine(Store.folder stories "emptied", "voice.jsonl"), "")
                  File.WriteAllText(pagesOf "half-an-opening", (Json.serialize (page 0)).Substring(0, 30))

                  Expect.isEmpty (Store.list stories) "none can be opened"

                  Expect.equal
                      (Store.unlisted stories |> List.sortBy _.Folder)
                      [ for folder in [ "emptied"; "nuls" ] ->
                            { Folder = folder
                              Reason = "its pages.jsonl holds no whole page any more" } ]
                      "the two that had pages")
          }

          test "a damaged line among the pages is told in plain words, with its number (#594)" {
              withStories (fun stories ->
                  let story = header "broken" (day 1)
                  create stories story
                  let line = Json.serialize (page 0)

                  File.WriteAllText(
                      Path.Combine(Store.folder stories story.Id, "pages.jsonl"),
                      $"{line}\n{line.Substring(0, 30)}\n{line}\n"
                  )

                  let why = Expect.wantError (Store.load stories story.Id) "it does not open"

                  Expect.stringStarts
                      why
                      "the story cannot be opened: line 2 of its pages.jsonl is damaged"
                      "first line"

                  Expect.isFalse ((why.Split('\n')[0]).Contains "BytePosition") "the parser's words come after")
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

                  File.WriteAllText(
                      Path.Combine(Store.folder stories torn.Id, "pages.jsonl"),
                      (Json.serialize (page 0)).Substring(0, 30)
                  )

                  Expect.equal (Store.list stories) [ opened ] "only the story with a page"

                  Expect.isTrue
                      (Directory.Exists(Store.folder stories interrupted.Id))
                      "the interrupted story's folder stays"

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
                      using
                          (new FileStream(pagesFile + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
                          (fun _ -> Store.tearOut stories story.Id)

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

                  let loaded =
                      Expect.wantOk
                          (Store.loadWith (RPGGen.Engine.Log.text >> reports.Add) stories story.Id)
                          "the story still loads"

                  Expect.equal loaded.Pages [ page 0; page 1 ] "the whole pages"
                  Expect.equal reports.Count 1 "the torn line is reported once"
                  Expect.stringContains reports[0] story.Id "the report names the story"

                  append stories story.Id (page 2)
                  let reportsAfter = Collections.Generic.List<string>()

                  let after =
                      Expect.wantOk
                          (Store.loadWith (RPGGen.Engine.Log.text >> reportsAfter.Add) stories story.Id)
                          "the story loads"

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

                  let loaded =
                      Expect.wantOk
                          (Store.loadWith (RPGGen.Engine.Log.text >> reports.Add) stories story.Id)
                          "the story loads"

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

                  let loaded =
                      Expect.wantOk
                          (Store.loadWith (RPGGen.Engine.Log.text >> reports.Add) stories story.Id)
                          "the story loads"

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
                  Expect.wantOk (Store.discard stories story.Id) "discarded"
                  Expect.isError (Store.load stories story.Id) "gone"
                  Expect.isEmpty (Store.list stories) "not listed"
                  Expect.wantOk (Store.discard stories story.Id) "a missing one is fine")
          }

          test "discard never removes a story with a page: a page shown is never thrown away (#241)" {
              withStories (fun stories ->
                  let story = header "shown" (day 1)
                  create stories story
                  append stories story.Id (page 0)
                  Expect.isError (Store.discard stories story.Id) "refused"
                  Expect.wantOk (Store.load stories story.Id) "the story is kept" |> ignore)
          }

          test "only ids of the shape Store gives are story ids" {
              let made = Store.newStoryId "The Silver Compass!" (day 9)
              Expect.isTrue (Store.isStoryId made) made

              Expect.isTrue
                  (Store.isStoryId (Store.newStoryId (String.replicate 30 "a long title ") (day 9)))
                  "a long title is cut"

              for bad in
                  [ ""; ".."; "../x"; "a/b"; @"a\b"; "Upper"; "a--b"; "-a"; "a b"; "c:"; String.replicate 121 "a" ] do
                  Expect.isFalse (Store.isStoryId bad) bad
          }

          test "tearOut and load need a story.json, and their errors name no path" {
              withStories (fun stories ->
                  // A folder with pages but no header is not a story.
                  let notStory = Store.folder stories "not-a-story"
                  Directory.CreateDirectory notStory |> ignore
                  File.WriteAllLines(Path.Combine(notStory, "pages.jsonl"), [ "one"; "two" ])

                  let root = Path.GetTempPath()

                  for outcome in
                      [ Store.tearOut stories "not-a-story"
                        Store.tearOut stories "missing"
                        Store.tearOut stories "../x" ] do
                      match outcome with
                      | Ok() -> failtest "torn out"
                      | Error error ->
                          Expect.isFalse (error.Contains root || error.Contains "\\" || error.Contains "/") error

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

                  let make id =
                      { header id now with
                          Title = "The Silver Compass" }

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
          }

          test "a recorded picture joins its page on load; pages.jsonl is not touched" {
              withStories (fun stories ->
                  create stories (header "pictured" (day 1))
                  [ 0..2 ] |> List.iter (page >> append stories "pictured")
                  let pagesFile = Path.Combine(Store.folder stories "pictured", "pages.jsonl")
                  let pagesBefore = File.ReadAllText pagesFile

                  Expect.wantOk
                      (Store.appendPicture stories "pictured" (drawn 1 "pages/1.png" "A wide shot."))
                      "recorded"

                  Expect.equal (File.ReadAllText pagesFile) pagesBefore "the page log is append-only"
                  let loaded = Expect.wantOk (Store.load stories "pictured") "loads"
                  let pictured = loaded.Pages[1]
                  Expect.equal pictured.Image (Some "pages/1.png") "the picture's path"
                  Expect.equal pictured.ImagePrompt (Some "A wide shot.") "its prompt"
                  Expect.equal (pictured.Timings.TryFind "picture") (Some 15.0) "its timing"
                  Expect.equal (pictured.Timings.TryFind "narrate") (Some 1.0) "beside the page's own"
                  Expect.equal loaded.Pages[0] (page 0) "the other pages as stored"
                  Expect.equal loaded.Pages[2] (page 2) "the other pages as stored")
          }

          test "the latest picture of a page wins; a bad line, or a picture with no page, is skipped" {
              withStories (fun stories ->
                  create stories (header "redrawn" (day 1))
                  [ 0..1 ] |> List.iter (page >> append stories "redrawn")
                  Expect.wantOk (Store.appendPicture stories "redrawn" (drawn 1 "pages/1.png" "first")) "first"
                  Expect.wantOk (Store.appendPicture stories "redrawn" (drawn 1 "pages/1.png" "second")) "second"
                  Expect.wantOk (Store.appendPicture stories "redrawn" (drawn 7 "pages/7.png" "no such page")) "orphan"

                  File.AppendAllText(
                      Path.Combine(Store.folder stories "redrawn", "pictures.jsonl"),
                      "{\"Number\":0,\"Ima"
                  )

                  let loaded = Expect.wantOk (Store.load stories "redrawn") "a cut-off line never costs the story"
                  Expect.equal loaded.Pages[1].ImagePrompt (Some "second") "the latest drawing"
                  Expect.equal loaded.Pages[0] (page 0) "the cut-off line is skipped"
                  Expect.equal loaded.Pages.Length 2 "no page made up for the orphan")
          }

          test "a page stored with its picture (before pictures.jsonl) keeps it" {
              withStories (fun stories ->
                  create stories (header "older" (day 1))
                  append stories "older" (page 0)

                  append
                      stories
                      "older"
                      { page 1 with
                          Image = Some "pages/1.png"
                          ImagePrompt = Some "old" }

                  let loaded = Expect.wantOk (Store.load stories "older") "loads with no pictures.jsonl"
                  Expect.equal loaded.Pages[1].Image (Some "pages/1.png") "its own picture")
          }

          test "after a tear-out only the pictures of remaining pages are kept" {
              withStories (fun stories ->
                  create stories (header "torn" (day 1))
                  [ 0..2 ] |> List.iter (page >> append stories "torn")

                  for number in [ 0..2 ] do
                      Expect.wantOk
                          (Store.appendPicture stories "torn" (drawn number $"pages/{number}.png" $"shot {number}"))
                          "recorded"

                  Expect.wantOk (Store.tearOut stories "torn") "torn out"
                  // Page 2 written again: until its own picture is drawn it has none, never the torn page's.
                  append
                      stories
                      "torn"
                      { page 2 with
                          Narration = "another page 2" }

                  let loaded = Expect.wantOk (Store.load stories "torn") "loads"

                  Expect.equal
                      (loaded.Pages |> List.map _.Image)
                      [ Some "pages/0.png"; Some "pages/1.png"; None ]
                      "only kept pictures"

                  create stories (header "plain" (day 2))
                  [ 0..1 ] |> List.iter (page >> append stories "plain")
                  Expect.wantOk (Store.tearOut stories "plain") "nothing to forget is fine"

                  Expect.isFalse
                      (File.Exists(Path.Combine(Store.folder stories "plain", "pictures.jsonl")))
                      "and makes no file")
          }

          test "a torn last picture line is left out on load and cut off by the next picture, as pages are" {
              withStories (fun stories ->
                  create stories (header "torn-picture" (day 1))
                  [ 0..2 ] |> List.iter (page >> append stories "torn-picture")
                  let file = Path.Combine(Store.folder stories "torn-picture", "pictures.jsonl")
                  Expect.wantOk (Store.appendPicture stories "torn-picture" (drawn 1 "pages/1.png" "one")) "recorded"
                  File.AppendAllText(file, "{\"Number\":2,\"Ima") // a write cut short
                  let loaded = Expect.wantOk (Store.load stories "torn-picture") "the story loads"

                  Expect.equal
                      (loaded.Pages |> List.map _.Image)
                      [ None; Some "pages/1.png"; None ]
                      "the torn line is left out"

                  Expect.wantOk (Store.appendPicture stories "torn-picture" (drawn 2 "pages/2.png" "two")) "recorded"

                  Expect.equal
                      (File.ReadAllText file)
                      (String.concat
                          ""
                          [ for picture in [ drawn 1 "pages/1.png" "one"; drawn 2 "pages/2.png" "two" ] ->
                                Json.serialize picture + "\n" ])
                      "exactly the whole lines: the torn one cut off, the new one after"

                  // An unended last line that is a whole picture is kept and gets its newline.
                  File.WriteAllText(file, Json.serialize (drawn 0 "pages/0.png" "zero"))
                  Expect.wantOk (Store.appendPicture stories "torn-picture" (drawn 1 "pages/1.png" "one")) "recorded"
                  let reloaded = Expect.wantOk (Store.load stories "torn-picture") "loads"

                  Expect.equal
                      (reloaded.Pages |> List.map _.Image)
                      [ Some "pages/0.png"; Some "pages/1.png"; None ]
                      "both kept")
          }

          test "a fork copies pages 0..n, their picture lines and the pictures they use, and links to its parent" {
              withStories (fun stories ->
                  create stories (header "parent" (day 1))
                  [ 0..3 ] |> List.iter (page >> append stories "parent")
                  let parentFolder = Store.folder stories "parent"

                  for number in [ 0..3 ] do
                      Expect.wantOk
                          (Store.appendPicture stories "parent" (drawn number $"pages/{number}.png" $"shot {number}"))
                          "recorded"

                      Directory.CreateDirectory(Path.Combine(parentFolder, "pages")) |> ignore
                      File.WriteAllText(Path.Combine(parentFolder, "pages", $"{number}.png"), $"picture {number}")

                  let before = File.ReadAllText(Path.Combine(parentFolder, "pages.jsonl"))
                  let forked = Expect.wantOk (Store.fork stories "parent" 1 9UL (day 5)) "forked"
                  Expect.notEqual forked.Id "parent" "a new id"
                  Expect.equal forked.Title "title of parent, another telling" "the title"
                  Expect.equal forked.Parent (Some { Story = "parent"; Page = 1 }) "linked to the parent and the page"
                  Expect.equal forked.Seed 9UL "the seed given"

                  let child = Expect.wantOk (Store.load stories forked.Id) "the fork loads"
                  Expect.equal child.Header.Parent forked.Parent "the link is stored"
                  Expect.equal (child.Pages |> List.map _.Number) [ 0; 1 ] "pages 0..1"

                  Expect.equal
                      (child.Pages |> List.map _.Narration)
                      [ "narration of page 0"; "narration of page 1" ]
                      "the parent's text"

                  Expect.equal
                      (child.Pages |> List.map _.Image)
                      [ Some "pages/0.png"; Some "pages/1.png" ]
                      "their pictures"

                  let childFolder = Store.folder stories forked.Id
                  Expect.isTrue (File.Exists(Path.Combine(childFolder, "pages", "1.png"))) "page 1's picture copied"

                  Expect.isFalse
                      (File.Exists(Path.Combine(childFolder, "pages", "2.png")))
                      "later pictures left behind"

                  Expect.equal
                      (File.ReadAllLines(Path.Combine(childFolder, "pictures.jsonl")).Length)
                      2
                      "two picture lines"

                  Expect.equal
                      (File.ReadAllText(Path.Combine(parentFolder, "pages.jsonl")))
                      before
                      "the parent is untouched"

                  Expect.equal (Store.list stories |> List.length) 2 "both in the library"

                  // The fork is its own story: a page appended to it never reaches the parent.
                  append stories forked.Id (page 2)

                  Expect.equal
                      (Expect.wantOk (Store.load stories "parent") "parent loads").Pages.Length
                      4
                      "parent still has four")
          }

          test "a fork of a page that does not exist, or of no story, is an Error and writes nothing" {
              withStories (fun stories ->
                  create stories (header "short" (day 1))
                  append stories "short" (page 0)
                  Expect.isError (Store.fork stories "short" 1 1UL (day 2)) "past the last page"
                  Expect.isError (Store.fork stories "short" -1 1UL (day 2)) "before the first"
                  Expect.isError (Store.fork stories "nobody" 0 1UL (day 2)) "no such story"

                  Expect.equal
                      (Directory.GetDirectories(
                          string (
                              match stories with
                              | Store.StoriesRoot root -> root
                          )
                       )
                       |> Array.length)
                      1
                      "only the parent's folder")
          }

          test "the tear-out rewrite of pictures.jsonl goes through a temp file and leaves none behind" {
              withStories (fun stories ->
                  create stories (header "rewritten" (day 1))
                  [ 0..2 ] |> List.iter (page >> append stories "rewritten")
                  let folder = Store.folder stories "rewritten"

                  for number in [ 0..2 ] do
                      Expect.wantOk
                          (Store.appendPicture
                              stories
                              "rewritten"
                              (drawn number $"pages/{number}.png" $"shot {number}"))
                          "recorded"

                  // A stale temp file from a crash is overwritten, not read.
                  File.WriteAllText(Path.Combine(folder, "pictures.jsonl.tmp"), "junk")
                  Expect.wantOk (Store.tearOut stories "rewritten") "torn out"
                  Expect.isFalse (File.Exists(Path.Combine(folder, "pictures.jsonl.tmp"))) "no temp file left"

                  Expect.equal
                      (File.ReadAllText(Path.Combine(folder, "pictures.jsonl")))
                      (String.concat
                          ""
                          [ for number in [ 0..1 ] ->
                                Json.serialize (drawn number $"pages/{number}.png" $"shot {number}") + "\n" ])
                      "the kept lines, each ended")
          }

          test "a fork or a tear-out taken mid-fight keeps the fight exactly as it stood on that page" {
              withStories (fun stories ->
                  let mira, wolf = CharacterId "mira", CharacterId "wolf"

                  let fight =
                      { Round = 1
                        Order =
                          [ { Id = mira
                              Side = PartySide
                              Initiative = 15
                              Zone = None }
                            { Id = wolf
                              Side = FoeSide
                              Initiative = 11
                              Zone = Some Far } ]
                        Timers = []
                        StartedOnPage = 1
                        Fled = None
                        Edges = None }

                  let round number events =
                      { page number with
                          Round = Some number
                          Events = events }

                  let pages =
                      [ { page 0 with
                            Events = [ StoryBegan(Evolve.emptyBible, LocationId "shore") ] }
                        { round 1 [ FightBegan fight ] with
                            Defaulted = Some [ mira ] }
                        round
                            2
                            [ RoundBegan 2
                              ZoneChanged(wolf, Close)
                              RoundTimerSet
                                  { Who = wolf
                                    Condition = Prone
                                    EndsAfterRound = 3 } ]
                        round 3 [ RoundBegan 3; DeathSaveRolled(mira, { Successes = 1; Failures = 1 }) ]
                        { page 4 with
                            Events = [ FightEnded FightEnd.Won ] } ]

                  create stories (header "brawl" (day 1))
                  pages |> List.iter (append stories "brawl")

                  let worldAt count = Evolve.ofPages (List.take count pages)
                  let parent = Expect.wantOk (Store.load stories "brawl") "the parent loads"
                  Expect.equal parent.Pages pages "every round page reads back as written"
                  Expect.isNone (Evolve.ofPages parent.Pages).Combat "the fight is over at the end"

                  let forked = Expect.wantOk (Store.fork stories "brawl" 3 9UL (day 2)) "forked at round 3"
                  let fork = Expect.wantOk (Store.load stories forked.Id) "the fork loads"
                  Expect.equal (Evolve.ofPages fork.Pages) (worldAt 4) "the fork's world is the parent's at page 3"
                  Expect.isSome (Evolve.ofPages fork.Pages).Combat "mid-fight"

                  Expect.wantOk (Store.tearOut stories "brawl") "the ending torn out"
                  let torn = Expect.wantOk (Store.load stories "brawl") "the parent loads again"
                  Expect.equal (Evolve.ofPages torn.Pages) (worldAt 4) "back to round 3, the tally and the timer kept"

                  Expect.wantOk (Store.tearOut stories "brawl") "round 3 torn out"
                  let back = Evolve.ofPages (Expect.wantOk (Store.load stories "brawl") "loads").Pages
                  Expect.equal back (worldAt 3) "back to round 2"

                  Expect.isNone (back.Characters.TryFind mira |> Option.bind _.DeathSaves) "no tally before round 3")
          }

          // A frozen log written before the combat events (#95): a real smoke run of 8 Dec, copied verbatim (only
          // story.json's id was changed to the folder's name). New fields are options, so it must load unchanged.
          test "a story log from before combat rounds still loads, folds and writes back without the new keys" {
              let fixtures = Store.StoriesRoot(Path.Combine(RPGGen.Server.Program.repoRoot, "tests", "old-logs"))
              let story = Expect.wantOk (Store.load fixtures "pre-combat") "the old log loads"
              Expect.equal story.Pages.Length 9 "every page"
              let world = Evolve.ofPages story.Pages
              Expect.isNone world.Combat "no fight"

              Expect.isNonEmpty
                  (world.Characters.Values |> Seq.filter (fun character -> character.Kind = NonPlayer))
                  "it has NPCs"

              let worlds =
                  story.Pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty |> List.tail

              for before, after in List.pairwise worlds do
                  Expect.isEmpty (Invariants.check before after) "no broken invariants"

              for index in 1 .. story.Pages.Length - 1 do
                  Expect.isEmpty
                      (Invariants.checkPage worlds[index - 1] story.Pages[index])
                      $"no broken page invariants on page {index}"

              for page in story.Pages do
                  let line = Json.serialize page

                  for key in [ "\"Round\":"; "\"Defaulted\":" ] do
                      Expect.isFalse (line.Contains key) $"page {page.Number} writes back without {key}"

                  // (StatBlock is already a field of the CreateCharacter op, so look at the created sheets only.)
                  for event in page.Events do
                      match event with
                      | CharacterCreated character ->
                          Expect.isFalse
                              ((Json.serialize character).Contains "\"StatBlock\":")
                              $"{character.Name} writes back without a stat block"
                      | _ -> ()
          }

          test "an old story in copper goes on in gold: loaded, played, forked and torn (#329)" {
              withStories (fun stories ->
                  let id = "pre-combat"
                  let source = Path.Combine(RPGGen.Server.Program.repoRoot, "tests", "old-logs", id)
                  let target = Store.folder stories id
                  Directory.CreateDirectory target |> ignore

                  for file in Directory.GetFiles source do
                      File.Copy(file, Path.Combine(target, Path.GetFileName file))

                  let mira = CharacterId "mira"

                  let purse (id: string) =
                      let story = Expect.wantOk (Store.load stories id) "loads"
                      (Evolve.ofPages story.Pages).Characters[mira].Purse

                  let paying number gold =
                      { page number with
                          Events = [ GoldChanged(mira, gold) ] }

                  // A page of the old build: 4 gp and 2 sp paid.
                  let old = (Json.serialize (paying 9 -4)).Replace("\"gold\":-4", "\"cp\":-420")
                  Expect.stringContains old "\"cp\":-420" "in copper"
                  File.AppendAllText(Path.Combine(target, "pages.jsonl"), old + "\n")
                  Expect.equal (purse id) 4 "8, less the 4 whole gold of what was paid"

                  append stories id (paying 10 -1)
                  append stories id (paying 11 -2)
                  Expect.equal (purse id) 1 "old lines and new ones, each in its own unit"
                  let forked = Expect.wantOk (Store.fork stories id 10 2UL (day 24)) "forked"
                  Expect.equal (purse forked.Id) 3 "a fork copies both"
                  Expect.wantOk (Store.tearOut stories id) "torn"
                  Expect.wantOk (Store.tearOut stories id) "torn again"
                  Expect.equal (purse id) 4 "back to the old last page"

                  let lines = File.ReadAllText(Path.Combine(target, "pages.jsonl"))
                  Expect.stringContains lines "\"cp\":-420" "the old line is kept as it was")
          } ]
