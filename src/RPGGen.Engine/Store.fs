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

/// A file's text, or None if it cannot be read (a folder being written, or not a story at all).
let private tryReadText (path: string) =
    try
        Some(File.ReadAllText path)
    with _ ->
        None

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

let load root (id: string) : Result<Story, string> =
    result {
        do! File.Exists(headerPath root id) |> Result.requireTrue $"no story '{id}'"
        let! header = Json.deserialize<StoryHeader> (File.ReadAllText(headerPath root id)) |> Result.mapError (sprintf "story.json: %s")

        do!
            header.LogVersion <= currentLogVersion
            |> Result.requireTrue $"log version {header.LogVersion} is newer than this build"

        let! pages =
            File.ReadAllLines(pagesPath root id)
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
let tearOut root (id: string) =
    let lines = File.ReadAllLines(pagesPath root id) |> Array.filter (fun line -> line.Trim() <> "")

    if lines.Length <= 1 then
        Error "the opening page cannot be torn out"
    else
        File.WriteAllLines(pagesPath root id, lines[.. lines.Length - 2])
        Ok()

let newStoryId (title: string) (now: DateTimeOffset) =
    let slug = Slug.ofName title
    let stamp = now.ToString("yyyyMMdd-HHmmss")
    $"""{stamp}-{(if slug = "" then "story" else slug)}"""
