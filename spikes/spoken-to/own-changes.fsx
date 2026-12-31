/// The player's lines that may change a hero's look for good, each once. The words only pick the rows that a person then reads. No model.
/// `dotnet fsi spikes/spoken-to/own-changes.fsx <out.txt> <folder>...`
#load "../told-dead-563/count-read.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open ``Count-read``

let arguments = fsi.CommandLineArgs |> List.ofArray |> List.tail
let files = [| for folder in arguments.Tail do yield! Directory.GetFiles(folder, "pages.jsonl", SearchOption.AllDirectories) |]
let lasting =
    Regex(@"\b(?:(?:cuts?|shaves?|dyes?|crops?|braids?|trims?|bleach\w*|combs?|chops?)\b[^.]{0,30}\b(?:hair|beard|head|plait|braids?|moustache|cloak|robes?|coat)|disguis\w*|tattoo\w*|puts? on|dons?|wears?|changes? (?:into|clothes)|dress\w* (?:as|in|up)|takes? off|brand\w*)\b", RegexOptions.IgnoreCase)
let lines =
    files
    |> Array.Parallel.collect (fun file ->
        try [| for _, pages in read file do for page in pages do if page.Number > 0 then page.Input |] with _ -> [||])
    |> Array.distinct
let found = lines |> Array.filter lasting.IsMatch
printfn "%d different lines, %d picked" lines.Length found.Length
File.WriteAllLines(arguments.Head, found |> Array.map (fun line -> line.Replace("\n", " ").Replace("\r", " ")))
