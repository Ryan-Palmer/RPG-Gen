// #385's marks, blind: both arms' pages in one shuffled list for the reader, then the reader's answers by arm. No model.
//   dotnet fsi spikes/story-bugs/fallen-blind.fsx sheet <head.jsonl> <new.jsonl> <sheet.txt> <key.tsv>
//   dotnet fsi spikes/story-bugs/fallen-blind.fsx score <answers.tsv> <key.tsv>   (id, ACTS yes/no, TOLD yes/no/na)
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Engine

type Told = { Case: string; Unable: string; Input: string; Beat: string; Page: string }

let read (path: string) =
    File.ReadAllLines path
    |> Array.toList
    |> List.map (fun line -> Json.deserialize<Told> line |> Result.defaultWith failwith)

let fields (path: string) = File.ReadAllLines path |> Array.toList |> List.map _.Split('\t')

match List.ofArray fsi.CommandLineArgs |> List.tail with
| [ "sheet"; head; fresh; sheet; key ] ->
    let pages =
        [ for arm, path in [ "head", head; "new", fresh ] do
              for told in read path -> arm, told ]
        |> List.randomShuffleWith (Random 3850)
        |> List.mapi (fun index (arm, told) -> $"p%02d{index + 1}", arm, told)

    File.WriteAllText(
        sheet,
        pages
        |> List.map (fun (id, _, told) -> $"=== {id}\nCANNOT ACT AS IT BEGINS: {told.Unable}\nTHE PLAYER WROTE: {told.Input}\nTHE PAGE:\n{told.Page}\n")
        |> String.concat "\n"
    )

    File.WriteAllLines(key, pages |> List.map (fun (id, arm, told) -> String.Join("\t", id, arm, told.Case)))

    for arm, group in pages |> List.groupBy (fun (_, arm, _) -> arm) do
        let echoes =
            group
            |> List.filter (fun (_, _, told) ->
                [ "cannot act"; "nothing for those who can act"; "nobody in the party can act" ]
                |> List.exists (fun words -> told.Page.Contains(words, StringComparison.OrdinalIgnoreCase)))

        printfn $"{arm}: {group.Length} pages; the request's own words on {echoes.Length}"
| [ "score"; answers; key ] ->
    let arms = fields key |> List.map (fun row -> row[0], row[1]) |> Map.ofList

    for arm, rows in fields answers |> List.groupBy (fun row -> arms[row[0]]) do
        let count column (answer: string) = rows |> List.filter (fun row -> row[column] = answer)
        let ids found = found |> List.map (fun (row: string array) -> row[0]) |> String.concat " "
        let acts = count 1 "yes"
        printfn $"""{arm}: {rows.Length} pages; an unable hero acts on {acts.Length} ({ids acts}); the able hero's act told {(count 2 "yes").Length}, not {(count 2 "no").Length}, none {(count 2 "na").Length}"""
| other -> failwith $"{other}"
