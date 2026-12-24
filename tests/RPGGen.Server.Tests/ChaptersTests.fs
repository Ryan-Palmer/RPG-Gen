/// Chapters (#39): breaks and titles decided by code from the log, in the story view and the bound book.
module RPGGen.Server.Tests.ChaptersTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server
open RPGGen.Core.Chapters

let private fixture = Fixture.story

/// `pages` with one more page after the last, carrying `events` (and the last page's words).
let private withPage (events: Event list) (pages: Page list) : Page list =
    let last = List.last pages

    pages
    @ [ { last with
            Number = last.Number + 1
            Input = $"page {last.Number + 1}"
            Round = None
            Events = events } ]

let private plainPages count pages = List.replicate count () |> List.fold (fun pages () -> withPage [] pages) pages

/// A new place, named `name`, and the party's move to it.
let private arrive (id: string) (name: string) (pages: Page list) =
    let world = Evolve.ofPages pages

    let place =
        { world.Locations[world.PartyLocation] with
            Id = LocationId id
            Name = name
            Exits = [] }

    withPage [ LocationCreated place; PartyMoved(LocationId id, world.Party) ] pages

/// The fixture's opening, then the fake engine's three round pages (a fight won), as FakeFightTests makes them.
let private fightAfter (pages: Page list) =
    [ "Wolves! Mira draws her sword"
      "Mira strikes the grey wolf again"
      "Mira finishes the scarred wolf" ]
    |> List.fold
        (fun (pages: Page list) input ->
            match FakeFight.next (Evolve.ofPages pages) pages.Length input with
            | Some(Ok page) -> pages @ [ page ]
            | Some(Error reason) -> failwith reason
            | None -> failwith $"no fight page for {input}")
        pages

/// The bound book's section for page `number`, from its opening tag.
let private spreadOf (number: int) (html: string) =
    let start = html.LastIndexOf("<section", html.IndexOf $"id=\"page-{number}\"")
    html.Substring(start, html.IndexOf("</section>", start) - start)

let private brief (chapters: ChapterView list) =
    chapters |> List.map (fun chapter -> chapter.First, chapter.Last, chapter.Title)

[<Tests>]
let tests =
    testList
        "chapters"
        [ test
              "the canned story: chapter I where it starts; the move on page 1 is too soon; the quest done on page 6 ends it" {
              Expect.equal
                  (brief (ofPages fixture.Pages))
                  [ 0, 6, "Cliff Foot"; 7, 8, "After the Vanishing Catch" ]
                  "two chapters"

              Expect.equal (ofPages fixture.Pages |> List.map _.Number) [ 1; 2 ] "numbered from one"
          }

          test "no pages, no chapters; the opening alone is chapter I" {
              Expect.isEmpty (ofPages []) "none"
              Expect.equal (brief (ofPages [ fixture.Pages.Head ])) [ 0, 0, "Cliff Foot" ] "the opening"
          }

          test "a page begins a chapter or not by the pages up to it: every shorter story agrees with the whole" {
              let pages =
                  fixture.Pages |> arrive "salt-mill" "The Salt Mill" |> plainPages 3 |> fightAfter |> plainPages 2

              let whole = ofPages pages

              for count in 1 .. pages.Length do
                  let prefix = List.take count pages
                  let lastNumber = (List.last prefix).Number

                  let expected =
                      whole
                      |> List.filter (fun chapter -> chapter.First <= lastNumber)
                      |> List.map (fun chapter -> chapter.Number, chapter.First, chapter.Title)

                  Expect.equal
                      (ofPages prefix |> List.map (fun chapter -> chapter.Number, chapter.First, chapter.Title))
                      expected
                      $"the first {count} pages"
          }

          test "a new place, once the chapter is long enough, begins a chapter named for it; a known place does not" {
              let pages = fixture.Pages |> arrive "salt-mill" "The Salt Mill"
              // Chapter II began on page 7; page 9 is only its third page (9 - 7 = 2 < minPages).
              Expect.equal (ofPages pages |> List.map _.Title) [ "Cliff Foot"; "After the Vanishing Catch" ] "too soon"

              let later = fixture.Pages |> plainPages 1 |> arrive "salt-mill" "The Salt Mill"

              Expect.equal
                  (brief (ofPages later) |> List.last)
                  (10, 10, "The Salt Mill")
                  "page 10 is the chapter's fourth"

              // Back to the Old Ferry Landing, where the party has stood: no chapter.
              let world = Evolve.ofPages later
              let back = later |> plainPages 3 |> withPage [ PartyMoved(LocationId "old-ferry-landing", world.Party) ]
              Expect.equal (ofPages back |> List.length) 3 "no new chapter for a known place"
          }

          test "no chapter begins during a fight; the page after a fight won begins one at the place" {
              // Pages 9-11 are the fight's rounds (page 9 is the chapter's third page: no break); page 12 follows it.
              let pages = fixture.Pages |> fightAfter |> plainPages 1
              let chapters = ofPages pages

              Expect.equal
                  (brief chapters |> List.last)
                  (12, 12, "After the Battle at Old Ferry Landing")
                  "after the fight"

              let world = Evolve.ofPages fixture.Pages

              let roadside =
                  { world.Locations[world.PartyLocation] with
                      Tags = Set.singleton World.roadside }

              let onTheRoad = fixture.Pages |> withPage [ LocationCreated roadside ] |> fightAfter |> plainPages 1

              Expect.equal
                  (ofPages onTheRoad |> List.last |> _.Title)
                  "After the Battle at the roadside"
                  "a stop's name is not for the reader"

              // A new place reached on a round page does not break the fight into chapters.
              let world = Evolve.ofPages (fixture.Pages |> plainPages 3)
              let inFight = fixture.Pages |> plainPages 3 |> fightAfter

              let moved =
                  inFight
                  |> List.map (fun page ->
                      if page.Number = 13 then
                          { page with
                              Events =
                                  LocationCreated
                                      { world.Locations[world.PartyLocation] with
                                          Id = LocationId "den"
                                          Name = "The Den"
                                          Exits = [] }
                                  :: PartyMoved(LocationId "den", world.Party)
                                  :: page.Events }
                      else
                          page)

              Expect.isTrue
                  (moved |> List.exists (fun page -> page.Number = 13 && page.Round.IsSome))
                  "page 13 is a round page"

              Expect.isFalse
                  (ofPages moved |> List.exists (fun chapter -> chapter.First = 13 || chapter.First = 14))
                  "no chapter on the fight's later rounds"
          }

          test "the story view carries the chapters, and the players' view keeps them" {
              let view = StoryView.ofStory fixture
              Expect.equal (brief view.Chapters) (brief (ofPages fixture.Pages)) "same as the rule"

              Expect.equal
                  (beginningOn view.Chapters 7 |> Option.map _.Title)
                  (Some "After the Vanishing Catch")
                  "page 7"

              Expect.isNone (beginningOn view.Chapters 3) "page 3 begins none"
          }

          test
              "the bound book: a contents grouped by chapter, a chapter head and an illuminated initial where each begins" {
              let html =
                  Bound.document
                      { Pictures = fun _ -> None
                        Download = None }
                      (StoryView.ofStory fixture)

              Expect.stringContains html "href=\"#chapter-1\"" "contents links chapter I"
              Expect.stringContains html "href=\"#chapter-2\"" "contents links chapter II"
              Expect.stringContains html "id=\"chapter-2\"" "chapter II's head"
              Expect.stringContains html "After the Vanishing Catch" "its title"
              Expect.stringContains html "the opening to page 6" "chapter I's pages"
              Expect.stringContains html "pages 7 to 8" "chapter II's pages"

              let spread7 = spreadOf 7 html

              Expect.stringContains spread7 "chapter-start" "page 7's spread begins a chapter"
              Expect.stringContains spread7 "Chapter II" "and says so"

              let spread3 = spreadOf 3 html

              Expect.isFalse (spread3.Contains "chapter-start") "page 3 does not"
          } ]
