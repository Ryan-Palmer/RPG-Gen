/// Model-written chapter titles (#113): when a page that begins a chapter is titled, what the titler is asked, and the
/// fallback to the code-made name whenever the model gives nothing usable.
module RPGGen.Server.Tests.ChapterTitlesTests

open System
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private fixture = Fixture.story
let private pages = fixture.Pages

/// Chapter II of the canned story begins on page 7 ("After the Vanishing Catch"); page 8 begins none.
let private beginning = pages[7]
let private before = List.take 7 pages

let private answering (words: string) : ChapterTitles.Titler = fun _ _ -> Task.FromResult(Ok words)

let private titledWith (titler: ChapterTitles.Titler) (earlier: Page list) (page: Page) =
    (ChapterTitles.titled titler "The Silver Compass" earlier page).Result

/// The chapter title of a turn's page.
let private titleOf (turned: Shared.Turned) =
    match turned with
    | Shared.Written page -> page.ChapterTitle
    | Shared.DmAsks _
    | Shared.AsksDm _ -> None

[<Tests>]
let tests =
    testList
        "chapter titles (server)"
        [ test "a page that begins a chapter is asked about, with the chapters before it and the pages just before" {
              let earlierTitles, prompt = ChapterTitles.promptFor "The Silver Compass" before beginning |> Option.get

              Expect.equal earlierTitles [ "Cliff Foot" ] "the one chapter before it"
              Expect.stringContains prompt "STORY: The Silver Compass" "the story"
              Expect.stringContains prompt "PLAIN NAME FOR THIS CHAPTER: After the Vanishing Catch" "the code-made name"
              Expect.stringContains prompt "Chapter I: Cliff Foot" "the earlier chapter"

              for earlierPage in List.skip 1 before do
                  Expect.stringContains prompt (earlierPage.Summary.Trim()) $"page {earlierPage.Number}'s summary"

              Expect.stringContains prompt (beginning.Summary.Trim()) "the page's own summary"
              Expect.stringContains prompt (beginning.Narration.Trim().Substring(0, 40)) "and its words"
          }

          test "only the last few pages before it are told, and never a page's events, beat or notebook" {
              let _, prompt = ChapterTitles.promptFor "T" before beginning |> Option.get

              Expect.isFalse
                  (prompt.Contains pages[0].Summary)
                  $"page 0 is more than {ChapterTitles.recentPages} before"

              Expect.isFalse (prompt.Contains(pages[6].Beat.Trim())) "the Resolver's beat stays out"
          }

          test "the opening begins chapter I: asked about, with nothing before it" {
              let earlierTitles, prompt = ChapterTitles.promptFor "The Silver Compass" [] pages[0] |> Option.get

              Expect.isEmpty earlierTitles "none before"
              Expect.isFalse (prompt.Contains "EARLIER CHAPTERS") "no section"
              Expect.stringContains prompt "PLAIN NAME FOR THIS CHAPTER: Cliff Foot" "the starting place"
          }

          test "a page that begins no chapter is not asked about, and keeps no title" {
              Expect.isNone (ChapterTitles.promptFor "T" (List.take 8 pages) pages[8]) "page 8 begins none"
              Expect.isNone (ChapterTitles.promptFor "T" (List.take 3 pages) pages[3]) "nor page 3"

              let page = titledWith (answering "Should Not Be Used") (List.take 8 pages) pages[8]
              Expect.equal page pages[8] "left as it was"
          }

          test "a usable answer is kept on the page, tidied" {
              let page = titledWith (answering "  “The Vanishing Tide.” ") before beginning
              Expect.equal page.ChapterTitle (Some "The Vanishing Tide") "tidied"
              Expect.equal { page with ChapterTitle = None } beginning "nothing else changed"
          }

          test "the code-made name stays when the model fails: an error, an exception, an unusable or a repeated title" {
              let failing: ChapterTitles.Titler = fun _ _ -> Task.FromResult(Error "no answer")
              let throwing: ChapterTitles.Titler = fun _ _ -> failwith "the model fell over"

              for label, titler in
                  [ "an error", failing
                    "an exception", throwing
                    "an empty title", answering "  "
                    "nine words", answering "One two three four five six seven eight nine"
                    "a repeat of an earlier chapter", answering "cliff foot" ] do
                  Expect.isNone (titledWith titler before beginning).ChapterTitle label

              // And the chapter is then named as before.
              let chapters = Chapters.ofPages (before @ [ titledWith failing before beginning ])
              Expect.equal (List.last chapters).Title "After the Vanishing Catch" "the code-made name"
          }

          test "a reader who leaves keeps the written page: the titler runs on the server's own time (#241)" {
              let write _ _ (_: string) (_: unit) (_: CancellationToken) : Task<Result<Shared.Turned, string>> =
                  Task.FromResult(Ok(Shared.Written beginning))

              // The titler sees the server's token, never the reader's, so it answers though the reader has gone.
              let titler: ChapterTitles.Titler =
                  fun _ ct ->
                      Task.FromResult(if ct.IsCancellationRequested then Error "cancelled" else Ok "The Vanishing Tide")

              use left = new CancellationTokenSource()
              left.Cancel()
              let turn = ChapterTitles.turn titler write
              let written = (turn fixture.Header before "we go on" () left.Token).Result
              Expect.equal (written |> Result.map titleOf) (Ok(Some "The Vanishing Tide")) "stored, and titled"
          }

          test "a titler that never answers is given up at its deadline; the page keeps its code-made name (#241)" {
              let hung: ChapterTitles.Titler = fun _ _ -> TaskCompletionSource<Result<string, string>>().Task

              let titling = ChapterTitles.titledWithin (TimeSpan.FromMilliseconds 100.0) hung "T" before beginning
              Expect.isTrue (titling.Wait(TimeSpan.FromSeconds 10.0)) "given up, not waited on for ever"
              Expect.isNone titling.Result.ChapterTitle "the code-made name"
          }

          test "the book shows a page's title for its chapter; a blank one falls back; no chapter moves" {
              let withTitle title =
                  pages
                  |> List.mapi (fun index page -> if index = 7 then { page with ChapterTitle = title } else page)

              let plain = Chapters.ofPages pages
              let titled = Chapters.ofPages (withTitle (Some "The Vanishing Tide"))

              Expect.equal
                  (titled |> List.map _.Title)
                  [ "Cliff Foot"; "The Vanishing Tide" ]
                  "the model's title for II"

              Expect.equal
                  (Chapters.ofPages (withTitle (Some "  ")) |> List.map _.Title)
                  (plain |> List.map _.Title)
                  "blank"

              Expect.equal
                  (titled |> List.map (fun chapter -> chapter.First, chapter.Last))
                  (plain |> List.map (fun chapter -> chapter.First, chapter.Last))
                  "the same breaks"

              // A title on a page that begins no chapter is ignored.
              let stray =
                  pages
                  |> List.mapi (fun index page ->
                      if index = 3 then
                          { page with
                              ChapterTitle = Some "Stray" }
                      else
                          page)

              Expect.equal (Chapters.ofPages stray |> List.map _.Title) (plain |> List.map _.Title) "stray"
          }

          test "the story view and the players' page carry the title" {
              let story: Store.Story =
                  { fixture with
                      Pages =
                          pages
                          |> List.mapi (fun index page ->
                              if index = 7 then
                                  { page with
                                      ChapterTitle = Some "The Vanishing Tide" }
                              else
                                  page) }

              let view = StoryView.ofStory story
              Expect.equal (view.Chapters |> List.map _.Title) [ "Cliff Foot"; "The Vanishing Tide" ] "chapters"
              Expect.equal view.Pages[7].ChapterTitle (Some "The Vanishing Tide") "kept on the page for the players"
              Expect.equal view.Recap.Value.Chapter.Title "The Vanishing Tide" "and in the recap"
          }

          test "the title is part of the page log: it survives a round trip, and an older log reads as none" {
              let page =
                  { beginning with
                      ChapterTitle = Some "The Vanishing Tide" }

              Expect.equal (Json.deserialize<Page>(Json.serialize page)) (Ok page) "round trip"

              Expect.isTrue
                  ((Json.serialize page).Contains("\"ChapterTitle\":\"The Vanishing Tide\""))
                  "named in the log"

              let old = Json.serialize { beginning with ChapterTitle = None }
              Expect.isFalse (old.Contains "ChapterTitle") "None is left out"
              Expect.equal (Json.deserialize<Page> old |> Result.map _.ChapterTitle) (Ok None) "missing reads as None"
          }

          test "a backend's turn and opening are titled once the page is written; an error passes through" {
              let write _ _ (_: string) (_: unit) (_: CancellationToken) : Task<Result<Shared.Turned, string>> =
                  Task.FromResult(Ok(Shared.Written beginning))

              let turn = ChapterTitles.turn (answering "The Vanishing Tide") write
              let result = (turn fixture.Header before "we go on" () CancellationToken.None).Result
              Expect.equal (result |> Result.map titleOf) (Ok(Some "The Vanishing Tide")) "titled"

              let opening =
                  ChapterTitles.opening
                      (answering "Where It Began")
                      (fun (_: string) (_: Sequel.Told) _ (_: unit) (_: CancellationToken) ->
                          Task.FromResult(Ok pages[0]))

              let first = (opening "tale" Sequel.noneTold fixture.Header () CancellationToken.None).Result
              Expect.equal (first |> Result.map _.ChapterTitle) (Ok(Some "Where It Began")) "the opening too"

              let broken =
                  ChapterTitles.turn (answering "x") (fun _ _ _ (_: unit) (_: CancellationToken) ->
                      Task.FromResult(Error "no page"))

              Expect.equal
                  ((broken fixture.Header before "go" () CancellationToken.None).Result)
                  (Error "no page")
                  "passed on"
          }

          test "the fake engine titles chapters in order, by how many came before" {
              let backend = FakeEngine.create "The Silver Compass" pages 0.0

              let opened =
                  (backend.Opening
                      (Backend.FromTale "canned")
                      Sequel.noneTold
                      fixture.Header
                      ignore
                      CancellationToken.None)
                      .Result

              Expect.equal (opened |> Result.map _.ChapterTitle) (Ok(Some FakeEngine.chapterTitles[0])) "chapter I"

              let second = (ChapterTitles.titled FakeEngine.chapterTitler "T" before beginning).Result

              Expect.equal second.ChapterTitle (Some FakeEngine.chapterTitles[1]) "chapter II"
          }

          test "numbers are printed as roman numerals" {
              Expect.equal
                  ([ 1; 2; 4; 9; 14; 40; 90; 1994 ] |> List.map ChapterTitles.roman)
                  [ "I"; "II"; "IV"; "IX"; "XIV"; "XL"; "XC"; "MCMXCIV" ]
                  "roman"
          } ]
