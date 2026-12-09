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

/// A page's drawn picture, recorded beside the page log in pictures.jsonl: the page is stored and shown first, and
/// pages.jsonl is append-only. `load` puts each picture on its page. Paths are relative to the story folder.
type Picture =
    { Number: int
      Image: string
      ImagePrompt: string
      /// The picture's timings under the page's stage names (picture, picture-free, portrait-<id>), in seconds.
      Timings: Map<string, float> }

/// The page with its picture: the path, the prompt, and the picture's timings beside the page's own.
let withPicture (picture: Picture) (page: Page) =
    { page with
        Image = Some picture.Image
        ImagePrompt = Some picture.ImagePrompt
        Timings = picture.Timings |> Map.fold (fun timings stage seconds -> Map.add stage seconds timings) page.Timings }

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
let private picturesPath root id = Path.Combine(folder root id, "pictures.jsonl")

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

/// Record a stored page's picture (a line in pictures.jsonl). The error names no path.
let appendPicture root (id: string) (picture: Picture) =
    result {
        do! requireStory root id

        return!
            tryRead (fun path -> File.AppendAllText(path, Json.serialize picture + "\n")) (picturesPath root id)
            |> Result.requireSome "the picture could not be recorded"
    }

/// The pictures.jsonl lines that read as pictures. A line that does not (a write cut short) is skipped: a picture
/// never costs the story. No file: none (every story from before pictures.jsonl).
let private recordedPictures root (id: string) =
    tryRead File.ReadAllLines (picturesPath root id)
    |> Option.defaultValue [||]
    |> Array.filter (fun line -> line.Trim() <> "")
    |> Array.choose (fun line -> Json.deserialize<Picture> line |> Result.toOption)
    |> Array.toList

/// Each page with its latest recorded picture. A page with none keeps its own Image (pages stored with their
/// picture, before pictures.jsonl); a picture with no page is ignored.
let private withPictures (pictures: Picture list) (pages: Page list) =
    let latest = pictures |> List.fold (fun byNumber picture -> Map.add picture.Number picture byNumber) Map.empty

    pages
    |> List.map (fun page ->
        match latest.TryFind page.Number with
        | Some picture -> withPicture picture page
        | None -> page)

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

        return
            { Header = header
              Pages = withPictures (recordedPictures root id) pages }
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

/// After a tear-out: keep only the recorded pictures of pages up to `lastPage`, so a page written again under a
/// torn-out number never shows the torn page's picture. Unreadable lines go too. Errors name no path.
let keepPicturesUpTo root (id: string) (lastPage: int) =
    result {
        do! requireStory root id

        if File.Exists(picturesPath root id) then
            let kept =
                recordedPictures root id
                |> List.filter (fun picture -> picture.Number <= lastPage)
                |> List.map Json.serialize

            return!
                tryRead (fun path -> File.WriteAllLines(path, kept)) (picturesPath root id)
                |> Result.requireSome "the torn-out page's picture could not be forgotten"
    }

let newStoryId (title: string) (now: DateTimeOffset) =
    // Cut so the id stays well inside maxIdLength (isStoryId).
    let slug = (Slug.ofName title |> fun full -> full.Substring(0, min 60 full.Length)).TrimEnd '-'
    let stamp = now.UtcDateTime.ToString("yyyyMMdd-HHmmss")
    $"""{stamp}-{(if slug = "" then "story" else slug)}"""
