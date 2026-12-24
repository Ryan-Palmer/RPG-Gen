// #308: how many spoken lines of saved pages are one, two or three words, as written and as play sends them to the voice.
//   dotnet fsi spikes/short-lines-308/count.fsx <run folder> ...        (no model; build RPGGen.slnx first)
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let words (text: string) =
    text.Split([| ' '; '\n' |], StringSplitOptions.RemoveEmptyEntries)
    |> Array.filter (Seq.exists Char.IsLetterOrDigit)
    |> Array.length

let table name (lines: string list) =
    let count size = lines |> List.filter (words >> (=) size) |> List.length
    printfn "  %-44s %5d lines; one word %d, two %d, three %d" name lines.Length (count 1) (count 2) (count 3)

for run in fsi.CommandLineArgs |> Array.tail do
    // Each line of a run's pages.jsonl holds one page; page 0 is written by hand.
    let texts =
        File.ReadLines(Path.Combine(run, "pages.jsonl"))
        |> Seq.map (fun line -> JsonDocument.Parse(line).RootElement.GetProperty "Page")
        |> Seq.filter (fun page -> page.GetProperty("Number").GetInt32() > 0)
        |> Seq.map (fun page -> page.GetProperty("Narration").GetString() |> string)
        |> List.ofSeq

    let everyQuote = texts |> List.collect (fun text -> Speech.lines (Speakers.quotes text |> List.map (fun quote -> quote, ())) text)
    printfn "%s: %d turn pages" (Path.GetFileName run |> string) texts.Length
    table "quotes as written" (texts |> List.collect (fun text -> Speakers.quotes text |> List.map (Speakers.text text)))
    table "sent, every quote voiced: people" (everyQuote |> List.filter (snd >> Option.isSome) |> List.map fst)
    table "sent, every quote voiced: narrator" (everyQuote |> List.filter (snd >> Option.isNone) |> List.map fst)
    table "sent, no quote voiced: narrator" (texts |> List.collect (Speech.lines ([]: (Speakers.Quote * unit) list) >> List.map fst))

    for text, voice in everyQuote do
        if words text = 1 then
            printfn "    one word, %s: %s" (if voice.IsSome then "person" else "narrator") text
