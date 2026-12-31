/// Does the chronicler fail more often after a long account? Every saved entry with one before it: the letters of the last
/// whole story, and whether this one is over the 1,600 that a kept answer may have (before #582 so was nearly every entry of code's).
/// `dotnet fsi spikes/recap-holds/length.fsx <runs folder>`. No model.
#load "../told-dead-563/count-read.fsx"
open System.IO
open RPGGen.Core
open ``Count-read``

let entries =
    Directory.GetFiles(fsi.CommandLineArgs[1], "pages.jsonl", SearchOption.AllDirectories)
    |> Array.Parallel.collect (fun file ->
        try
            [| for _, pages in read file do
                   for before, after in pages |> List.choose _.Chronicle |> List.pairwise do
                       before.WholeStory, after.WholeStory |]
        with error ->
            eprintfn "%s: %s" file error.Message
            [||])
    |> Array.distinct

printfn "%d entries after another" entries.Length

for low, high in [ 0, 600; 600, 800; 800, 1000; 1000, 1200; 1200, 1400; 1400, 1500; 1500, 1601; 1601, 3000; 3000, 100000 ] do
    let these = entries |> Array.filter (fun (before, _) -> before.Length >= low && before.Length < high)
    let over = these |> Array.filter (fun (_, after) -> after.Length > 1600)
    printfn "last account %d to %d letters: %d of %d over 1600" low high over.Length these.Length
