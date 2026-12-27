/// #516: the card of open fields for each player's line (arm A of docs/design/lore-in-play.md). No model.
///   dotnet fsi ask.fsx <store folder> <regions folder> <lines.tsv: line, expected title or -, what the answer is> <now> [cards.jsonl]
#load "cards.fsx"

open System
open System.IO
open System.Text
open System.Text.Json
open System.Text.RegularExpressions
open Cards

Console.OutputEncoding <- Text.Encoding.UTF8

match fsi.CommandLineArgs |> List.ofArray |> List.tail with
| folder :: regions :: file :: now :: out ->
    let clock = Diagnostics.Stopwatch.StartNew()
    let all = store folder |> index
    eprintfn "%d names, %.1f s to read" all.Names.Count clock.Elapsed.TotalSeconds

    let people = peopleOf regions
    let somebody = somebodies all

    let results =
        File.ReadAllLines file
        |> List.ofArray
        |> List.map (fun row ->
            let cells = row.Split '\t'
            let watch = Diagnostics.Stopwatch.StartNew()
            let title = named all cells[0]
            let took = watch.Elapsed.TotalMilliseconds
            let text = title |> Option.map (fun title -> openItems (int now) people somebody all.Entries[title] |> card 55) |> Option.defaultValue ""
            printfn "\n%s\n  wanted: %s (%s)\n  found:  %s\n  %s" cells[0] cells[1] cells[2] (defaultArg title "-") text
            for path in out do File.AppendAllText(path, JsonSerializer.Serialize {| Asked = cells[0]; Title = cells[1]; Found = defaultArg title "-"; Card = text |} + "\n")
            cells[1], defaultArg title "-", text, took)

    let real, traps = results |> List.partition (fun (wanted, _, _, _) -> wanted <> "-")
    let right rows = rows |> List.filter (fun (wanted, found, _, _) -> wanted = found) |> List.length
    let longest = results |> List.map (fun (_, _, text, _) -> wordCount text) |> List.max
    let dates = results |> List.filter (fun (_, _, text, _) -> Regex.IsMatch(text, @"\b\d{3,4}\b|\bDR\b|centur|\b(Hammer|Alturiak|Ches|Tarsakh|Mirtul|Kythorn|Flamerule|Eleasis|Eleint|Marpenoth|Uktar|Nightal)\b")) |> List.length
    printfn "\nright %d of %d; traps left alone %d of %d; longest %d words; with a date %d; slowest %.1f ms" (right real) real.Length (right traps) traps.Length longest dates (results |> List.map (fun (_, _, _, took) -> took) |> List.max)
| _ -> printfn "<store folder> <regions folder> <lines.tsv> <now> [cards.jsonl]"
