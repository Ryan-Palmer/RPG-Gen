// #400, section 6: the sheet for the blind reader of mendprobe.fsx's swapped sentences (no model). Story text: stays out of the repo.
//   dotnet fsi spikes/round-pages-400/swapsheet.fsx <key.tsv> <probe output> <out file> sheet
#load "pair.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ key; probe; out; _ ] ->
    let rows = File.ReadAllLines key |> Array.map _.Split('\t') |> Array.map (fun row -> row[0], row) |> Map.ofArray

    let blocks =
        File.ReadAllText(probe).Replace("\r", "").Split("\n\n")
        |> Array.toList
        |> List.map _.Trim()
        |> List.filter (fun block -> (Array.head (block.Split '\n')).EndsWith " swapped")

    let sheet =
        blocks
        |> List.map (fun block ->
            let id = block.Substring(0, 4)
            let row = rows[id]

            let turn =
                Pair.get (Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", row[2], "pages.jsonl")))
                |> List.pick (fun (scenario, seed, pages) -> if scenario = row[3] && string seed = row[4] then Some pages else None)
                |> Pair.rounds
                |> List.find (fun (_, page, _) -> string page.Number = row[5])

            let told = block.Substring(block.IndexOf "  line:").Replace("  line:", "RECORD OF THIS PERSON'S TURN:").Replace("  old:", "OLD SENTENCE:").Replace("  new:", "NEW SENTENCE:")
            let page = Pair.text None turn |> String.concat "\n"
            $"##### {id}\n{page}\n{told}\n")

    File.WriteAllText(out, String.concat "\n" sheet)
    printfn "%d" sheet.Length
| _ -> printfn "usage: swapsheet.fsx <key.tsv> <probe output> <out file> sheet"
