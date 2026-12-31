/// "Previously..." (#49): the recap shown when a story is reopened, written by code from what is already stored (the
/// pages' one-sentence summaries and the chapters), with no model call. It tells where the story stands (the chapter)
/// and what happened on the last few pages before the latest one, which the book shows beside it. A story with
/// nothing to recall (the opening alone, or no summaries) has no recap.
module RPGGen.Server.Recap

open RPGGen.Core

/// One page's line of the recap.
type RecapPage = { Number: int; Summary: string }

type RecapView =
    {
        /// The chapter the story is in now.
        Chapter: Chapters.ChapterView
        /// What happened on the last few pages before the latest one, oldest first.
        Pages: RecapPage list
    }

/// How many pages the recap recalls.
let maxPages = 3

/// The recap for a story whose pages are `pages`, whose chapters are `chapters`: its last `maxPages` pages that have a
/// summary, not counting the latest page. None when there are none.
let ofPages (pages: Page list) (chapters: Chapters.ChapterView list) : RecapView option =
    match List.rev pages, List.tryLast chapters with
    | _ :: earlier, Some chapter ->
        let recalled =
            earlier
            |> List.filter (fun page -> not (System.String.IsNullOrWhiteSpace(BookCaption.ofSummary page.Summary)))
            |> List.truncate maxPages
            |> List.rev
            |> List.map (fun page ->
                { Number = page.Number
                  Summary = (BookCaption.ofSummary page.Summary).Trim() })

        if recalled.IsEmpty then None else Some { Chapter = chapter; Pages = recalled }
    | _ -> None
