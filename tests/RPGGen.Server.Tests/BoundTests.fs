/// The bound book (Bound.fs): escaping, page order, pictures present and missing, hidden data never printed, the
/// attribution, and the folder export.
module RPGGen.Server.Tests.BoundTests

open System
open System.IO
open System.IO.Compression
open System.Security.Cryptography
open System.Text
open System.Text.RegularExpressions
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private fixture = Fixture.story

let private noPictures: Bound.Binding =
    { Pictures = (fun _ -> None)
      Download = None }

let private bind (story: Store.Story) = Bound.document noPictures (StoryView.ofStory story)

/// The fixture with page `number` changed by `change`.
let private withPageChanged (number: int) (change: Page -> Page) : Store.Story =
    { fixture with
        Pages = fixture.Pages |> List.map (fun page -> if page.Number = number then change page else page) }

/// Run `test` in a fresh story folder in the temp directory holding `files` (relative paths), removed afterwards.
let private inFolder (files: string list) (test: string -> unit) =
    let folder = Path.Combine(Path.GetTempPath(), "rpggen-bound-" + Guid.NewGuid().ToString("N"))

    try
        for relative in files do
            let path = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar))
            Directory.CreateDirectory(Path.GetDirectoryName path |> string) |> ignore
            File.WriteAllBytes(path, Encoding.ASCII.GetBytes $"bytes of {relative}")

        test folder
    finally
        if Directory.Exists folder then
            Directory.Delete(folder, true)

/// The HTML between `id="from"` and the next section, for checks on one part of the book.
let private section (id: string) (html: string) =
    let start = html.IndexOf $"id=\"{id}\""
    Expect.isGreaterThanOrEqual start 0 $"section {id} is in the book"
    let next = html.IndexOf("<section", start)
    if next < 0 then html.Substring start else html.Substring(start, next - start)

let private count (needle: string) (html: string) = Regex.Matches(html, Regex.Escape needle).Count

[<Tests>]
let tests =
    testList
        "bound book"
        [ test "model text is escaped wherever it lands: action, narration, title, dice reasons" {
              let story =
                  { withPageChanged 3 (fun page ->
                        { page with
                            Input = "<script>alert(\"input\")</script>"
                            Narration = "Tom & <b>Jerry</b>'s \"fight\"\n\nA second <i>paragraph</i>."
                            Summary = "<img src=x onerror=alert(1)>"
                            Rolls = [ Refused(CharacterId "mira", "<iframe src=evil>") ] }) with
                      Header =
                          { fixture.Header with
                              Title = "The <Silver> \"Compass\"" } }

              let html = bind story
              Expect.isFalse (html.Contains "<script>alert") "no injected script"
              Expect.isFalse (html.Contains "<b>Jerry") "no injected bold"
              Expect.isFalse (html.Contains "<img src=x") "no injected image"
              Expect.isFalse (html.Contains "<iframe") "no injected frame from a dice reason"
              Expect.isFalse (html.Contains "<Silver>") "no markup from the title"
              Expect.stringContains html "&lt;script&gt;alert(&quot;input&quot;)&lt;/script&gt;" "the action, escaped"

              Expect.stringContains
                  html
                  "Tom &amp; &lt;b&gt;Jerry&lt;/b&gt;&#39;s &quot;fight&quot;"
                  "the narration, escaped"

              Expect.stringContains html "<title>The &lt;Silver&gt; &quot;Compass&quot;</title>" "the title, escaped"
              Expect.stringContains html "&lt;iframe src=evil&gt;" "the dice reason, escaped"
              Expect.equal (count "<script>" html) 1 "only the book's own script"
              Expect.equal (count "<p>" (section "page-3" html)) 2 "two paragraphs from the blank line"
          }

          test "title page, contents, every page in order, then the company and the colophon" {
              let html = bind fixture

              let order =
                  [ "title"; "contents" ]
                  @ (fixture.Pages |> List.map (fun page -> $"page-{page.Number}"))
                  @ [ "company"; "colophon" ]
                  |> List.map (fun id -> html.IndexOf $"id=\"{id}\"")

              Expect.isTrue (order |> List.forall (fun index -> index > 0)) "every part is there"
              Expect.equal order (List.sort order) "in book order"

              let contents = section "contents" html

              let links = Regex.Matches(contents, "href=\"#(page-\\d+)\"") |> Seq.map _.Groups[1].Value |> Seq.toList

              Expect.equal
                  links
                  (fixture.Pages |> List.map (fun page -> $"page-{page.Number}"))
                  "the contents list every page in order"

              Expect.stringContains contents (fixture.Pages[3].Input |> Bound.escape) "an entry is titled by the action"
              Expect.stringContains (section "page-3" html) "Plate III." "plates are numbered in roman"
          }

          test "the title page names the party and the day the tale was begun; the attribution is at the back" {
              let html = bind fixture
              let title = section "title" html
              Expect.stringContains title "The Silver Compass" "the title"
              Expect.stringContains title "Being the adventures of Mira and Bram" "the party"
              Expect.stringContains title "Begun 8 December 2026" "the date, in English whatever the machine's culture"
              let colophon = section "colophon" html
              Expect.stringContains colophon "System Reference Document 5.2.1" "the SRD"
              Expect.stringContains colophon "Wizards of the Coast LLC" "its author"
              Expect.stringContains colophon "https://creativecommons.org/licenses/by/4.0/legalcode" "its licence"
          }

          test "dice become marginal notes beside their page's narration" {
              let html = bind fixture
              let page = section "page-6" html
              Expect.stringContains page "class=\"marginalia\"" "the dice are in the margin"
              Expect.stringContains page "Bram</span>, attacks" "who rolled, then what"
              Expect.stringContains page "against AC 10" "against what"
              Expect.stringContains page "Hit, 7 damage." "the verdict"
              Expect.isFalse ((section "page-1" html).Contains "marginalia") "no margin notes without dice"
          }

          test "a link between two steps reads as words, never as a roll of 0 (#262)" {
              let bram = CharacterId "bram"

              let html =
                  withPageChanged 3 (fun page ->
                      { page with
                          Rolls =
                              [ Chained(bram, StepLink.Helps, StepOutcome.Worked)
                                Chained(bram, StepLink.Needs, StepOutcome.Failed) ] })
                  |> bind
                  |> section "page-3"

              Expect.stringContains html "the step before worked, so this is easier." "the link"
              Expect.stringContains html "the step before failed, so this is not tried." "the step not tried"
              Expect.isFalse (html.Contains "= 0") "no dice line"
          }

          test "a contest reads 'vs', not 'against vs'" {
              let roll total =
                  { Faces = [ total - 2 ]
                    Kept = total - 2
                    Modifier = 2
                    Total = total
                    Advantage = Normal }

              let story =
                  withPageChanged 2 (fun page ->
                      { page with
                          Rolls = [ Contested(CharacterId "mira", roll 16, CharacterId "bram", roll 12, true) ] })

              let page = section "page-2" (bind story)

              Expect.stringContains
                  page
                  "Mira</span>, against Bram: 14 +2 = 16 vs 12. <span class=\"verdict\">Wins.</span>"
                  "the contest note"

              Expect.isFalse (page.Contains "against vs") "no doubled word"
          }

          test "pictures on disk are shown; missing, torn-out and unsafe ones are not" {
              let story =
                  { fixture with
                      Pages =
                          fixture.Pages
                          |> List.map (fun page ->
                              match page.Number with
                              | 0 -> { page with Image = Some "pages/0.png" }
                              | 3 -> { page with Image = Some "pages/3.png" }
                              | 4 ->
                                  { page with
                                      Image = Some "../outside.png" }
                              | 5 -> { page with Image = Some "pages/5.png" } // not on disk
                              | 6 ->
                                  { page with
                                      Image = Some "C:/pages/6.png" }
                              | _ -> page) }

              // "../outside.png" exists, beside the story folder.
              inFolder
                  [ "story/pages/0.png"; "story/pages/3.png"; "outside.png"; "story/portraits/mira.png" ]
                  (fun root ->
                      let folder = Path.Combine(root, "story")
                      let portraitOf (CharacterId id) = Some $"portraits/{id}.png" // Bram's is not drawn

                      let html =
                          Bound.document
                              { Pictures = Bound.onDisk folder (Bound.servedSource "silver-compass")
                                Download = None }
                              (StoryView.ofStoryWith portraitOf story)

                      Expect.stringContains
                          (section "title" html)
                          "src=\"/story-files/silver-compass/pages/0.png\""
                          "the frontispiece"

                      Expect.stringContains
                          (section "page-3" html)
                          "src=\"/story-files/silver-compass/pages/3.png\""
                          "a drawn plate"

                      for number in [ 4; 5; 6 ] do
                          let page = section $"page-{number}" html
                          Expect.isFalse (page.Contains "<img") $"page {number} shows no picture"

                      Expect.isFalse (html.Contains "outside.png") "a path out of the folder is never used"

                      Expect.isFalse
                          ((section "page-0" html).Contains "<img")
                          "the opening page's plate is the frontispiece, not repeated"

                      Expect.stringContains (section "page-5" html) "Plate not engraved" "an undrawn plate says so"

                      let company = section "company" html

                      Expect.stringContains
                          company
                          "Saving throws: </span>Dexterity, Intelligence"
                          "Mira's saves named"

                      Expect.stringContains
                          company
                          "src=\"/story-files/silver-compass/portraits/mira.png\""
                          "Mira's portrait"

                      Expect.equal (count "<img" company) 1 "Bram, undrawn, has a cameo instead"
                      Expect.equal (count "<img" html) 3 "frontispiece, one plate, one portrait")
          }

          test "plain picture paths only" {
              Expect.equal (Bound.plainPath "pages/3.png") (Some "pages/3.png") "a page plate"
              Expect.equal (Bound.plainPath "portraits/old-tam.png") (Some "portraits/old-tam.png") "a portrait"

              for path in
                  [ "../x.png"
                    "/pages/3.png"
                    "C:/x.png"
                    "pages\\3.png"
                    "pages//3.png"
                    "pages/3.jsonl"
                    "https://x/y.png"
                    "" ] do
                  Expect.isNone (Bound.plainPath path) $"'{path}' refused"
          }

          test "the DM's notebook, hidden exits, beats, ops and picture prompts are never printed" {
              let last = List.last fixture.Pages
              let notebook, notebookLines = Fixture.hiddenNotebook "secret-in-the-notebook"

              let story =
                  { fixture with
                      Pages =
                          fixture.Pages
                          @ [ { last with
                                  Number = last.Number + 1
                                  Plotted = Some notebook
                                  Events =
                                      [ NotebookUpdated notebook
                                        ExitAdded(
                                            LocationId "cliff-foot",
                                            { To = LocationId "old-ferry-landing"
                                              Label = "secret-hidden-stair"
                                              Tags = set [ "hidden" ] }
                                        ) ]
                                  Requested = [ SetFact("secret-fact-key", "secret-fact-value") ]
                                  FirstOps = Some [ AddLore "secret-first-lore" ]
                                  Beat = "secret-beat"
                                  ImagePrompt = Some "secret-image-prompt"
                                  Image = Some "pages/9.png"
                                  Timings = Map [ "secret-stage", 1.0 ] } ] }

              let html = bind story
              Expect.stringContains html "id=\"page-9\"" "the page itself is bound"

              for secret in
                  notebookLines
                  @ [ "secret-hidden-stair"
                      "secret-fact"
                      "secret-first-lore"
                      "secret-beat"
                      "secret-image-prompt"
                      "secret-stage" ] do
                  Expect.isFalse (html.Contains secret) $"'{secret}' is not in the book"
          }

          test "the served book's one script is the one the policy allows" {
              let html = Bound.served (Path.GetTempPath()) (StoryView.ofStory fixture)
              let script = Regex.Match(html, "<script>(.*?)</script>", RegexOptions.Singleline).Groups[1].Value
              let hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes script))
              Expect.stringContains Bound.policy $"script-src 'sha256-{hash}'" "the policy names the script's hash"
              Expect.stringContains html "href=\"/api/stories/silver-compass/book.zip\"" "the folder export is offered"
          }

          test "the folder export holds the book and the pictures it shows, never the log" {
              let story = withPageChanged 3 (fun page -> { page with Image = Some "pages/3.png" })

              inFolder
                  [ "pages/3.png"; "pages/7.png"; "portraits/mira.png"; "pages.jsonl"; "story.json" ]
                  (fun folder ->
                      let portraitOf (CharacterId id) = if id = "mira" then Some $"portraits/{id}.png" else None
                      let bytes = Bound.zip folder (StoryView.ofStoryWith portraitOf story)
                      use archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read)
                      let entries = archive.Entries |> Seq.map _.FullName |> Seq.sort |> Seq.toList

                      Expect.equal
                          entries
                          [ "silver-compass/book.html"
                            "silver-compass/pages/3.png"
                            "silver-compass/portraits/mira.png" ]
                          "the book and the two pictures it shows; not the unshown plate, not the log"

                      let entry = archive.GetEntry "silver-compass/book.html" |> Option.ofObj |> Option.get
                      use reader = new StreamReader(entry.Open())
                      let html = reader.ReadToEnd()
                      Expect.stringContains html "src=\"pages/3.png\"" "pictures by their path beside the book"
                      Expect.isFalse (html.Contains "/story-files/") "no server addresses in the saved book"
                      Expect.isFalse (html.Contains "book.zip") "no download link inside the download")
          } ]
