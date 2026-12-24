// #447: the sentences of saved pages that the narrator is sent with a dash in them, by how many words follow the last dash.
//   dotnet fsi spikes/dash-447/count.fsx <file for the sentences> <folder of runs>     (no model; build RPGGen.slnx first)
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

/// Any dash a page can hold between words: em, en or a hyphen with spaces.
let dash = Regex(@"\s*[—–]\s*|\s+-+\s+")

let wordCount (text: string) =
    text.Split([| ' ' |], StringSplitOptions.RemoveEmptyEntries)
    |> Array.filter (Seq.exists Char.IsLetterOrDigit)
    |> Array.length

/// The turn pages of a run's pages.jsonl; other kinds of run keep other records there.
let narrations run =
    File.ReadLines(Path.Combine(run, "pages.jsonl"))
    |> Seq.choose (fun line ->
        match (JsonDocument.Parse line).RootElement.TryGetProperty "Page" with
        | true, page when page.ValueKind = JsonValueKind.Object && page.GetProperty("Number").GetInt32() > 0 ->
            Some(page.GetProperty("Narration").GetString() |> string)
        | _ -> None)

let arguments = fsi.CommandLineArgs |> Array.tail

let pages =
    Directory.GetDirectories arguments[1]
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Seq.collect narrations
    |> Seq.distinct
    |> List.ofSeq

let sentences =
    pages |> List.collect (Speech.lines ([]: (Speakers.Quote * unit) list) >> List.map fst)

let dashed =
    sentences
    |> List.filter dash.IsMatch
    |> List.map (fun sentence ->
        let last = dash.Matches sentence |> Seq.last
        wordCount (sentence.Substring(last.Index + last.Length)), sentence)

printfn "%d different pages, %d sentences, %d with a dash" pages.Length sentences.Length dashed.Length

for after, group in dashed |> List.countBy (fun (after, _) -> min after 8) |> List.sort do
    printfn "  %d%s words after the last dash: %d" after (if after = 8 then " or more" else "") group

let marks = dashed |> List.countBy (fun (_, sentence) -> (dash.Match sentence).Value)
printfn "  written as %A" marks
File.WriteAllLines(arguments[0], dashed |> List.distinct |> List.sort |> List.map (fun (after, sentence) -> $"{after}\t{sentence}"))

// Sentences sent otherwise than the page has them: the comma for a dash.
let changed =
    pages
    |> List.collect (fun page ->
        let written = Speech.clean page

        Speech.lines ([]: (Speakers.Quote * unit) list) page
        |> List.map fst
        |> List.filter (written.Contains >> not))

printfn "%d sentences are not sent as the page has them:" changed.Length
changed |> List.iter (printfn "  %s")
