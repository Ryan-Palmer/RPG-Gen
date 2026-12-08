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

/// A file's text, or None if it cannot be read (a folder being written, or not a story at all).
let private tryReadText (path: string) =
    try
        Some(File.ReadAllText path)
    with _ ->
        None

type Store(root: string) =
    let storyFolder id = Path.Combine(root, id)
    let headerPath id = Path.Combine(storyFolder id, "story.json")
    let pagesPath id = Path.Combine(storyFolder id, "pages.jsonl")

    member _.Root = root
    member _.Folder(id: string) = storyFolder id

    member _.Create(header: StoryHeader) =
        Directory.CreateDirectory(storyFolder header.Id) |> ignore
        File.WriteAllText(headerPath header.Id, Json.serialize header)
        File.WriteAllText(pagesPath header.Id, "")

    member _.Append(id: string, page: Page) =
        File.AppendAllText(pagesPath id, Json.serialize page + "\n")

    member _.Load(id: string) : Result<Story, string> =
        result {
            do! File.Exists(headerPath id) |> Result.requireTrue $"no story '{id}'"
            let! header = Json.deserialize<StoryHeader> (File.ReadAllText(headerPath id)) |> Result.mapError (sprintf "story.json: %s")

            do!
                header.LogVersion <= currentLogVersion
                |> Result.requireTrue $"log version {header.LogVersion} is newer than this build"

            let! pages =
                File.ReadAllLines(pagesPath id)
                |> Array.filter (fun line -> line.Trim() <> "")
                |> Array.toList
                |> List.mapi (fun index line ->
                    Json.deserialize<Page> line |> Result.mapError (fun error -> $"page line {index + 1}: {error}"))
                |> List.sequenceResultM

            return { Header = header; Pages = pages }
        }

    member this.List() =
        if not (Directory.Exists root) then
            []
        else
            Directory.GetDirectories root
            |> Array.choose (fun folder ->
                tryReadText (Path.Combine(folder, "story.json"))
                |> Option.bind (Json.deserialize<StoryHeader> >> Result.toOption))
            |> Array.sortByDescending _.Created
            |> Array.toList

    /// Tear out the last page (never the opening page). Its assets stay on disk.
    member _.TearOut(id: string) =
        let lines = File.ReadAllLines(pagesPath id) |> Array.filter (fun line -> line.Trim() <> "")

        if lines.Length <= 1 then
            Error "the opening page cannot be torn out"
        else
            File.WriteAllLines(pagesPath id, lines[.. lines.Length - 2])
            Ok()

let newStoryId (title: string) (now: DateTimeOffset) =
    let slug = Slug.ofName title
    let stamp = now.ToString("yyyyMMdd-HHmmss")
    $"""{stamp}-{(if slug = "" then "story" else slug)}"""
