/// Pages that rewrote the look of somebody in the party, where the player's own words may change it for good. No model.
/// `dotnet fsi spikes/looks-and-roads/asked.fsx <out.tsv> <folder>...`: the words only pick the rows that a person then reads.
#load "../told-dead-563/count-read.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open ``Count-read``

let arguments = fsi.CommandLineArgs |> List.ofArray |> List.tail
let files = [| for folder in arguments.Tail do yield! Directory.GetFiles(folder, "pages.jsonl", SearchOption.AllDirectories) |]
let lasting = Regex(@"\b(cuts?|cutting|shav\w*|shear\w*|crops?|braid\w*|hair|beard|dye\w*|disguis\w*|tattoo\w*|wears?|wearing|puts? on|dress\w*|chang\w* (into|clothes)|paint\w*|scar\w*|brand\w*|mask\w*|hood|cloak|robes?|uniform|livery|clothes|smear\w*)\b", RegexOptions.IgnoreCase)
let rowsOf file =
    try
        [| for _, pages in read file do
               let folded = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
               for page, before in List.zip pages (List.truncate pages.Length folded) do
                   for event in page.Events do
                       match event with
                       | DescriptionUpdated(EntityRef.Character id, text) when page.Number > 0 && List.contains id before.Party ->
                           let who = before.Characters[id]
                           yield [ (if lasting.IsMatch page.Input then "words" else "-"); (if lasting.IsMatch text then "look" else "-"); string who.Kind; who.Name; page.Input; text ]
                       | _ -> () |]
    with error -> eprintfn "%s: %s" file error.Message; [||]
let rows = files |> Array.Parallel.collect rowsOf |> Array.distinctBy (fun row -> row[3], row[5])
printfn "%A" (rows |> Array.countBy (fun row -> row[0], row[1], row[2]))
File.WriteAllLines(arguments.Head, rows |> Array.map (List.map (fun text -> text.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ")) >> String.concat "\t"))
