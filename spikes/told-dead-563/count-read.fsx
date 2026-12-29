// The stories of a pages.jsonl, each as far as its page numbers go without a gap.
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let read (file: string) =
    let one (line: string) =
        try
            let root = (JsonDocument.Parse line).RootElement
            let field (name: string) = match root.TryGetProperty name with | true, value -> string value | _ -> ""
            let page = match root.TryGetProperty "Page" with | true, page -> page | _ -> root

            Json.deserialize<Page> (page.GetRawText())
            |> Result.toOption
            |> Option.map (fun page -> String.concat "/" [ field "Scenario"; field "Key"; field "Seed"; field "Repeat" ], page)
        with _ -> None

    File.ReadLines file
    |> Seq.filter _.Contains("\"Beat\":")
    |> Seq.choose one
    |> Seq.toList
    |> List.groupBy fst
    |> List.map (fun (story, rows) ->
        story, rows |> List.map snd |> List.sortBy _.Number |> List.indexed |> List.takeWhile (fun (index, page) -> page.Number = index) |> List.map snd)
