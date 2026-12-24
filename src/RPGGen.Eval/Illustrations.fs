/// `illustrate <story folder> [--pages 1-3]`: pictures for a saved story's pages through ComfyUI (must be running on
/// 127.0.0.1:8188), then a contact sheet, illustrations.html, in the story folder. pages.jsonl is not changed.
module RPGGen.Eval.Illustrations

open System
open System.IO
open System.Net
open System.Net.Http
open System.Threading
open FsToolkit.ErrorHandling
open FSharp.Control
open RPGGen.Engine

/// "1-3", "2", "0,2,5-6" -> page numbers, in order, each once.
let parsePages (spec: string) : Result<int list, string> =
    let number (text: string) =
        match Int32.TryParse(text.Trim()) with
        | true, value when value >= 0 -> Ok value
        | _ -> Error $"not a page number: '{text}'"

    spec.Split(',', StringSplitOptions.RemoveEmptyEntries)
    |> List.ofArray
    |> List.traverseResultM (fun part ->
        match part.Split('-') with
        | [| single |] -> number single |> Result.map List.singleton
        | [| first; last |] ->
            result {
                let! first = number first
                let! last = number last
                do! first <= last |> Result.requireTrue $"empty range '{part}'"
                return [ first..last ]
            }
        | _ -> Error $"not a page range: '{part}'")
    |> Result.map (List.concat >> List.distinct)

type private Line =
    { Number: int
      Outcome: Result<Illustrate.Illustration, string> }

let private sheet (storyTitle: string) (folder: string) (lines: Line list) =
    let encode (text: string) = WebUtility.HtmlEncode text

    let portraits =
        let directory = Path.Combine(folder, "portraits")

        if Directory.Exists directory then
            Directory.GetFiles(directory, "*.png") |> Array.sort |> Array.map Path.GetFileName |> List.ofArray
        else
            []

    let portraitFigures =
        portraits
        |> List.map (fun file ->
            $"<figure><img src='portraits/{encode file}' width='192'><figcaption>{encode (Path.GetFileNameWithoutExtension file)}</figcaption></figure>")
        |> String.concat ""

    // Every page image on disk (earlier runs too); this run's prompt and timings where it made the page.
    let onDisk =
        let directory = Path.Combine(folder, "pages")

        if Directory.Exists directory then
            Directory.GetFiles(directory, "*.png")
            |> Array.choose (fun file ->
                match Int32.TryParse(Path.GetFileNameWithoutExtension file) with
                | true, number -> Some number
                | _ -> None)
            |> List.ofArray
        else
            []

    let pageFigures =
        lines
        |> List.map _.Number
        |> List.append onDisk
        |> List.distinct
        |> List.sort
        |> List.map (fun number ->
            match lines |> List.tryFind (fun line -> line.Number = number) |> Option.map _.Outcome with
            | Some(Ok illustration) ->
                let timings =
                    illustration.Timings
                    |> Map.toList
                    |> List.map (fun (stage, seconds) -> $"{stage} {seconds} s")
                    |> String.concat ", "

                $"<figure class='page'><img src='{illustration.Image}' width='512'><figcaption><b>Page {number}</b> (seed {illustration.Seed}; {encode timings})<br>{encode illustration.Prompt}</figcaption></figure>"
            | Some(Error error) ->
                $"<figure class='page'><figcaption><b>Page {number}</b> failed: {encode error}</figcaption></figure>"
            | None ->
                $"<figure class='page'><img src='pages/{number}.png' width='512'><figcaption><b>Page {number}</b> (an earlier run)</figcaption></figure>")
        |> String.concat ""

    let html =
        $"""<!doctype html><meta charset="utf-8"><title>{encode storyTitle}: illustrations</title>
<style>body{{font-family:sans-serif;margin:16px}} .row{{display:flex;flex-wrap:wrap;gap:12px}} figure{{margin:0}} .page{{width:512px}} figcaption{{font-size:12px}}</style>
<h2>{encode storyTitle}</h2><h3>Portraits</h3><div class="row">{portraitFigures}</div><h3>Pages</h3><div class="row">{pageFigures}</div>"""

    let path = Path.Combine(folder, "illustrations.html")
    File.WriteAllText(path, html)
    path

let run (storyFolder: string) (pagesSpec: string option) =
    task {
        let folder = Path.GetFullPath storyFolder
        let id = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        let root = Store.StoriesRoot(Path.GetDirectoryName folder |> Option.ofObj |> Option.defaultValue ".")

        let chosen =
            result {
                let! story = Store.load root id
                let available = story.Pages |> List.map _.Number

                let! pages =
                    match pagesSpec with
                    | Some spec -> parsePages spec
                    | None -> Ok available

                let missing = pages |> List.filter (fun page -> not (List.contains page available))
                do! missing.IsEmpty |> Result.requireTrue $"the story has no page {missing}"
                return story, pages
            }

        match chosen with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok(story, pages) ->
            use http = new HttpClient()
            let client = Comfy.client http Comfy.defaults
            printfn "illustrating %s (%s): pages %A" id story.Header.Title pages

            let! lines =
                pages
                |> TaskSeq.ofList
                |> TaskSeq.mapAsync (fun number ->
                    task {
                        let! outcome =
                            Illustrate.page
                                (Hands.asking http Llm.defaults)
                                client
                                Gpu.used
                                root
                                story
                                number
                                CancellationToken.None

                        match outcome with
                        | Ok illustration ->
                            printfn
                                "page %d -> %s; new portraits %A; cast %A; timings %A; GPU MiB before %d, after %s"
                                number
                                illustration.Image
                                illustration.Portraits
                                illustration.Cast
                                (illustration.Timings |> Map.toList)
                                illustration.GpuBefore
                                (match illustration.Freed with
                                 | Ok after -> string after
                                 | Error error -> error)
                        | Error error -> printfn "page %d failed: %s" number error

                        return { Number = number; Outcome = outcome }
                    })
                |> TaskSeq.toListAsync

            printfn "contact sheet: %s" (sheet story.Header.Title folder lines)
            // A picture made without the memory coming back still fails the run: the next page would start short.
            let fine (line: Line) = line.Outcome |> Result.bind _.Freed |> Result.isOk

            return if lines |> List.forall fine then 0 else 1
    }
