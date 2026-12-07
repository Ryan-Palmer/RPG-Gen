/// Stories on disk: stories/<id>/story.json (header) + pages.jsonl (one page per line, append-only).
/// The world is never stored; it is the fold of the pages' events.
module RPGGen.Engine.Store

open System
open System.IO
open RPGGen.Core

let currentLogVersion = 1

type Story =
    { Header: StoryHeader
      Pages: Page list }

    member s.World = Evolve.ofPages s.Pages
    member s.Summaries = s.Pages |> List.map _.Summary |> List.filter (fun x -> x <> "")

type Store(root: string) =
    let dir id = Path.Combine(root, id)
    let headerPath id = Path.Combine(dir id, "story.json")
    let pagesPath id = Path.Combine(dir id, "pages.jsonl")

    member _.Root = root
    member _.Folder(id: string) = dir id

    member _.Create(header: StoryHeader) =
        Directory.CreateDirectory(dir header.Id) |> ignore
        File.WriteAllText(headerPath header.Id, Json.serialize header)
        File.WriteAllText(pagesPath header.Id, "")

    member _.Append(id: string, page: Page) =
        File.AppendAllText(pagesPath id, Json.serialize page + "\n")

    member _.Load(id: string) : Result<Story, string> =
        if not (File.Exists(headerPath id)) then
            Error $"no story '{id}'"
        else
            match Json.deserialize<StoryHeader> (File.ReadAllText(headerPath id)) with
            | Error e -> Error $"story.json: {e}"
            | Ok header when header.LogVersion > currentLogVersion -> Error $"log version {header.LogVersion} is newer than this build"
            | Ok header ->
                File.ReadAllLines(pagesPath id)
                |> Array.filter (fun l -> l.Trim() <> "")
                |> Array.mapi (fun i l -> Json.deserialize<Page> l |> Result.mapError (fun e -> $"page line {i + 1}: {e}"))
                |> Array.toList
                |> List.fold
                    (fun acc r ->
                        match acc, r with
                        | Ok xs, Ok p -> Ok(p :: xs)
                        | Error e, _
                        | _, Error e -> Error e)
                    (Ok [])
                |> Result.map (fun pages -> { Header = header; Pages = List.rev pages })

    member this.List() =
        if not (Directory.Exists root) then
            []
        else
            Directory.GetDirectories root
            |> Array.choose (fun d ->
                match Json.deserialize<StoryHeader> (try File.ReadAllText(Path.Combine(d, "story.json")) with _ -> "") with
                | Ok h -> Some h
                | Error _ -> None)
            |> Array.sortByDescending _.Created
            |> Array.toList

    /// Tear out the last page (never the opening page). Its assets stay on disk.
    member _.TearOut(id: string) =
        let lines = File.ReadAllLines(pagesPath id) |> Array.filter (fun l -> l.Trim() <> "")

        if lines.Length <= 1 then
            Error "the opening page cannot be torn out"
        else
            File.WriteAllLines(pagesPath id, lines[.. lines.Length - 2])
            Ok()

let newStoryId (title: string) (now: DateTimeOffset) =
    let slug = Slug.ofName title
    let stamp = now.ToString("yyyyMMdd-HHmmss")
    $"""{stamp}-{(if slug = "" then "story" else slug)}"""
