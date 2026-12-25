/// Model-written chapter titles (#113). When a page that begins a chapter is written (Chapters decides, by code), the
/// chapter titler is asked for a short title from what the players know: the story's title, the chapter's code-made
/// name, the earlier chapters' titles, the summaries of the pages just before it and the page's own words. The answer
/// is checked in code (`TablePrompts.tidyChapterTitle`; not a repeat of an earlier title) and kept on the page
/// (`Page.ChapterTitle`), so it never changes. On any failure (no answer, a refusal, an unusable title) the page is
/// stored as it was and the chapter keeps its code-made name. Titling happens before the page is stored and shown,
/// inside the turn, so a reopened or forked story reads the same titles.
module RPGGen.Server.ChapterTitles

open System
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

/// The chapter titler: its prompt (`TablePrompts.chapterTitleUser`) in, the model's words (or why not) out.
type Titler = string -> CancellationToken -> Task<Result<string, string>>

/// How long the titler may take (one short call to the model, as a chronicle entry's: Chronicles.deadline), the
/// server's own deadline. The page is already written when it is asked, so a reader who leaves never cancels it (#241).
let deadline = TimeSpan.FromMinutes 2.0

/// How many of the pages just before the chapter the titler is told about.
let recentPages = 6

let private numerals =
    [ 1000, "M"
      900, "CM"
      500, "D"
      400, "CD"
      100, "C"
      90, "XC"
      50, "L"
      40, "XL"
      10, "X"
      9, "IX"
      5, "V"
      4, "IV"
      1, "I" ]

/// 1 -> "I", 4 -> "IV": a chapter's or a plate's number as the book prints it.
let roman (number: int) =
    numerals
    |> List.fold
        (fun (rest, text) (size, letters) ->
            let count = rest / size
            rest - count * size, text + String.replicate count letters)
        (number, "")
    |> snd

/// What the titler is asked, if `page` (the next page after `before`) begins a chapter: the titles of the chapters
/// before it, and the prompt. None when it begins none.
let promptFor (story: string) (before: Page list) (page: Page) : (string list * string) option =
    let pages = before @ [ { page with ChapterTitle = None } ]
    let chapters = Chapters.ofPages pages

    Chapters.beginningOn chapters page.Number
    |> Option.map (fun chapter ->
        let earlier = chapters |> List.filter (fun other -> other.Number < chapter.Number)

        let lines = earlier |> List.map (fun other -> $"Chapter {roman other.Number}: {other.Title}")

        let recent =
            before
            |> List.skip (max 0 (before.Length - recentPages))
            |> List.map _.Summary
            |> List.filter (String.IsNullOrWhiteSpace >> not)

        earlier |> List.map _.Title,
        TablePrompts.chapterTitleUser story chapter.Title lines recent page.Summary page.Narration)

/// `page` with its chapter's model-written title, when it begins a chapter and `titler` gave a usable one that no
/// earlier chapter has within `limit`; otherwise as it was. The titler runs on the server's own time, never the
/// reader's: the page is written, and nothing here loses it (#241).
let titledWithin (limit: TimeSpan) (titler: Titler) (story: string) (before: Page list) (page: Page) : Task<Page> =
    task {
        match promptFor story before page with
        | None -> return page
        | Some(earlierTitles, prompt) ->
            try
                use own = new CancellationTokenSource(limit)

                match! (titler prompt own.Token).WaitAsync own.Token with
                | Ok words ->
                    match TablePrompts.tidyChapterTitle words with
                    | Some title when
                        not (
                            earlierTitles
                            |> List.exists (fun other ->
                                String.Equals(other, title, StringComparison.OrdinalIgnoreCase))
                        )
                        ->
                        return { page with ChapterTitle = Some title }
                    | _ -> return page
                | Error _ -> return page
            with _ ->
                return page
    }

/// `titledWithin` the server's `deadline`.
let titled (titler: Titler) (story: string) (before: Page list) (page: Page) =
    titledWithin deadline titler story before page

/// A backend's way of writing an opening, with each chapter-beginning page titled.
let opening
    (titler: Titler)
    (write: 'beginning -> 'told -> StoryHeader -> 'emit -> CancellationToken -> Task<Result<Page, string>>)
    : 'beginning -> 'told -> StoryHeader -> 'emit -> CancellationToken -> Task<Result<Page, string>> =
    fun beginning told header emit ct ->
        task {
            match! write beginning told header emit ct with
            | Ok page ->
                let! page = titled titler header.Title [] page
                return Ok page
            | Error error -> return Error error
        }

/// A backend's way of writing a turn's page, with each chapter-beginning page titled. A question (#224) passes through.
let turn
    (titler: Titler)
    (write: StoryHeader -> Page list -> 'sent -> 'emit -> CancellationToken -> Task<Result<Shared.Turned, string>>)
    : StoryHeader -> Page list -> 'sent -> 'emit -> CancellationToken -> Task<Result<Shared.Turned, string>> =
    fun header pages sent emit ct ->
        task {
            match! write header pages sent emit ct with
            | Ok(Shared.Written page) ->
                let! page = titled titler header.Title pages page
                return Ok(Shared.Written page)
            | unwritten -> return unwritten
        }
