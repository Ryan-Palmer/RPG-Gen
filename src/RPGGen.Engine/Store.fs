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

/// Add a page to a story. The error names no path (it reaches the browser in the turn's Failed event).
let append root (id: string) (page: Page) =
    result {
        do! requireStory root id

        return!
            tryRead (fun path -> File.AppendAllText(path, Json.serialize page + "\n")) (pagesPath root id)
            |> Result.requireSome "the page could not be stored"
    }

let load root (id: string) : Result<Story, string> =
    result {
        do! requireStory root id
        let! headerText = tryReadText (headerPath root id) |> Result.requireSome "story.json cannot be read"
        let! header = Json.deserialize<StoryHeader> headerText |> Result.mapError (sprintf "story.json: %s")

        do!
            header.LogVersion <= currentLogVersion
            |> Result.requireTrue $"log version {header.LogVersion} is newer than this build"

        let! lines = tryRead File.ReadAllLines (pagesPath root id) |> Result.requireSome "pages.jsonl cannot be read"

        let! pages =
            lines
            |> Array.filter (fun line -> line.Trim() <> "")
            |> Array.toList
            |> List.mapi (fun index line ->
                Json.deserialize<Page> line |> Result.mapError (fun error -> $"page line {index + 1}: {error}"))
            |> List.sequenceResultM

        return { Header = header; Pages = pages }
    }

/// Every readable story header, newest first.
let list (StoriesRoot root) =
    if not (Directory.Exists root) then
        []
    else
        Directory.GetDirectories root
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
        let! read = tryRead File.ReadAllLines (pagesPath root id) |> Result.requireSome "pages.jsonl cannot be read"
        let lines = read |> Array.filter (fun line -> line.Trim() <> "")
        do! lines.Length > 1 |> Result.requireTrue "the opening page cannot be torn out"

        return!
            tryRead (replaceLines (lines[.. lines.Length - 2])) (pagesPath root id)
            |> Result.requireSome "the page could not be torn out"
    }

let newStoryId (title: string) (now: DateTimeOffset) =
    // Cut so the id stays well inside maxIdLength (isStoryId).
    let slug = (Slug.ofName title |> fun full -> full.Substring(0, min 60 full.Length)).TrimEnd '-'
    let stamp = now.UtcDateTime.ToString("yyyyMMdd-HHmmss")
    $"""{stamp}-{(if slug = "" then "story" else slug)}"""
