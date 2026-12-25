// The sample of earned secrets for the blind readers, and the clues behind it (#507). No model.
//   dotnet fsi spikes/earned-507/sample.fsx <earned.jsonl> <out folder>
// Every secret of a build where people answer aloud (#379), and about every fourth of the older ones: turn pages from the
// earning page on, five at most. Writes pages-1.md to pages-4.md, clues.md and key.jsonl.
#load "rows.fsx"

open System
open System.IO
open Rows

/// Puts the cases in an order of their own, so that no file is one kind of build.
let hash (text: string) =
    text |> Seq.fold (fun (sum: uint32) letter -> sum * 31u + uint32 letter) 7u

match fsi.CommandLineArgs with
| [| _; from; out |] ->
    let all =
        read from
        |> List.filter (fun row -> not row.Lead && row.Pages |> List.exists (fun page -> page.Shown && not page.Round))

    let aloud, older = all |> List.partition answersAloud
    let step = float older.Length / 51.0
    let some = List.init 51 (fun index -> older[int (floor (float index * step))])
    let sample = aloud @ some |> List.sortBy (fun row -> hash row.Truth) |> List.indexed
    Directory.CreateDirectory out |> ignore

    for file, cases in sample |> List.groupBy (fun (index, _) -> index % 4) do
        let text =
            [ for index, row in cases do
                  $"# Case s{index + 1}\nTRUTH: {row.Truth}\n\n"
                  for page in turns row do
                      $"## Page {page.Number}\nPlayer: {page.Input}\n\n{page.Page.Trim()}\n\n" ]

        File.WriteAllText(Path.Combine(out, $"pages-{file + 1}.md"), String.concat "" text)

    let clues =
        [ for index, row in sample do
              for clue in row.Clues do
                  let found = Text.RegularExpressions.Regex.Match(clue, @"(?s)^(.*) \(found: Some\((\d+)\)\)$")

                  if found.Success && int found.Groups[2].Value <= row.Earned then
                      let page = row.Pages |> List.find (fun page -> page.Number = int found.Groups[2].Value)
                      $"s{index + 1}", found.Groups[1].Value, page ]

    let sheet =
        clues
        |> List.mapi (fun number (case, clue, page) ->
            $"# {case}-{number + 1}\nCLUE: {clue}\nPlayer: {page.Input}\n\n{page.Page.Trim()}\n\n")

    File.WriteAllText(Path.Combine(out, "clues.md"), String.concat "" sheet)
    File.WriteAllLines(Path.Combine(out, "key.jsonl"), sample |> List.map (snd >> RPGGen.Engine.Json.serialize))
    printfn $"{sample.Length} cases, {sample |> List.sumBy (snd >> turns >> List.length)} pages, {clues.Length} clues"
| _ -> failwith "usage: see the top of this file"
