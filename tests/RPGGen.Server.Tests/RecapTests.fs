/// "Previously..." (#49): the recap of a reopened story, written by code from the stored summaries and chapters.
module RPGGen.Server.Tests.RecapTests

open Expecto
open RPGGen.Core
open RPGGen.Server

let private fixture = Fixture.story

let private recapOf (pages: Page list) = Recap.ofPages pages (Chapters.ofPages pages)

[<Tests>]
let tests =
    testList
        "recap"
        [ test "the canned story: the chapter it is in and the last three pages before the latest, oldest first" {
              let recap = recapOf fixture.Pages |> Option.get
              let last = List.last fixture.Pages

              Expect.equal (recap.Chapter.Number, recap.Chapter.Title) (2, "After the Vanishing Catch") "chapter II"

              Expect.equal
                  (recap.Pages |> List.map _.Number)
                  [ last.Number - 3 .. last.Number - 1 ]
                  "the three pages before the latest"

              for recalled in recap.Pages do
                  Expect.equal
                      recalled.Summary
                      (fixture.Pages[recalled.Number].Summary.Trim())
                      $"page {recalled.Number} is told by its stored summary"
          }

          test "the latest page is left out (the book shows it); the opening alone has no recap" {
              let recap = recapOf fixture.Pages |> Option.get

              Expect.isFalse
                  (recap.Pages |> List.exists (fun page -> page.Number = (List.last fixture.Pages).Number))
                  "latest"

              Expect.isNone (recapOf [ fixture.Pages.Head ]) "only the opening"
              Expect.isNone (recapOf []) "no pages"
          }

          test "a short story recalls what it has, the opening included" {
              let recap = recapOf (List.take 3 fixture.Pages) |> Option.get
              Expect.equal (recap.Pages |> List.map _.Number) [ 0; 1 ] "the opening and page 1"
              Expect.equal recap.Chapter.Title "Cliff Foot" "chapter I"
          }

          test "pages with no summary are skipped; with none at all there is no recap" {
              let blank = fixture.Pages |> List.map (fun page -> { page with Summary = "  " })
              Expect.isNone (recapOf blank) "nothing to recall"

              let some =
                  blank
                  |> List.map (fun page ->
                      if page.Number = 2 then
                          { page with
                              Summary = " They crossed the shore. " }
                      else
                          page)

              Expect.equal
                  (recapOf some |> Option.get |> _.Pages)
                  [ { Number = 2
                      Summary = "They crossed the shore." } ]
                  "only the page with a summary, trimmed"
          }

          test "the story view carries it; it is built before the page events are stripped" {
              let view = StoryView.ofStory fixture

              Expect.equal view.Recap (recapOf fixture.Pages) "same as from the pages"

              Expect.isSome view.Recap "the canned story has one"
          } ]
