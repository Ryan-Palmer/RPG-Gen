/// Stories on disk: stories/<id>/story.json (header) + pages.jsonl (one page per line, append-only).
/// The world is never stored; it is the fold of the pages' events.
module RPGGen.Engine.Store

open System
open System.IO
open FsToolkit.ErrorHandling
open RPGGen.Core

let currentLogVersion = 1

type Story =
    { Header: StoryHeader
      Pages: Page list }

    member story.World = Evolve.ofPages story.Pages
    member story.Summaries = story.Pages |> List.map _.Summary |> List.filter (fun summary -> summary <> "")

/// The folder that holds one sub-folder per story.
type StoriesRoot = StoriesRoot of string

/// What `read` gives for the file, or None if it cannot be read (a folder being written, or not a story at all).
/// The exception, which names the path, goes no further: errors from here reach HTTP replies.
let private tryRead (read: string -> 'a) (path: string) =
    try
        Some(read path)
    with _ ->
        None

let private tryReadText = tryRead File.ReadAllText

/// The longest story id accepted: a stamp, a title slug (cut by newStoryId) and a suffix, with room to spare.
let maxIdLength = 120

/// An id with the shape Store gives (newStoryId): runs of lower-case letters and digits joined by single
/// hyphens. Anything else from a URL ("..", "a\\b", upper case) names no story and never becomes a path.
let isStoryId (id: string) =
    id.Length > 0 && id.Length <= maxIdLength && Slug.ofName id = id

let folder (StoriesRoot root) (id: string) = Path.Combine(root, id)
let private headerPath root id = Path.Combine(folder root id, "story.json")
let private pagesPath root id = Path.Combine(folder root id, "pages.jsonl")

/// Write a file that must not exist yet (FileMode.CreateNew, so of two racing writers only one succeeds).
let private writeNew (path: string) (text: string) =
    tryRead
        (fun (newPath: string) ->
            use stream = new FileStream(newPath, FileMode.CreateNew, FileAccess.Write)
            use writer = new StreamWriter(stream)
            writer.Write text)
        path

/// A new story's folder, header and empty pages. An Error, touching nothing, if the id is taken: an existing
/// story is never overwritten.
let create root (header: StoryHeader) : Result<unit, string> =
    result {
        do! isStoryId header.Id |> Result.requireTrue $"'{header.Id}' is not a story id"
        do! not (Directory.Exists(folder root header.Id)) |> Result.requireTrue $"story '{header.Id}' already exists"
        Directory.CreateDirectory(folder root header.Id) |> ignore

        // The header claims the id: a create racing this one fails here.
        do! writeNew (headerPath root header.Id) (Json.serialize header) |> Result.requireSome $"story '{header.Id}' already exists"
        do! writeNew (pagesPath root header.Id) "" |> Result.requireSome $"story '{header.Id}' cannot be written"
    }

/// Create the story under the first free id of `baseId`, `baseId-2`, `baseId-3` ... (two stories begun in the
/// same second share newStoryId's stamp). The header made for the id that was free.
let createUnique root (makeHeader: string -> StoryHeader) (baseId: string) =
    seq {
        yield baseId
        for suffix in 2..99 -> $"{baseId}-{suffix}"
    }
    |> Seq.map makeHeader
    |> Seq.tryFind (create root >> Result.isOk)
    |> Result.requireSome $"no free story id for '{baseId}'"

/// Remove a story that never got its opening page (the opening failed). Nothing else is ever deleted.
let discard root (id: string) =
    if Directory.Exists(folder root id) then
        Directory.Delete(folder root id, true)

/// Ok if `id` is a story id with a story.json (errors name the id, never a path).
let private requireStory root (id: string) =
    result {
        do! isStoryId id |> Result.requireTrue "no such story"
        do! File.Exists(headerPath root id) |> Result.requireTrue $"no story '{id}'"
    }

/// True if `id` is a story id with a story.json.
let exists root (id: string) = (requireStory root id).IsOk

/// A last line with no newline after it is kept if it is a whole page (or blank); otherwise it is torn.
let private wholeOrBlank (line: string) =
    line.Trim() = "" || (Json.deserialize<Page> line).IsOk

/// pages.jsonl's text as its page lines (blank lines skipped; "\r\n" from older builds is read too) and, apart, a
/// torn last line: one with no newline after it that is not a page, half a page from a write cut short. An unended
/// last line that is a whole page is a page. A bad line that ends in a newline is a page line (load fails on it).
let private pageLines (text: string) =
    let parts = text.Split '\n' |> Array.map _.TrimEnd('\r') |> Array.toList
    // Split ends with "" exactly when the text ends in "\n" (or is empty); every other part ended in a newline.
    let ended = parts |> List.take (parts.Length - 1) |> List.filter (fun line -> line.Trim() <> "")

    match List.last parts with
    | last when last.Trim() = "" -> ended, None
    | last when wholeOrBlank last -> ended @ [ last ], None
    | torn -> ended, Some torn

let private readPageLines root id =
    tryReadText (pagesPath root id) |> Option.map pageLines |> Result.requireSome "pages.jsonl cannot be read"

let private newline = byte '\n'

/// The log's last line when the log does not end in a newline: where it starts (in bytes) and its text.
let private unendedLine (stream: FileStream) =
    let endsInNewline () =
        stream.Seek(-1L, SeekOrigin.End) |> ignore
        stream.ReadByte() = int newline

    if stream.Length = 0L || endsInNewline () then
        None
    else
        let bytes = Array.zeroCreate<byte> (int stream.Length)
        stream.Seek(0L, SeekOrigin.Begin) |> ignore
        stream.ReadExactly bytes
        let start = Array.LastIndexOf(bytes, newline) + 1
        Some(int64 start, Text.Encoding.UTF8.GetString(bytes, start, bytes.Length - start))

/// Write `page` and its newline at the end of the log in one write, flushed to disk. A torn last line (pageLines)
/// is cut off first, and an unended last line that is a whole page gets its newline, so the log holds exactly the
/// pages `load` read, then this one. Throws on failure (append wraps it in tryRead).
let private appendPage (page: Page) (path: string) =
    use stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read)

    let before =
        match unendedLine stream with
        | None -> ""
        | Some(_, line) when wholeOrBlank line -> "\n"
        | Some(start, _) ->
            stream.SetLength start
            ""

    let bytes = Text.UTF8Encoding(false).GetBytes(before + Json.serialize page + "\n")
    stream.Seek(0L, SeekOrigin.End) |> ignore
    stream.Write(bytes, 0, bytes.Length)
    stream.Flush true

/// Add a page to a story. The error names no path (it reaches the browser in the turn's Failed event).
let append root (id: string) (page: Page) =
    result {
        do! requireStory root id

        return!
            tryRead (appendPage page) (pagesPath root id)
            |> Result.requireSome "the page could not be stored"
    }

/// The story. A torn last line of pages.jsonl (half a page from a write cut short; see pageLines) is left out and
/// told to `report`; the next append or tear-out cuts it off. Any other line that is not a page is an Error.
let loadWith (report: string -> unit) root (id: string) : Result<Story, string> =
    result {
        do! requireStory root id
        let! headerText = tryReadText (headerPath root id) |> Result.requireSome "story.json cannot be read"
        let! header = Json.deserialize<StoryHeader> headerText |> Result.mapError (sprintf "story.json: %s")

        do!
            header.LogVersion <= currentLogVersion
            |> Result.requireTrue $"log version {header.LogVersion} is newer than this build"

        let! lines, torn = readPageLines root id

        torn
        |> Option.iter (fun line ->
            report $"story '{id}': left out a torn last line of pages.jsonl ({line.Length} characters; a page write was cut short)")

        let! pages =
            lines
            |> List.mapi (fun index line ->
                Json.deserialize<Page> line |> Result.mapError (fun error -> $"page line {index + 1}: {error}"))
            |> List.sequenceResultM

        return { Header = header; Pages = pages }
    }

/// The story (loadWith), a torn last line reported on stderr.
let load root (id: string) = loadWith (eprintfn "Store: %s") root id

/// Every readable story header of a story with at least one whole page, newest first. A story with no pages (its
/// opening was interrupted, e.g. the server stopped mid-opening) cannot be shown or played, so it is left out; its
/// folder stays on disk (only `discard`, for an opening that failed in this process, deletes a story).
let list (StoriesRoot root) =
    let hasPages (storyFolder: string) =
        tryReadText (Path.Combine(storyFolder, "pages.jsonl"))
        |> Option.exists (pageLines >> fst >> List.isEmpty >> not)

    if not (Directory.Exists root) then
        []
    else
        Directory.GetDirectories root
        |> Array.filter hasPages
        |> Array.choose (fun storyFolder ->
            tryReadText (Path.Combine(storyFolder, "story.json"))
            |> Option.bind (Json.deserialize<StoryHeader> >> Result.toOption))
        |> Array.sortByDescending _.Created
        |> Array.toList

/// Replace the file at `path` with `lines`, each ending in "\n" (as `append` writes them), without ever leaving it
/// half-written: the lines go to `path.tmp` (a stale one from a crash is overwritten) and are flushed to disk, then
/// that file replaces `path` in one move. If the write fails, `path` is untouched and the temp file is removed.
/// Throws on failure (callers wrap it in tryRead).
let private replaceLines (lines: string seq) (path: string) =
    let temporary = path + ".tmp"

    try
        let bytes = Text.UTF8Encoding(false).GetBytes(lines |> Seq.map (fun line -> line + "\n") |> String.concat "")

        do
            use stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None)
            stream.Write(bytes, 0, bytes.Length)
            stream.Flush true

        File.Move(temporary, path, true)
    with _ ->
        // Best effort: a temp file someone else holds open stays, and the next tear-out overwrites it.
        (try
            File.Delete temporary
         with _ ->
             ())

        reraise ()

/// Tear out the last page (never the opening page). Its assets stay on disk.
/// Only a story with a story.json: never a folder of something else. Errors name no path.
let tearOut root (id: string) =
    result {
        do! requireStory root id
        // A torn last line is not a page: it is never what is torn out, and the rewrite drops it.
        let! lines, _ = readPageLines root id
        do! lines.Length > 1 |> Result.requireTrue "the opening page cannot be torn out"

        return!
            tryRead (replaceLines (List.take (lines.Length - 1) lines)) (pagesPath root id)
            |> Result.requireSome "the page could not be torn out"
    }

let newStoryId (title: string) (now: DateTimeOffset) =
    // Cut so the id stays well inside maxIdLength (isStoryId).
    let slug = (Slug.ofName title |> fun full -> full.Substring(0, min 60 full.Length)).TrimEnd '-'
    let stamp = now.UtcDateTime.ToString("yyyyMMdd-HHmmss")
    $"""{stamp}-{(if slug = "" then "story" else slug)}"""
