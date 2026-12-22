// How often saved pages quote anyone aloud (#46). dotnet fsi count.fsx <runs folder> <run name part,...>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.tail
let quote = Regex "[\"“][^\"“”]+[\"”]"

for part in args[1].Split ',' do
    for folder in
        Directory.GetDirectories(args[0], $"*{part}*")
        |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
        |> Array.sort do
        match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
        | Error error -> printfn $"{Path.GetFileName folder}: {error}"
        | Ok stories ->
            let pages = stories |> List.collect (fun (_, _, pages) -> pages)
            let quotes = pages |> List.map (fun page -> quote.Count page.Narration)
            let quoting = quotes |> List.filter ((<) 0) |> List.length
            printfn $"{Path.GetFileName folder}: {pages.Length} pages, {quoting} with a quote, {List.sum quotes} quotes"
