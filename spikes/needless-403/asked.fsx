// #403: of the sample's rolled lines at DC 10, was the roll question asked on the page, and on how many acts? No model.
//   dotnet fsi spikes/needless-403/asked.fsx <runs folder> <out folder of draw.fsx>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs, folder = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let rows (path: string) = File.ReadAllLines(Path.Combine(folder, path)) |> Array.map _.Trim().Split('\t') |> List.ofArray
let needs reader =
    [ for part in 1..3 do
          for row in rows $"readers/{reader}{part}.tsv" -> int row[0], (row[1] = "y" && row[2] = "y") ] |> Map.ofList
let first, second = needs "A", needs "B"
let intents = File.ReadAllText(Path.Combine(folder, "read.txt")).Split("## ") |> Array.filter ((<>) "")
let after (mark: string) (text: string) = (text.Substring(text.IndexOf mark + mark.Length).Split('\n')[0]).Trim()

let results =
    [ for run, group in rows "key.tsv" |> List.filter (fun row -> row[5] <> "unrolled") |> List.groupBy (fun row -> row[1]) do
          let read = match Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with | Ok read -> read | Error error -> failwith $"{error}"
          for row in group do
              let _, _, pages = read |> List.find (fun (name, seed, _) -> $"{name}/{seed}" = row[2])
              let page = pages |> List.find (fun page -> page.Number = int row[3])
              let number = int row[0]
              let verdict = match first[number], second[number] with | false, false -> "needless" | true, true -> "fair" | _ -> "split"
              let mark key = page.Timings.TryFind key |> Option.defaultValue 0.
              number, verdict, row, page.Actions.Length, mark "rollasked", mark "rollsettled", intents[number - 1] ]
    |> List.sortBy (fun (number, _, _, _, _, _, _) -> number)

for asked, lines in results |> List.groupBy (fun (_, verdict, row, acts, asked, _, _) -> verdict, "DC " + row[7], (if acts = 1 then "one act" else "more acts"), (if asked > 0. then "asked" else "not asked")) |> List.sortBy fst do
    printfn "%A %d" asked lines.Length

for number, verdict, row, acts, asked, settled, text in results do
    if verdict = "needless" then
        printfn "%d %s/%s DC%s ok=%s acts=%d asked=%.0f settled=%.0f\n   IN: %s\n   ACT: %s" number row[5] row[6] row[7] row[8] acts asked settled (after "PLAYER:" text) (after "ACT:" text)
