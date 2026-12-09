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

let create root (header: StoryHeader) =
    Directory.CreateDirectory(folder root header.Id) |> ignore
    File.WriteAllText(headerPath root header.Id, Json.serialize header)
    File.WriteAllText(pagesPath root header.Id, "")

/// Remove a story that never got its opening page (the opening failed). Nothing else is ever deleted.
let discard root (id: string) =
    if Directory.Exists(folder root id) then
        Directory.Delete(folder root id, true)

let append root (id: string) (page: Page) =
    File.AppendAllText(pagesPath root id, Json.serialize page + "\n")

/// Ok if `id` is a story id with a story.json (errors name the id, never a path).
let private requireStory root (id: string) =
    result {
        do! isStoryId id |> Result.requireTrue "no such story"
        do! File.Exists(headerPath root id) |> Result.requireTrue $"no story '{id}'"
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

/// Tear out the last page (never the opening page). Its assets stay on disk.
/// Only a story with a story.json: never a folder of something else. Errors name no path.
let tearOut root (id: string) =
    result {
        do! requireStory root id
        let! read = tryRead File.ReadAllLines (pagesPath root id) |> Result.requireSome "pages.jsonl cannot be read"
        let lines = read |> Array.filter (fun line -> line.Trim() <> "")
        do! lines.Length > 1 |> Result.requireTrue "the opening page cannot be torn out"

        return!
            tryRead (fun path -> File.WriteAllLines(path, lines[.. lines.Length - 2])) (pagesPath root id)
            |> Result.requireSome "the page could not be torn out"
    }

let newStoryId (title: string) (now: DateTimeOffset) =
    // Cut so the id stays well inside maxIdLength (isStoryId).
    let slug = (Slug.ofName title |> fun full -> full.Substring(0, min 60 full.Length)).TrimEnd '-'
    let stamp = now.ToString("yyyyMMdd-HHmmss")
    $"""{stamp}-{(if slug = "" then "story" else slug)}"""
